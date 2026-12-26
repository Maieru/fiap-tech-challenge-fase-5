namespace FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;

public sealed class CreateAccountCommand
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
}