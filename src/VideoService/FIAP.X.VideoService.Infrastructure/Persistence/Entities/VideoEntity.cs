namespace FIAP.X.VideoService.Infrastructure.Persistence.Entities;

public sealed class VideoEntity
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string? NotificationEmail { get; set; }
    public DateTimeOffset? NextEmailAttemptAt { get; set; }
    public int EmailAttempts { get; set; }
    public DateTimeOffset? EmailSentAt { get; set; }
    public string OriginalName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid? LastEventId { get; set; }
    public DateTimeOffset? ProcessingStartedAt { get; set; }
    public DateTimeOffset? ProcessingFinishedAt { get; set; }
    public string? ZipPath { get; set; }
    public int? FrameCount { get; set; }
    public string? FailureReason { get; set; }
}