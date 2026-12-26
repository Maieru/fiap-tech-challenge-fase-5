using System.Security.Cryptography;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace FIAP.X.AuthService.Tests.Infrastructure.Security;

public sealed class JwtAccessTokenIssuerTests
{
    [Fact]
    public async Task Issues_a_signed_token_with_the_video_owner_and_the_reported_expiration()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var options = new JwtOptions
        {
            Issuer = "fiap-auth",
            Audience = "fiap-video",
            SigningKey = Convert.ToBase64String(key),
            LifetimeMinutes = 60
        };
        var issuer = new JwtAccessTokenIssuer(Options.Create(options), TimeProvider.System);
        var user = User.Create("ana@example.com", "hash");

        var token = issuer.Issue(user);

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = options.Issuer,
            ValidAudience = options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.Zero
        });
        Assert.True(validation.IsValid);
        Assert.Equal(user.Id.ToString(), validation.Claims["sub"]);
        Assert.Equal(user.Email, validation.Claims["email"]);
        Assert.Equal(token.ExpiresAt.UtcDateTime, validation.SecurityToken.ValidTo);
        Assert.Equal(TimeSpan.FromHours(1), validation.SecurityToken.ValidTo - validation.SecurityToken.ValidFrom);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a base64 key")]
    [InlineData("c2hvcnQ=")]
    public void Rejects_missing_malformed_and_short_keys(string key)
    {
        Assert.False(new JwtOptions { SigningKey = key }.HasValidSigningKey());
    }
}