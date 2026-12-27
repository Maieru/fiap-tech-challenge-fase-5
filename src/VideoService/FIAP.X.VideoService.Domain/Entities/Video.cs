using FIAP.X.VideoService.Domain.Enums;
using System.Net.Mail;

namespace FIAP.X.VideoService.Domain.Entities;

public sealed class Video
{
    public const int MaxEmailLength = 254;

    public Guid Id { get; }
    public string OwnerId { get; }
    public string? NotificationEmail { get; private set; }
    public string? FailureEmailRecipient => Status == VideoStatus.Failed ? NotificationEmail : null;
    public string OriginalName { get; }
    public string ObjectKey { get; }
    public long SizeBytes { get; }
    public DateTimeOffset UploadedAt { get; }
    public VideoProcessing Processing { get; private set; }
    public VideoStatus Status => Processing.Status;
    public string? DownloadableZipPath => Status == VideoStatus.Completed ? Processing.ZipPath : null;

    private Video(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt, VideoProcessing processing)
    {
        Id = id;
        OwnerId = ownerId;
        OriginalName = originalName;
        ObjectKey = objectKey;
        SizeBytes = sizeBytes;
        UploadedAt = uploadedAt;
        Processing = processing;
    }

    public static Video Create(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt, string? notificationEmail = null)
    {
        return new Video(id, ownerId, originalName, objectKey, sizeBytes, uploadedAt, new VideoProcessing(VideoStatus.Pending))
        {
            NotificationEmail = IsValidEmail(notificationEmail) ? notificationEmail : null
        };
    }

    public static Video Rehydrate(Guid id, string ownerId, string originalName, string objectKey, long sizeBytes, DateTimeOffset uploadedAt,
        VideoProcessing processing, string? notificationEmail = null)
    {
        return new Video(id, ownerId, originalName, objectKey, sizeBytes, uploadedAt, processing)
        {
            NotificationEmail = notificationEmail
        };
    }

    public static bool IsValidEmail(string? email)
    {
        return email is { Length: > 0 and <= MaxEmailLength } && !email.Any(char.IsControl)
            && MailAddress.TryCreate(email, out var address) && address.Address == email;
    }

    public bool ApplyProcessingUpdate(VideoProcessing update)
    {
        if (Status is VideoStatus.Completed or VideoStatus.Failed || update.MessageId == Processing.MessageId)
            return false;

        if (update.Status == VideoStatus.Pending || update.Status == Status)
            return false;

        Processing = update with { StartedAt = Processing.StartedAt ?? update.StartedAt };
        if (Status == VideoStatus.Completed)
            NotificationEmail = null;

        return true;
    }
}