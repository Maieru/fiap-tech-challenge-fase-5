using FIAP.X.Shared.Results;

namespace FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;

public interface ICreateAccountUseCase
{
    Task<Result<CreateAccountResponse>> ExecuteAsync(CreateAccountCommand command, CancellationToken cancellationToken = default);
}