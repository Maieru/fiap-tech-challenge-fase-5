using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;

public interface IGetVideoUseCase
{
    Task<Result<GetVideoResponse>> ExecuteAsync(GetVideoCommand command, CancellationToken cancellationToken = default);
}
