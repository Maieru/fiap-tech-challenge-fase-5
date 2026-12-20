using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using FIAP.X.VideoProcessor.Infrastructure;
using Moq;
using System.Text.Json;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Infrastructure;

public sealed class KafkaVideoTransportTests
{
    private readonly Mock<IConsumer<string, string>> _consumer = new();
    private readonly Mock<IProducer<string, string>> _producer = new();

    [Fact]
    public void Commits_the_same_record_returned_by_the_consumer()
    {
        var record = NewRecord("key");
        _consumer.Setup(consumer => consumer.Consume(CancellationToken.None)).Returns(record);
        using var transport = new KafkaVideoTransport(_consumer.Object, _producer.Object);

        transport.Subscribe();
        var consumed = transport.Read(CancellationToken.None);
        transport.Commit(consumed);
        transport.Close();

        _consumer.Verify(consumer => consumer.Subscribe(VideoTopics.Commands), Times.Once);
        _consumer.Verify(consumer => consumer.Commit(record), Times.Once);
        _consumer.Verify(consumer => consumer.Close(), Times.Once);
    }

    [Fact]
    public async Task Publishes_the_event_with_the_video_id_as_its_key()
    {
        var message = VideoMessage<VideoProcessingCompleted>.Create(Guid.NewGuid(),
            new("outputs/frames.zip", 2, DateTimeOffset.UtcNow));
        Message<string, string>? sent = null;
        _producer.Setup(producer => producer.ProduceAsync(VideoTopics.Events, It.IsAny<Message<string, string>>(), CancellationToken.None))
            .Callback<string, Message<string, string>, CancellationToken>((_, record, _) => sent = record)
            .ReturnsAsync(new DeliveryResult<string, string>());
        using var transport = new KafkaVideoTransport(_consumer.Object, _producer.Object);

        await transport.PublishEventAsync(message, CancellationToken.None);

        Assert.NotNull(sent);
        Assert.Equal(message.VideoId.ToString("D"), sent.Key);
        Assert.Equal(message, JsonSerializer.Deserialize<VideoMessage<VideoProcessingCompleted>>(sent.Value, JsonSerializerOptions.Web));
    }

    [Theory]
    [InlineData("invalid-key", "invalid-key")]
    [InlineData(null, "2:17")]
    public async Task Rejects_an_invalid_command_with_its_original_metadata(string? key, string expectedKey)
    {
        var record = NewRecord(key);
        Message<string, string>? sent = null;
        _producer.Setup(producer => producer.ProduceAsync(VideoTopics.InvalidCommands, It.IsAny<Message<string, string>>(), CancellationToken.None))
            .Callback<string, Message<string, string>, CancellationToken>((_, rejected, _) => sent = rejected)
            .ReturnsAsync(new DeliveryResult<string, string>());
        using var transport = new KafkaVideoTransport(_consumer.Object, _producer.Object);

        await transport.RejectAsync(record, "Malformed payload", CancellationToken.None);

        Assert.NotNull(sent);
        Assert.Equal(expectedKey, sent.Key);
        var rejected = JsonSerializer.Deserialize<RejectedVideoCommand>(sent.Value, JsonSerializerOptions.Web);
        Assert.Equal(new RejectedVideoCommand(key, "{", 2, 17, "Malformed payload"), rejected);
    }

    private static ConsumeResult<string, string> NewRecord(string? key) => new()
    {
        Topic = VideoTopics.Commands,
        Partition = 2,
        Offset = 17,
        Message = new Message<string, string> { Key = key!, Value = "{" }
    };
}
