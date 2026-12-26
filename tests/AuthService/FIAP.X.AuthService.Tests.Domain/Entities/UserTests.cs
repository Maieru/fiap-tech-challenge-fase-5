using FIAP.X.AuthService.Domain.Entities;
using Xunit;

namespace FIAP.X.AuthService.Tests.Domain.Entities;

public sealed class UserTests
{
    [Fact]
    public void Creates_a_distinct_identity_with_a_normalized_email()
    {
        var user = User.Create("  Ana@Example.COM ", "hash");

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("hash", user.PasswordHash);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("Ana <ana@example.com>")]
    [InlineData("ana@example.com\r\nother@example.com")]
    public void Rejects_invalid_addresses(string email)
    {
        Assert.Throws<ArgumentException>(() => User.Create(email, "hash"));
    }

    [Fact]
    public void Enforces_password_length_and_rejects_blank_passwords()
    {
        Assert.False(User.IsValidPassword(new string(' ', User.MinPasswordLength)));
        Assert.False(User.IsValidPassword(new string('a', User.MinPasswordLength - 1)));
        Assert.True(User.IsValidPassword(new string('a', User.MinPasswordLength)));
        Assert.True(User.IsValidPassword(new string('a', User.MaxPasswordLength)));
        Assert.False(User.IsValidPassword(new string('a', User.MaxPasswordLength + 1)));
    }
}