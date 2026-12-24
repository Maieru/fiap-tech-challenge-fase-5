namespace FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;

public sealed class ListVideosResponse
{
    public required IReadOnlyList<VideoSummary> Videos { get; init; }
}