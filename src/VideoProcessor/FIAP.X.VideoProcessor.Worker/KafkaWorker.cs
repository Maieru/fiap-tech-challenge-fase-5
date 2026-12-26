using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using FIAP.X.VideoProcessor.Infrastructure;
using System.Diagnostics;
using KafkaCommand = Confluent.Kafka.ConsumeResult<string, string>;
using KafkaException = Confluent.Kafka.KafkaException;

namespace FIAP.X.VideoProcessor.Worker;

internal sealed record KafkaJobSettings(int TimeoutSeconds, int MaxAttempts);

internal sealed class KafkaWorker(
    IKafkaVideoTransport transport,
    ProcessVideoJob job,
    KafkaJobSettings settings,
    IHostApplicationLifetime lifetime,
    ILogger<KafkaWorker> logger) : BackgroundService
{
    public int ExitCode { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            transport.Subscribe();
            while (!stoppingToken.IsCancellationRequested)
            {
                var record = transport.Read(stoppingToken);
                await HandleAsync(record, stoppingToken);
                stoppingToken.ThrowIfCancellationRequested();
                transport.Commit(record);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The active record stays uncommitted on an interrupted job.
        }
        catch (Exception error)
        {
            ExitCode = 1;
            logger.LogError(error, "Kafka worker stopped. Any uncommitted command can be redelivered.");
            lifetime.StopApplication();
        }
        finally
        {
            try
            {
                transport.Close();
            }
            catch (KafkaException error)
            {
                logger.LogWarning(error, "Could not leave the Kafka consumer group cleanly.");
            }
        }
    }

    private async Task HandleAsync(KafkaCommand record, CancellationToken stoppingToken)
    {
        using var activity = WorkerTelemetry.Activities.StartActivity("video.commands process", ActivityKind.Consumer);
        var parsed = VideoCommandReader.Read(record.Message?.Key, record.Message?.Value);

        if (!parsed.IsSuccess)
        {
            await transport.RejectAsync(record, parsed.Error.Description, stoppingToken);
            WorkerTelemetry.RecordResult(activity, "rejected");
            logger.LogWarning("Sent invalid command at {Offset} to {Topic}.", record.TopicPartitionOffset,
                VideoTopics.InvalidCommands);
            return;
        }

        var command = parsed.Value;
        activity?.SetTag("video.id", command.VideoId.ToString());
        await transport.PublishEventAsync(VideoMessage<VideoProcessingStarted>.Create(command.VideoId, new(DateTimeOffset.UtcNow)), stoppingToken);

        var result = await ProcessWithRetriesAsync(command, stoppingToken);

        if (result.IsSuccess)
        {
            await transport.PublishEventAsync(VideoMessage<VideoProcessingCompleted>.Create(command.VideoId,
                new(result.Value.ZipPath, result.Value.FrameCount, DateTimeOffset.UtcNow)), stoppingToken);
            WorkerTelemetry.RecordResult(activity, "completed");

            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Video {VideoId} produced {FrameCount} frames.", command.VideoId, result.Value.FrameCount);

            return;
        }

        var reason = result.Error.Code switch
        {
            ErrorCode.NotFound => "The source video was not found.",
            ErrorCode.UnprocessableEntity => "Could not extract frames from the video.",
            _ => "Video processing could not be completed."
        };

        await transport.PublishEventAsync(VideoMessage<VideoProcessingFailed>.Create(command.VideoId,
            new(result.Error.Code.ToString(), reason, DateTimeOffset.UtcNow)), stoppingToken);
        WorkerTelemetry.RecordResult(activity, "failed");
    }

    private async Task<Result<ProcessedVideo>> ProcessWithRetriesAsync(VideoMessage<ProcessVideo> command, CancellationToken stoppingToken)
    {
        var attempt = 1;

        while (true)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
            Result<ProcessedVideo> result;

            try
            {
                result = await job.ExecuteAsync(command, timeout.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
            {
                result = Result<ProcessedVideo>.Failure(Error.InternalServerError("Video processing timed out."));
            }

            if (result.IsSuccess)
                return result;

            logger.LogWarning("Attempt {Attempt} failed for {VideoId} ({ErrorCode}). {Description}",
                attempt, command.VideoId, result.Error.Code, result.Error.Description);

            if (attempt >= settings.MaxAttempts || result.Error.Code != ErrorCode.InternalServerError)
                return result;

            await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
            attempt++;
        }
    }
}