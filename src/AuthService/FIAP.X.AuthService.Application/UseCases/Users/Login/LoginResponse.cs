namespace FIAP.X.AuthService.Application.UseCases.Users.Login;

public sealed class LoginResponse
{
    public required string AccessToken { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}