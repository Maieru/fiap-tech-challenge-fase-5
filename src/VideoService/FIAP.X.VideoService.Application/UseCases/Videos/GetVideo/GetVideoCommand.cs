namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;

public sealed class GetVideoCommand
{
    public Guid VideoId { get; init; }
    public string OwnerId { get; init; } = string.Empty;
}
