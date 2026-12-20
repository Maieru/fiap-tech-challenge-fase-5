using FIAP.X.Shared.Results;

namespace FIAP.X.VideoProcessor.Application;

public interface IVideoProcessor
{
    Task<Result<VideoProcessingResult>> ProcessAsync(
        string videoPath,
        string archivePath,
        CancellationToken cancellationToken);
}

public sealed record VideoProcessingResult(string ArchivePath, int FrameCount);