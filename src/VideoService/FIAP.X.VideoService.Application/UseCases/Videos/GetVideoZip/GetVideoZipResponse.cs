namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;

public sealed class GetVideoZipResponse
{
    public string FileName { get; init; } = string.Empty;
    public required Stream Content { get; init; }
}