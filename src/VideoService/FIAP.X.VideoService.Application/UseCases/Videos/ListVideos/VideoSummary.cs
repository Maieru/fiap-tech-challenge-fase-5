namespace FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;

public sealed class VideoSummary
{
    public Guid VideoId { get; init; }
    public string OriginalName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTimeOffset UploadedAt { get; init; }
    public string Status { get; init; } = string.Empty;
}