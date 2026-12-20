using FIAP.X.VideoService.Domain.Enums;

namespace FIAP.X.VideoService.Domain.Entities;

public sealed class Video
{
    public Guid Id { get; }
    public string OwnerId { get; }
    public string OriginalName { get; }
    public string ObjectKey { get; }
    public long SizeBytes { get; }
    public DateTimeOffset UploadedAt { get; }
    public VideoStatus Status { get; }

    private Video(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt, VideoStatus status)
    {
        Id = id;
        OwnerId = ownerId;
        OriginalName = originalName;
        ObjectKey = objectKey;
        SizeBytes = sizeBytes;
        UploadedAt = uploadedAt;
        Status = status;
    }

    public static Video Create(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt)
    {
        return new Video(id, ownerId, originalName, objectKey, sizeBytes, uploadedAt, VideoStatus.Pending);
    }

    public static Video Rehydrate(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt,
        VideoStatus status)
    {
        return new Video(id, ownerId, originalName, objectKey, sizeBytes, uploadedAt, status);
    }
}
