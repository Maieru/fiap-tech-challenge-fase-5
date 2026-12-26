using Confluent.Kafka;
using FIAP.X.VideoService.Infrastructure.Persistence;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FIAP.X.VideoService.Infrastructure.Messaging;

internal sealed class OutboxPublisherWorker(IServiceScopeFactory scopes, IProducer<string, string> producer, ILogger<OutboxPublisherWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await PublishNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Could not publish the next outbox message. Retrying.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> PublishNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VideoDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Other API instances can publish different rows while we wait for Kafka.
        var rows = await db.OutboxMessages.FromSqlRaw("""
            SELECT * FROM outbox_messages
            WHERE "PublishedAt" IS NULL
            ORDER BY "OccurredAt", "Id"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return false;

        await PublishAsync(rows[0], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    internal async Task PublishAsync(OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        var record = new Message<string, string> { Key = message.Key, Value = message.Payload };
        var delivery = await producer.ProduceAsync(message.Topic, record, cancellationToken);
        if (delivery.Status != PersistenceStatus.Persisted)
            throw new InvalidOperationException($"Kafka did not confirm outbox message {message.Id}.");

        message.PublishedAt = DateTimeOffset.UtcNow;
    }
}