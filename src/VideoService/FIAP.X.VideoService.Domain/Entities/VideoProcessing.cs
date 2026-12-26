using FIAP.X.VideoService.Domain.Enums;

namespace FIAP.X.VideoService.Domain.Entities;

public sealed record VideoProcessing(VideoStatus Status, Guid? MessageId = null, string? ZipPath = null, int? FrameCount = null, string? FailureReason = null)
{
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
    public TimeSpan? Duration => FinishedAt >= StartedAt ? FinishedAt - StartedAt : null;
}