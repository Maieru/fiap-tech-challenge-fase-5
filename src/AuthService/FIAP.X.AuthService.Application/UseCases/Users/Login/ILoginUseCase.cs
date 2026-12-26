using FIAP.X.Shared.Results;

namespace FIAP.X.AuthService.Application.UseCases.Users.Login;

public interface ILoginUseCase
{
    Task<Result<LoginResponse>> ExecuteAsync(LoginCommand command, CancellationToken cancellationToken = default);
}