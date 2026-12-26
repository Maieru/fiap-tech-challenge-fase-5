using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;

public sealed class DeleteVideoUseCase(IVideoRepository videoRepository, IVideoStorage storage) : IDeleteVideoUseCase
{
    public async Task<Result<DeleteVideoResponse>> ExecuteAsync(DeleteVideoCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<DeleteVideoResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        if (command.VideoId == Guid.Empty)
            return Result<DeleteVideoResponse>.Failure(Error.BadRequest("A valid video identifier is required."));

        var video = await videoRepository.GetByIdForOwnerAsync(command.VideoId, command.OwnerId, cancellationToken);
        if (video is null)
            return Result<DeleteVideoResponse>.Failure(Error.NotFound("Video not found."));

        // Keep the keys in the database until all objects are gone so a failed delete can be retried.
        var error = await storage.DeleteVideoAsync(video.Id, video.ObjectKey, cancellationToken);
        if (error.Code != ErrorCode.None)
            return Result<DeleteVideoResponse>.Failure(error);

        if (!await videoRepository.DeleteForOwnerAsync(video.Id, command.OwnerId, cancellationToken))
            return Result<DeleteVideoResponse>.Failure(Error.NotFound("Video not found."));

        return Result<DeleteVideoResponse>.Success(new DeleteVideoResponse(video.Id));
    }
}