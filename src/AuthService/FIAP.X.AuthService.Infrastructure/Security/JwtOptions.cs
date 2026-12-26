namespace FIAP.X.AuthService.Infrastructure.Security;

public sealed class JwtOptions
{
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public string SigningKey { get; init; } = string.Empty;
    public int LifetimeMinutes { get; init; }

    public bool HasValidSigningKey()
    {
        if (string.IsNullOrWhiteSpace(SigningKey))
            return false;

        var buffer = new byte[SigningKey.Length];
        return Convert.TryFromBase64String(SigningKey, buffer, out var length) && length >= 32;
    }
}