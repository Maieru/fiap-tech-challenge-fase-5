using Confluent.Kafka;
using FIAP.X.Shared.Azure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Worker;

public sealed class VideoCloudClientsTests
{
    private const string Connection = "Endpoint=sb://fiap-test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=example==";

    [Fact]
    public void Configures_the_namespace_and_preserves_the_kafka_delivery_settings()
    {
        var config = new ConfigurationManager { ["Kafka:EventHubsConnectionString"] = Connection };
        var kafka = VideoCloudClients.Kafka(config);
        Assert.NotNull(kafka);
        var consumer = VideoCloudClients.Consumer(kafka, "video-processor");
        var producer = VideoCloudClients.Producer(kafka);

        foreach (var client in new ClientConfig[] { producer, consumer })
        {
            Assert.Equal("fiap-test.servicebus.windows.net:9093", client.BootstrapServers);
            Assert.Equal(SecurityProtocol.SaslSsl, client.SecurityProtocol);
            Assert.Equal(SaslMechanism.Plain, client.SaslMechanism);
            Assert.Equal("$ConnectionString", client.SaslUsername);
            Assert.Equal(Connection, client.SaslPassword);
        }

        Assert.True(producer.EnableIdempotence);
        Assert.Equal(Acks.All, producer.Acks);
        Assert.Equal(60_000, producer.RequestTimeoutMs);
        Assert.False(consumer.EnableAutoCommit);
        Assert.False(consumer.EnableAutoOffsetStore);
        Assert.False(consumer.AllowAutoCreateTopics);
        Assert.Equal("video-processor", consumer.GroupId);
        Assert.Null(producer.Get("group.id"));
        Assert.Null(consumer.Get("enable.idempotence"));
    }

    [Fact]
    public void Local_kafka_works_without_cloud_credentials()
    {
        var config = new ConfigurationManager();
        Assert.Null(VideoCloudClients.Kafka(config));
        config["Kafka:BootstrapServers"] = "kafka:9092";
        var kafka = VideoCloudClients.Kafka(config);
        Assert.NotNull(kafka);
        Assert.Equal("kafka:9092", kafka.BootstrapServers);
        Assert.Null(kafka.SaslPassword);
        Assert.Equal(15_000, VideoCloudClients.Producer(kafka).MessageTimeoutMs);
    }

    [Theory]
    [InlineData("kafka:9092", Connection)]
    [InlineData(null, Connection + ";EntityPath=video.events")]
    [InlineData(null, "Endpoint=sb://localhost/;SharedAccessKeyName=test;SharedAccessKey=example==")]
    [InlineData(null, "Endpoint=sb://fiap-test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=")]
    public void Rejects_ambiguous_or_invalid_kafka_credentials_without_logging_them(string? servers, string connection)
    {
        var config = new ConfigurationManager { ["Kafka:BootstrapServers"] = servers, ["Kafka:EventHubsConnectionString"] = connection };
        var error = Assert.Throws<InvalidOperationException>(() => VideoCloudClients.Kafka(config));
        Assert.DoesNotContain(connection, error.Message);
    }

    [Fact]
    public void Builds_the_private_container_uri_without_an_account_key()
    {
        var config = new ConfigurationManager { ["Storage:ServiceUrl"] = "https://fiaptest.blob.core.windows.net", ["Storage:Container"] = "videos" };
        Assert.Equal("https://fiaptest.blob.core.windows.net/videos", VideoCloudClients.CreateContainerClient(config).Uri.AbsoluteUri);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("http://fiaptest.blob.core.windows.net", null)]
    [InlineData("https://fiaptest.blob.core.windows.net", "UseDevelopmentStorage=true")]
    [InlineData("https://fiaptest.blob.core.windows.net/videos", null)]
    public void Rejects_invalid_or_conflicting_storage_settings(string? url, string? connection)
    {
        var config = new ConfigurationManager { ["Storage:ServiceUrl"] = url, ["Storage:ConnectionString"] = connection };
        Assert.Throws<InvalidOperationException>(() => VideoCloudClients.CreateContainerClient(config));
    }
}
