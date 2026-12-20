using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;

public interface IUploadVideoUseCase
{
    Task<Result<UploadVideoResponse>> ExecuteAsync(UploadVideoCommand command, CancellationToken cancellationToken = default);
}
