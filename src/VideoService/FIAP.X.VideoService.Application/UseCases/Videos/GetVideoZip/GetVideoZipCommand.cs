namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;

public sealed class GetVideoZipCommand
{
    public Guid VideoId { get; init; }
    public string OwnerId { get; init; } = string.Empty;
}