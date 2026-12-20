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

    public KafkaVideoTransport(string bootstrapServers, string groupId, int maxPollIntervalMs)
        : this(CreateConsumer(bootstrapServers, groupId, maxPollIntervalMs), CreateProducer(bootstrapServers))
    {
    }

    internal KafkaVideoTransport(IConsumer<string, string> consumer, IProducer<string, string> producer)
    {
        _consumer = consumer;
        _producer = producer;
    }

    private static IConsumer<string, string> CreateConsumer(string bootstrapServers, string groupId, int maxPollIntervalMs)
    {
        return new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AllowAutoCreateTopics = false,
            MaxPollIntervalMs = maxPollIntervalMs
        }).Build();
    }

    private static IProducer<string, string> CreateProducer(string bootstrapServers)
    {
        return new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            EnableIdempotence = true,
            Acks = Acks.All,
            MessageTimeoutMs = 15_000
        }).Build();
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