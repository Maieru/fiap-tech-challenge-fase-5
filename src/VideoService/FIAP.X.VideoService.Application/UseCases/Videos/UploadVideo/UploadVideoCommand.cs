namespace FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;

public sealed class UploadVideoCommand
{
    public string OwnerId { get; init; } = string.Empty;
    public string? NotificationEmail { get; init; }
    public string FileName { get; init; } = string.Empty;
    public long Length { get; init; }
    public required Stream Content { get; init; }
}