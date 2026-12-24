using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Domain.Interfaces;

namespace FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;

public sealed class ListVideosUseCase(IVideoRepository videoRepository) : IListVideosUseCase
{
    public async Task<Result<ListVideosResponse>> ExecuteAsync(ListVideosCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<ListVideosResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        var videos = await videoRepository.ListByOwnerAsync(command.OwnerId, cancellationToken);
        return Result<ListVideosResponse>.Success(new ListVideosResponse
        {
            Videos = videos.Select(video => new VideoSummary
            {
                VideoId = video.Id,
                OriginalName = video.OriginalName,
                SizeBytes = video.SizeBytes,
                UploadedAt = video.UploadedAt,
                Status = video.Status.ToString()
            }).ToArray()
        });
    }
}