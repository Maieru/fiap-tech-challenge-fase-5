using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace FIAP.X.VideoService.Infrastructure.Messaging;

internal sealed class VideoEventsConsumerWorker(IServiceScopeFactory scopes, IProducer<string, string> producer, ILogger<VideoEventsConsumerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                // Rejoin from the committed offset instead of skipping the failed record.
                logger.LogError(error, "Could not consume video events. Reconnecting.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        await using var session = scopes.CreateAsyncScope();
        var consumer = session.ServiceProvider.GetRequiredService<IConsumer<string, string>>();
        consumer.Subscribe(VideoTopics.Events);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var record = consumer.Consume(cancellationToken);
                await HandleAsync(consumer, record, cancellationToken);
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    internal async Task HandleAsync(IConsumer<string, string> consumer, ConsumeResult<string, string> record, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var useCase = scope.ServiceProvider.GetRequiredService<IApplyVideoEventUseCase>();
        var command = new ApplyVideoEventCommand(record.Message?.Key, record.Message?.Value);
        var result = await useCase.ExecuteAsync(command, cancellationToken);
        if (!result.IsSuccess)
        {
            var rejection = new
            {
                command.Key,
                Value = command.Payload,
                Partition = record.Partition.Value,
                Offset = record.Offset.Value,
                Reason = result.Error.Description
            };
            var delivery = await producer.ProduceAsync(VideoTopics.InvalidEvents, new Message<string, string>
            {
                Key = command.Key ?? $"{record.Partition.Value}:{record.Offset.Value}",
                Value = JsonSerializer.Serialize(rejection, JsonSerializerOptions.Web)
            }, cancellationToken);

            if (delivery.Status != PersistenceStatus.Persisted)
                throw new InvalidOperationException("Kafka did not confirm the rejected video event.");

            logger.LogWarning("Rejected event at {Offset}: {Reason}", record.TopicPartitionOffset, result.Error.Description);
        }

        cancellationToken.ThrowIfCancellationRequested();
        consumer.Commit(record);
    }
}