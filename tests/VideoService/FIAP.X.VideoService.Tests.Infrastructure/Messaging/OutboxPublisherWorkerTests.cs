using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using FIAP.X.VideoService.Infrastructure.Messaging;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Messaging;

public sealed class OutboxPublisherWorkerTests
{
    [Theory]
    [InlineData(PersistenceStatus.Persisted)]
    [InlineData(PersistenceStatus.PossiblyPersisted)]
    [InlineData(PersistenceStatus.NotPersisted)]
    public async Task Marks_the_original_message_only_after_confirmed_delivery(PersistenceStatus status)
    {
        var message = new OutboxMessageEntity { Topic = VideoTopics.Commands, Key = Guid.NewGuid().ToString(), Payload = "{}" };
        var producer = new Mock<IProducer<string, string>>(MockBehavior.Strict);
        producer.Setup(p => p.ProduceAsync(message.Topic, It.Is<Message<string, string>>(m => m.Key == message.Key && m.Value == message.Payload),
                CancellationToken.None))
            .Callback(() => Assert.Null(message.PublishedAt))
            .ReturnsAsync(new DeliveryResult<string, string> { Status = status });
        using var worker = new OutboxPublisherWorker(Mock.Of<IServiceScopeFactory>(), producer.Object, NullLogger<OutboxPublisherWorker>.Instance);

        if (status == PersistenceStatus.Persisted)
        {
            await worker.PublishAsync(message, CancellationToken.None);
            Assert.NotNull(message.PublishedAt);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => worker.PublishAsync(message, CancellationToken.None));
            Assert.Null(message.PublishedAt);
        }
    }
}
