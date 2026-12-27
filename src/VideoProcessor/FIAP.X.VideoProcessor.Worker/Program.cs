using FIAP.X.Shared.Azure;
using FIAP.X.Shared.Observability;
using FIAP.X.VideoProcessor.Application;
using FIAP.X.VideoProcessor.Infrastructure;
using FIAP.X.VideoProcessor.Worker;

const string usage = """
    Usage: FIAP.X.VideoProcessor.Worker <input-video> <output.zip>
           FIAP.X.VideoProcessor.Worker --kafka
    """;

if (args.Length == 0 || args is ["--help"] or ["-h"])
{
    Console.WriteLine(usage);
    return 0;
}

var ffmpegPath = Environment.GetEnvironmentVariable("FFMPEG_PATH") ?? "ffmpeg";
var builder = Host.CreateApplicationBuilder();
builder.AddOpenTelemetry(WorkerTelemetry.ServiceName);
builder.Services.AddSingleton<IVideoProcessor>(new FfmpegVideoProcessor(ffmpegPath));

if (args is ["--kafka"])
    return await RunKafkaAsync(builder);

if (args is not [var videoPath, var archivePath])
{
    await Console.Error.WriteLineAsync(usage);
    return 2;
}

builder.Services.AddSingleton(new LocalVideoJob(videoPath, archivePath));
builder.Services.AddSingleton<Worker>();
builder.Services.AddHostedService(services => services.GetRequiredService<Worker>());

using var host = builder.Build();
var worker = host.Services.GetRequiredService<Worker>();
await host.RunAsync();

return worker.ExitCode;

static async Task<int> RunKafkaAsync(HostApplicationBuilder builder)
{
    var config = builder.Configuration;
    var kafka = VideoCloudClients.Kafka(config);
    var timeoutSeconds = config.GetValue("Kafka:JobTimeoutSeconds", 300);
    var maxAttempts = config.GetValue("Kafka:MaxAttempts", 3);

    if (kafka is null || timeoutSeconds is < 1 or > 3600 || maxAttempts is < 1 or > 5)
    {
        await Console.Error.WriteLineAsync(
            "Set Kafka__BootstrapServers or Kafka__EventHubsConnectionString. JobTimeoutSeconds must be 1–3600 and MaxAttempts 1–5.");
        return 2;
    }

    var groupId = config["Kafka:GroupId"] ?? "video-processor";
    _ = builder.Services.AddSingleton(new KafkaJobSettings(timeoutSeconds, maxAttempts));
    var consumer = VideoCloudClients.Consumer(kafka, groupId);
    var producer = VideoCloudClients.Producer(kafka);

    // Allow all processing attempts, retry delays and delivery of both the start and the final event.
    consumer.MaxPollIntervalMs = ((timeoutSeconds * maxAttempts + 30) * 1000) + (2 * producer.MessageTimeoutMs!.Value);
    _ = builder.Services.AddSingleton<IKafkaVideoTransport>(_ => new KafkaVideoTransport(consumer, producer));
    _ = builder.Services.AddSingleton<IVideoObjectStorage>(_ => new BlobVideoObjectStorage(VideoCloudClients.CreateContainerClient(config)));

    _ = builder.Services.AddSingleton<ProcessVideoJob>();
    _ = builder.Services.AddSingleton<KafkaWorker>();
    _ = builder.Services.AddHostedService(services => services.GetRequiredService<KafkaWorker>());

    using var kafkaHost = builder.Build();
    var kafkaWorker = kafkaHost.Services.GetRequiredService<KafkaWorker>();
    await kafkaHost.RunAsync();
    return kafkaWorker.ExitCode;
}