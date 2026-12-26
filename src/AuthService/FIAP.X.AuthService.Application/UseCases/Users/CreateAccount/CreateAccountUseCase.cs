using FIAP.X.AuthService.Application.Abstractions;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Domain.Interfaces;
using FIAP.X.Shared.Results;

namespace FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;

public sealed class CreateAccountUseCase(IUserRepository userRepository, IPasswordService passwords) : ICreateAccountUseCase
{
    public async Task<Result<CreateAccountResponse>> ExecuteAsync(CreateAccountCommand command, CancellationToken cancellationToken = default)
    {
        if (!User.TryNormalizeEmail(command.Email, out var email))
            return Result<CreateAccountResponse>.Failure(Error.BadRequest("A valid email address is required."));

        if (!User.IsValidPassword(command.Password))
        {
            var message = $"Password must contain {User.MinPasswordLength} to {User.MaxPasswordLength} characters and cannot be blank.";
            return Result<CreateAccountResponse>.Failure(Error.BadRequest(message));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var user = User.Create(email, passwords.Hash(email, command.Password));
        if (!await userRepository.TryAddAsync(user, cancellationToken))
            return Result<CreateAccountResponse>.Failure(Error.Conflict("This email address is already registered."));

        return Result<CreateAccountResponse>.Success(new CreateAccountResponse
        {
            UserId = user.Id,
            Email = user.Email
        });
    }
}