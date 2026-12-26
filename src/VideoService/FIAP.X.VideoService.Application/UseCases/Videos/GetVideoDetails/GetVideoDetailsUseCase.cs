using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;

public sealed class GetVideoDetailsUseCase(IVideoRepository videoRepository) : IGetVideoDetailsUseCase
{
    public async Task<Result<GetVideoDetailsResponse>> ExecuteAsync(GetVideoDetailsCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<GetVideoDetailsResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        if (command.VideoId == Guid.Empty)
            return Result<GetVideoDetailsResponse>.Failure(Error.BadRequest("A valid video identifier is required."));

        var video = await videoRepository.GetByIdForOwnerAsync(command.VideoId, command.OwnerId, cancellationToken);
        if (video is null)
            return Result<GetVideoDetailsResponse>.Failure(Error.NotFound("Video not found."));

        return Result<GetVideoDetailsResponse>.Success(new GetVideoDetailsResponse
        {
            VideoId = video.Id,
            OriginalName = video.OriginalName,
            SizeBytes = video.SizeBytes,
            UploadedAt = video.UploadedAt,
            Status = video.Status.ToString(),
            ProcessingStartedAt = video.Processing.StartedAt,
            ProcessingFinishedAt = video.Processing.FinishedAt,
            ProcessingDurationSeconds = video.Processing.Duration?.TotalSeconds,
            FrameCount = video.Status == VideoStatus.Completed ? video.Processing.FrameCount : null,
            FailureReason = video.Status == VideoStatus.Failed ? video.Processing.FailureReason : null,
            ZipAvailable = !string.IsNullOrWhiteSpace(video.DownloadableZipPath)
        });
    }
}