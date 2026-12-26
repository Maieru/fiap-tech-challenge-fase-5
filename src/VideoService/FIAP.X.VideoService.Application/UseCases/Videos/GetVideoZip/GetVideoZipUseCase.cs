using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;

public sealed class GetVideoZipUseCase(IVideoRepository videoRepository, IVideoStorage storage) : IGetVideoZipUseCase
{
    public async Task<Result<GetVideoZipResponse>> ExecuteAsync(GetVideoZipCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<GetVideoZipResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        if (command.VideoId == Guid.Empty)
            return Result<GetVideoZipResponse>.Failure(Error.BadRequest("A valid video identifier is required."));

        var video = await videoRepository.GetByIdForOwnerAsync(command.VideoId, command.OwnerId, cancellationToken);
        if (video is null)
            return Result<GetVideoZipResponse>.Failure(Error.NotFound("Video not found."));

        var zipPath = video.DownloadableZipPath;
        if (string.IsNullOrWhiteSpace(zipPath))
            return Result<GetVideoZipResponse>.Failure(Error.Conflict("The processed ZIP is not available for this video."));

        var content = await storage.OpenReadAsync(zipPath, cancellationToken);
        if (!content.IsSuccess)
            return Result<GetVideoZipResponse>.Failure(content.Error);

        return Result<GetVideoZipResponse>.Success(new GetVideoZipResponse
        {
            FileName = Path.ChangeExtension(video.OriginalName, ".zip"),
            Content = content.Value
        });
    }
}