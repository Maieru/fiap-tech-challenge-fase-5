namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;

public sealed class GetVideoDetailsResponse
{
    public Guid VideoId { get; init; }
    public string OriginalName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTimeOffset UploadedAt { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? ProcessingStartedAt { get; init; }
    public DateTimeOffset? ProcessingFinishedAt { get; init; }
    public double? ProcessingDurationSeconds { get; init; }
    public int? FrameCount { get; init; }
    public string? FailureReason { get; init; }
    public bool ZipAvailable { get; init; }
}