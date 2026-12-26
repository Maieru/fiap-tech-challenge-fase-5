using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;
using FIAP.X.VideoService.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using Error = FIAP.X.Shared.Results.Error;

namespace FIAP.X.VideoService.Tests.Infrastructure.Messaging;

public sealed class VideoEventsConsumerWorkerTests
{
    private readonly Mock<IConsumer<string, string>> _consumer = new();
    private readonly Mock<IProducer<string, string>> _producer = new(MockBehavior.Strict);
    private readonly Mock<IApplyVideoEventUseCase> _useCase = new();
    private readonly ConsumeResult<string, string> _record = new()
    {
        Topic = VideoTopics.Events,
        Message = new Message<string, string> { Key = "key", Value = "payload" }
    };

    [Fact]
    public async Task Commits_after_the_event_is_applied()
    {
        _useCase.Setup(u => u.ExecuteAsync(new ApplyVideoEventCommand("key", "payload"), CancellationToken.None))
            .Callback(() => _consumer.Verify(c => c.Commit(_record), Times.Never))
            .ReturnsAsync(Result<ApplyVideoEventResponse>.Success(new ApplyVideoEventResponse(Guid.NewGuid())));

        await HandleAsync();

        _consumer.Verify(c => c.Commit(_record), Times.Once);
    }

    [Fact]
    public async Task Leaves_the_offset_uncommitted_on_database_failure()
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<ApplyVideoEventCommand>(), CancellationToken.None))
            .ThrowsAsync(new IOException("Database unavailable"));

        await Assert.ThrowsAsync<IOException>(HandleAsync);

        _consumer.Verify(c => c.Commit(_record), Times.Never);
    }

    [Theory]
    [InlineData(PersistenceStatus.Persisted)]
    [InlineData(PersistenceStatus.NotPersisted)]
    public async Task Commits_a_rejected_event_only_after_dead_letter_delivery(PersistenceStatus status)
    {
        _useCase.Setup(u => u.ExecuteAsync(It.IsAny<ApplyVideoEventCommand>(), CancellationToken.None))
            .ReturnsAsync(Result<ApplyVideoEventResponse>.Failure(Error.BadRequest("Invalid event")));
        _producer.Setup(p => p.ProduceAsync(VideoTopics.InvalidEvents,
                It.Is<Message<string, string>>(m => m.Key == "key" && m.Value.Contains("Invalid event")), CancellationToken.None))
            .Callback(() => _consumer.Verify(c => c.Commit(_record), Times.Never))
            .ReturnsAsync(new DeliveryResult<string, string> { Status = status });

        if (status == PersistenceStatus.Persisted)
        {
            await HandleAsync();
            _consumer.Verify(c => c.Commit(_record), Times.Once);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(HandleAsync);
            _consumer.Verify(c => c.Commit(_record), Times.Never);
        }
    }

    private async Task HandleAsync()
    {
        await using var services = new ServiceCollection().AddScoped(_ => _useCase.Object).BuildServiceProvider();
        using var worker = new VideoEventsConsumerWorker(services.GetRequiredService<IServiceScopeFactory>(), _producer.Object,
            NullLogger<VideoEventsConsumerWorker>.Instance);
        await worker.HandleAsync(_consumer.Object, _record, CancellationToken.None);
    }
}
