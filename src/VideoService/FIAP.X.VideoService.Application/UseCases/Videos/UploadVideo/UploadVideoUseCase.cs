using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;

public sealed class UploadVideoUseCase(IVideoStorage storage, IVideoRepository videoRepository) : IUploadVideoUseCase
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".avi", ".mov", ".mkv", ".wmv", ".flv", ".webm"
    };

    public async Task<Result<UploadVideoResponse>> ExecuteAsync(UploadVideoCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<UploadVideoResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        var originalName = Path.GetFileName(command.FileName.Replace('\\', '/'));
        var extension = Path.GetExtension(originalName);
        if (originalName.Length > VideoUploadLimits.MaxFileNameLength || originalName.Any(char.IsControl) || !SupportedExtensions.Contains(extension))
            return Result<UploadVideoResponse>.Failure(Error.BadRequest("Upload a video with a supported file extension."));

        if (command.Length <= 0 || command.Length > VideoUploadLimits.MaxVideoBytes)
            return Result<UploadVideoResponse>.Failure(Error.BadRequest("The video must be between 1 byte and 100 MiB."));

        var videoId = Guid.NewGuid();
        var objectKey = $"uploads/{videoId:D}{extension.ToLowerInvariant()}";
        var uploaded = await storage.UploadAsync(objectKey, command.Content, cancellationToken);
        if (uploaded.Code != ErrorCode.None)
            return Result<UploadVideoResponse>.Failure(uploaded);

        var video = Video.Create(videoId, command.OwnerId, originalName, objectKey, command.Length, DateTimeOffset.UtcNow, command.NotificationEmail);
        if (!await videoRepository.AddAsync(video, cancellationToken))
        {
            // This cleanup must still be attempted if the HTTP request has ended.
            using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await storage.DeleteAsync(objectKey, cleanupTimeout.Token);
            return Result<UploadVideoResponse>.Failure(Error.InternalServerError("The video upload could not be registered."));
        }

        return Result<UploadVideoResponse>.Success(new UploadVideoResponse
        {
            VideoId = video.Id,
            Status = video.Status.ToString()
        });
    }
}