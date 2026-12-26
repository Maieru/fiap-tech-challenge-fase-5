using Amazon;
using Amazon.Runtime;
using Amazon.S3;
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
{
    var config = builder.Configuration;
    var bootstrapServers = config["Kafka:BootstrapServers"];
    var bucket = config["Storage:Bucket"];
    var timeoutSeconds = config.GetValue("Kafka:JobTimeoutSeconds", 300);
    var maxAttempts = config.GetValue("Kafka:MaxAttempts", 3);

    if (string.IsNullOrWhiteSpace(bootstrapServers) || string.IsNullOrWhiteSpace(bucket) ||
        timeoutSeconds is < 1 or > 3600 || maxAttempts is < 1 or > 5)
    {
        await Console.Error.WriteLineAsync(
            "Set Kafka__BootstrapServers and Storage__Bucket. JobTimeoutSeconds must be 1–3600 and MaxAttempts 1–5.");
        return 2;
    }

    var groupId = config["Kafka:GroupId"] ?? "video-processor";
    var serviceUrl = config["Storage:ServiceUrl"];
    var region = config["Storage:Region"] ?? "us-east-1";
    _ = builder.Services.AddSingleton(new KafkaJobSettings(timeoutSeconds, maxAttempts));

    // Allow all attempts, retry delays and the broker's delivery timeout for both events.
    _ = builder.Services.AddSingleton<IKafkaVideoTransport>(_ => new KafkaVideoTransport(bootstrapServers, groupId,
        ((timeoutSeconds * maxAttempts) + 60) * 1000));

    _ = builder.Services.AddSingleton<IAmazonS3>(_ =>
    {
        var s3Config = string.IsNullOrWhiteSpace(serviceUrl)
            ? new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(region) }
            : new AmazonS3Config
            {
                ServiceURL = serviceUrl,
                ForcePathStyle = true,
                AuthenticationRegion = region,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            };
        return new AmazonS3Client(s3Config);
    });

    _ = builder.Services.AddSingleton<IVideoObjectStorage>(services =>
        new S3VideoObjectStorage(services.GetRequiredService<IAmazonS3>(), bucket));

    _ = builder.Services.AddSingleton<ProcessVideoJob>();
    _ = builder.Services.AddSingleton<KafkaWorker>();
    _ = builder.Services.AddHostedService(services => services.GetRequiredService<KafkaWorker>());

    using var kafkaHost = builder.Build();
    var kafkaWorker = kafkaHost.Services.GetRequiredService<KafkaWorker>();
    await kafkaHost.RunAsync();
    return kafkaWorker.ExitCode;
}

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