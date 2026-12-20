namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;

public sealed class GetVideoResponse
{
    public string FileName { get; init; } = string.Empty;
    public required Stream Content { get; init; }
}
