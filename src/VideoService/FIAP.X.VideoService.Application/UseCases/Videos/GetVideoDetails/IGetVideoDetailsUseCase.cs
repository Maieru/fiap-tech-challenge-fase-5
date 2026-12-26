using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;

public interface IGetVideoDetailsUseCase
{
    Task<Result<GetVideoDetailsResponse>> ExecuteAsync(GetVideoDetailsCommand command, CancellationToken cancellationToken = default);
}