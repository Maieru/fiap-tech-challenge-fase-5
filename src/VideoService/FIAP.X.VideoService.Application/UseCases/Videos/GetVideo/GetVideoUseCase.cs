using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;

public sealed class GetVideoUseCase(IVideoRepository videoRepository, IVideoStorage storage) : IGetVideoUseCase
{
    public async Task<Result<GetVideoResponse>> ExecuteAsync(GetVideoCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<GetVideoResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        if (command.VideoId == Guid.Empty)
            return Result<GetVideoResponse>.Failure(Error.BadRequest("A valid video identifier is required."));

        var video = await videoRepository.GetByIdForOwnerAsync(command.VideoId, command.OwnerId, cancellationToken);
        if (video is null)
            return Result<GetVideoResponse>.Failure(Error.NotFound("Video not found."));

        var content = await storage.OpenReadAsync(video.ObjectKey, cancellationToken);
        if (!content.IsSuccess)
            return Result<GetVideoResponse>.Failure(content.Error);

        return Result<GetVideoResponse>.Success(new GetVideoResponse
        {
            FileName = video.OriginalName,
            Content = content.Value
        });
    }
}
