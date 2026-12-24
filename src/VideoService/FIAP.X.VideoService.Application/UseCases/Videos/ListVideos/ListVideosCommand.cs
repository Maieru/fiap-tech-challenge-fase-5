namespace FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;

public sealed class ListVideosCommand
{
    public string OwnerId { get; init; } = string.Empty;
}