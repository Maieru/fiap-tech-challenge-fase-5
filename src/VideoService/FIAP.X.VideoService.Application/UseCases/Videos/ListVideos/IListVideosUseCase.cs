using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;

public interface IListVideosUseCase
{
    Task<Result<ListVideosResponse>> ExecuteAsync(ListVideosCommand command, CancellationToken cancellationToken = default);
}