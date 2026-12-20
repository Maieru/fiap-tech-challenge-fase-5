using FIAP.X.VideoProcessor.Application;

namespace FIAP.X.VideoProcessor.Worker;

internal sealed record LocalVideoJob(string VideoPath, string ArchivePath);

internal sealed class Worker(LocalVideoJob job, IVideoProcessor videoProcessor, IHostApplicationLifetime lifetime, ILogger<Worker> logger) : BackgroundService
{
    public int ExitCode { get; private set; } = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var result = await videoProcessor.ProcessAsync(job.VideoPath, job.ArchivePath, stoppingToken);

            if (!result.IsSuccess)
            {
                logger.LogError("Failed to process {VideoPath} ({ErrorCode}). {Description}",
                    job.VideoPath, result.Error.Code, result.Error.Description);
                return;
            }

            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Created {ArchivePath} with {FrameCount} frames.", result.Value.ArchivePath, result.Value.FrameCount);

            ExitCode = 0;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Video processing was canceled.");
        }
        catch (Exception error)
        {
            logger.LogError(error, "Failed to process {VideoPath}.", job.VideoPath);
        }
        finally
        {
            lifetime.StopApplication();
        }
    }
}