namespace FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;

public sealed class CreateAccountResponse
{
    public Guid UserId { get; init; }
    public required string Email { get; init; }
}