using Azure.Identity;
using Azure.Storage.Blobs;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;

namespace FIAP.X.Shared.Azure;

internal static class VideoCloudClients
{
    public static BlobContainerClient CreateContainerClient(IConfiguration configuration)
    {
        var container = configuration["Storage:Container"] ?? "fiap-videos";
        var connection = configuration["Storage:ConnectionString"];
        var url = configuration["Storage:ServiceUrl"];
        if (!string.IsNullOrWhiteSpace(connection))
        {
            if (!string.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException("Use either Storage__ConnectionString or Storage__ServiceUrl.");

            // Keep the emulated REST API compatible with the pinned Azurite image.
            if (connection.StartsWith("UseDevelopmentStorage=true", StringComparison.OrdinalIgnoreCase))
            {
                var options = new BlobClientOptions(BlobClientOptions.ServiceVersion.V2025_01_05);
                var local = new BlobContainerClient(connection, container, options);
                local.CreateIfNotExists();
                return local;
            }

            return new BlobContainerClient(connection, container);
        }

        var endpoint = RequireHttpsEndpoint(url, "Storage__ServiceUrl");
        return new BlobServiceClient(endpoint, new DefaultAzureCredential()).GetBlobContainerClient(container);
    }

    public static Uri RequireHttpsEndpoint(string? url, string setting)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps ||
            endpoint.AbsolutePath != "/" || endpoint.Query != "" || endpoint.UserInfo != "" || endpoint.Fragment != "")
            throw new InvalidOperationException($"Set {setting} to the HTTPS service endpoint.");

        return endpoint;
    }

    public static ClientConfig? Kafka(IConfiguration configuration)
    {
        var servers = configuration["Kafka:BootstrapServers"];
        var connection = configuration["Kafka:EventHubsConnectionString"];
        if (string.IsNullOrWhiteSpace(connection))
            return string.IsNullOrWhiteSpace(servers) ? null : new ClientConfig { BootstrapServers = servers };

        if (!string.IsNullOrWhiteSpace(servers))
            throw new InvalidOperationException("Use either Kafka__BootstrapServers or Kafka__EventHubsConnectionString.");

        var parts = connection.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string? Value(string key) => parts.FirstOrDefault(part => part.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))?[(key.Length + 1)..];
        if (!Uri.TryCreate(Value("Endpoint"), UriKind.Absolute, out var uri) ||
            uri.Scheme != "sb" || !uri.Host.EndsWith(".servicebus.windows.net", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" ||
            Value("EntityPath") is not null || string.IsNullOrWhiteSpace(Value("SharedAccessKeyName")) || string.IsNullOrWhiteSpace(Value("SharedAccessKey")))
            throw new InvalidOperationException("Set Kafka__EventHubsConnectionString to a namespace connection string.");

        return new ClientConfig
        {
            BootstrapServers = $"{uri.Host}:9093",
            SecurityProtocol = SecurityProtocol.SaslSsl,
            SaslMechanism = SaslMechanism.Plain,
            SaslUsername = "$ConnectionString",
            SaslPassword = connection,
            SocketKeepaliveEnable = true,
            MetadataMaxAgeMs = 180_000
        };
    }

    public static ProducerConfig Producer(ClientConfig connection)
    {
        var eventHubs = connection.SecurityProtocol == SecurityProtocol.SaslSsl;
        return new ProducerConfig(connection.ToDictionary())
        {
            EnableIdempotence = true,
            Acks = Acks.All,
            RequestTimeoutMs = eventHubs ? 60_000 : 5_000,
            MessageTimeoutMs = eventHubs ? 120_000 : 15_000
        };
    }

    public static ConsumerConfig Consumer(ClientConfig connection, string groupId)
    {
        return new ConsumerConfig(connection.ToDictionary())
        {
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AllowAutoCreateTopics = false
        };
    }
}