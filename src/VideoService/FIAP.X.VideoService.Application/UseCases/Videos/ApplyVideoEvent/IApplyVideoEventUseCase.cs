using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;

public interface IApplyVideoEventUseCase
{
    Task<Result<ApplyVideoEventResponse>> ExecuteAsync(ApplyVideoEventCommand command, CancellationToken cancellationToken = default);
}