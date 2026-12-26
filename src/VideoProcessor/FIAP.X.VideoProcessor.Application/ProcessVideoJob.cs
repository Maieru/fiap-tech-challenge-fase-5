using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using System.Diagnostics;

namespace FIAP.X.VideoProcessor.Application;

public interface IVideoObjectStorage
{
    Task<Error> DownloadAsync(string key, string localPath, CancellationToken cancellationToken);
    Task<Error> UploadArchiveAsync(string sourceKey, string key, string localPath, CancellationToken cancellationToken);
}

public sealed record ProcessedVideo(string ZipPath, int FrameCount);

public sealed class ProcessVideoJob(IVideoObjectStorage storage, IVideoProcessor processor)
{
    public async Task<Result<ProcessedVideo>> ExecuteAsync(VideoMessage<ProcessVideo> command, CancellationToken cancellationToken)
    {
        DirectoryInfo? workspace = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            workspace = Directory.CreateTempSubdirectory("fiap-x-video-");
            var videoFile = Path.Combine(workspace.FullName, "source");
            var zipFile = Path.Combine(workspace.FullName, "frames.zip");

            var download = await storage.DownloadAsync(command.Data.VideoPath, videoFile, cancellationToken);
            if (download.Code != ErrorCode.None)
                return Result<ProcessedVideo>.Failure(download);

            var processing = await processor.ProcessAsync(videoFile, zipFile, cancellationToken);
            if (!processing.IsSuccess)
                return Result<ProcessedVideo>.Failure(processing.Error);

            var zipKey = $"{VideoObjectKeys.OutputPrefix(command.VideoId)}{command.MessageId:D}/{Guid.NewGuid():N}.zip";
            var upload = await storage.UploadArchiveAsync(command.Data.VideoPath, zipKey, processing.Value.ArchivePath, cancellationToken);

            return upload.Code == ErrorCode.None
                ? Result<ProcessedVideo>.Success(new(zipKey, processing.Value.FrameCount))
                : Result<ProcessedVideo>.Failure(upload);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Result<ProcessedVideo>.Failure(Error.InternalServerError($"Could not stage the video. {error.Message}"));
        }
        finally
        {
            if (workspace is not null)
            {
                try
                {
                    workspace.Delete(recursive: true);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning("Could not clean temporary directory '{0}': {1}", workspace.FullName, error.Message);
                }
            }
        }
    }
}