using FIAP.X.AuthService.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace FIAP.X.AuthService.Infrastructure.Security;

public sealed class IdentityPasswordService : IPasswordService
{
    private readonly PasswordHasher<string> _hasher = new();

    public string Hash(string email, string password)
    {
        return _hasher.HashPassword(email, password);
    }

    public bool Verify(string email, string? passwordHash, string password)
    {
        if (passwordHash is null)
        {
            // Perform the same password derivation work for an unknown email.
            _ = Hash(email, password);
            return false;
        }

        return _hasher.VerifyHashedPassword(email, passwordHash, password) != PasswordVerificationResult.Failed;
    }
}