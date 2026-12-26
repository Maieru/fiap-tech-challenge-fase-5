using FIAP.X.AuthService.Infrastructure.Security;
using Xunit;

namespace FIAP.X.AuthService.Tests.Infrastructure.Security;

public sealed class IdentityPasswordServiceTests
{
    [Fact]
    public void Salts_passwords_and_verifies_only_the_exact_input()
    {
        const string email = "ana@example.com";
        const string password = " example password ";
        var passwords = new IdentityPasswordService();

        var hash = passwords.Hash(email, password);

        Assert.NotEqual(password, hash);
        Assert.NotEqual(hash, passwords.Hash(email, password));
        Assert.True(passwords.Verify(email, hash, password));
        Assert.False(passwords.Verify(email, hash, password.Trim()));
        Assert.False(passwords.Verify(email, null, password));
    }
}