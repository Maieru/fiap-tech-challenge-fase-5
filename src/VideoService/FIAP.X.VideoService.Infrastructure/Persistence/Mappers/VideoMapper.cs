using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;

namespace FIAP.X.VideoService.Infrastructure.Persistence.Mappers;

public static class VideoMapper
{
    public static VideoEntity ToEntity(Video video)
    {
        return new VideoEntity
        {
            Id = video.Id,
            OwnerId = video.OwnerId,
            NotificationEmail = video.NotificationEmail,
            OriginalName = video.OriginalName,
            ObjectKey = video.ObjectKey,
            SizeBytes = video.SizeBytes,
            UploadedAt = video.UploadedAt,
            Status = video.Status.ToString(),
            LastEventId = video.Processing.MessageId,
            ProcessingStartedAt = video.Processing.StartedAt,
            ProcessingFinishedAt = video.Processing.FinishedAt,
            ZipPath = video.Processing.ZipPath,
            FrameCount = video.Processing.FrameCount,
            FailureReason = video.Processing.FailureReason
        };
    }

    public static Result<Video> ToDomain(VideoEntity entity)
    {
        if (entity.Id == Guid.Empty || !Enum.TryParse<VideoStatus>(entity.Status, out var status) || !Enum.IsDefined(status))
            return Result<Video>.Failure(Error.InternalServerError("The stored video has an invalid identifier or status."));

        var processing = new VideoProcessing(status, entity.LastEventId, entity.ZipPath, entity.FrameCount, entity.FailureReason)
        {
            StartedAt = entity.ProcessingStartedAt,
            FinishedAt = entity.ProcessingFinishedAt
        };
        var video = Video.Rehydrate(entity.Id, entity.OwnerId, entity.OriginalName, entity.ObjectKey, entity.SizeBytes, entity.UploadedAt, processing, entity.NotificationEmail);
        return Result<Video>.Success(video);
    }
}