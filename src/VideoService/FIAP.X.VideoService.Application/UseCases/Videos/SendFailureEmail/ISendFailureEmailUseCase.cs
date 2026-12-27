using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;

public interface ISendFailureEmailUseCase
{
    Task<Result<SendFailureEmailResponse>> ExecuteAsync(SendFailureEmailCommand command, CancellationToken cancellationToken = default);
}