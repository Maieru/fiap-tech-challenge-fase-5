using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using System.Text.Json;

namespace FIAP.X.VideoProcessor.Infrastructure;

public interface IKafkaVideoTransport
{
    void Subscribe();
    ConsumeResult<string, string> Read(CancellationToken cancellationToken);
    void Commit(ConsumeResult<string, string> record);
    void Close();
    Task PublishEventAsync<T>(VideoMessage<T> message, CancellationToken cancellationToken);
    Task RejectAsync(ConsumeResult<string, string> record, string reason, CancellationToken cancellationToken);
}

public sealed class KafkaVideoTransport : IKafkaVideoTransport, IDisposable
{
    private readonly IConsumer<string, string> _consumer;
    private readonly IProducer<string, string> _producer;

    public KafkaVideoTransport(ConsumerConfig consumer, ProducerConfig producer)
        : this(new ConsumerBuilder<string, string>(consumer).Build(), new ProducerBuilder<string, string>(producer).Build())
    {
    }

    internal KafkaVideoTransport(IConsumer<string, string> consumer, IProducer<string, string> producer)
    {
        _consumer = consumer;
        _producer = producer;
    }

    public void Subscribe() => _consumer.Subscribe(VideoTopics.Commands);

    public ConsumeResult<string, string> Read(CancellationToken cancellationToken) => _consumer.Consume(cancellationToken);

    public void Commit(ConsumeResult<string, string> record) => _consumer.Commit(record);

    public void Close() => _consumer.Close();

    public async Task PublishEventAsync<T>(VideoMessage<T> message, CancellationToken cancellationToken) =>
        await PublishAsync(VideoTopics.Events, message.VideoId.ToString("D"), message, cancellationToken);

    public async Task RejectAsync(ConsumeResult<string, string> record, string reason, CancellationToken cancellationToken)
    {
        var rejection = new RejectedVideoCommand(record.Message?.Key, record.Message?.Value, record.Partition.Value, record.Offset.Value, reason);

        await PublishAsync(VideoTopics.InvalidCommands, record.Message?.Key ?? $"{record.Partition.Value}:{record.Offset.Value}", rejection, cancellationToken);
    }

    private async Task PublishAsync<T>(string topic, string key, T value, CancellationToken cancellationToken)
    {
        _ = await _producer.ProduceAsync(topic, new Message<string, string>
        {
            Key = key,
            Value = JsonSerializer.Serialize(value, JsonSerializerOptions.Web)
        }, cancellationToken);
    }

    public void Dispose()
    {
        _consumer.Dispose();
        _producer.Dispose();
    }
}