using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;

public interface IGetVideoZipUseCase
{
    Task<Result<GetVideoZipResponse>> ExecuteAsync(GetVideoZipCommand command, CancellationToken cancellationToken = default);
}