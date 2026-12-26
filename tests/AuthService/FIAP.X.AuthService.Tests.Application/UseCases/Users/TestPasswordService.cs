using FIAP.X.AuthService.Application.Abstractions;

namespace FIAP.X.AuthService.Tests.Application.UseCases.Users;

internal sealed class TestPasswordService : IPasswordService
{
    public string? HashedPassword { get; private set; }

    public string Hash(string email, string password)
    {
        HashedPassword = password;
        return "hash";
    }

    public bool Verify(string email, string? passwordHash, string password)
    {
        return passwordHash == "hash" && password == "correct password";
    }
}