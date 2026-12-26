using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace FIAP.X.AuthService.Domain.Entities;

public sealed class User
{
    public const int MaxEmailLength = 254;
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;

    public Guid Id { get; }
    public string Email { get; }
    public string PasswordHash { get; }

    private User(Guid id, string email, string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        Id = id;
        Email = email;
        PasswordHash = passwordHash;
    }

    public static bool TryNormalizeEmail(string? email, [NotNullWhen(true)] out string? normalizedEmail)
    {
        normalizedEmail = email?.Trim().ToLowerInvariant();
        return normalizedEmail is { Length: > 0 and <= MaxEmailLength }
            && !normalizedEmail.Any(char.IsControl)
            && MailAddress.TryCreate(normalizedEmail, out var address)
            && address.Address == normalizedEmail;
    }

    public static bool IsValidPassword([NotNullWhen(true)] string? password)
    {
        return !string.IsNullOrWhiteSpace(password) && password.Length is >= MinPasswordLength and <= MaxPasswordLength;
    }

    public static User Create(string email, string passwordHash)
    {
        if (!TryNormalizeEmail(email, out var normalizedEmail))
            throw new ArgumentException("Invalid email address.", nameof(email));

        return new User(Guid.NewGuid(), normalizedEmail, passwordHash);
    }

    public static User Rehydrate(Guid id, string email, string passwordHash)
    {
        return new User(id, email, passwordHash);
    }
}