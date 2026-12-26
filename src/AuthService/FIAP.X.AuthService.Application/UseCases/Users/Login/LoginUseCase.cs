using FIAP.X.AuthService.Application.Abstractions;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Domain.Interfaces;
using FIAP.X.Shared.Results;

namespace FIAP.X.AuthService.Application.UseCases.Users.Login;

public sealed class LoginUseCase(IUserRepository userRepository, IPasswordService passwords, IAccessTokenIssuer tokenIssuer) : ILoginUseCase
{
    public async Task<Result<LoginResponse>> ExecuteAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        if (!User.TryNormalizeEmail(command.Email, out var email))
            return Result<LoginResponse>.Failure(Error.BadRequest("A valid email address is required."));

        if (string.IsNullOrWhiteSpace(command.Password) || command.Password.Length > User.MaxPasswordLength)
            return Result<LoginResponse>.Failure(Error.BadRequest("A valid password is required."));

        var user = await userRepository.GetByEmailAsync(email, cancellationToken);
        if (!passwords.Verify(email, user?.PasswordHash, command.Password) || user is null)
            return Result<LoginResponse>.Failure(Error.Unauthorized("Invalid email or password."));

        cancellationToken.ThrowIfCancellationRequested();
        var token = tokenIssuer.Issue(user);
        return Result<LoginResponse>.Success(new LoginResponse
        {
            AccessToken = token.Token,
            ExpiresAt = token.ExpiresAt
        });
    }
}