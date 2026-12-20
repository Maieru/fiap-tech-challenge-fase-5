namespace FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;

public sealed class UploadVideoResponse
{
    public Guid VideoId { get; init; }
    public string Status { get; init; } = string.Empty;
}
