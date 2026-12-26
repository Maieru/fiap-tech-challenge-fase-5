using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;

public interface IDeleteVideoUseCase
{
    Task<Result<DeleteVideoResponse>> ExecuteAsync(DeleteVideoCommand command, CancellationToken cancellationToken = default);
}