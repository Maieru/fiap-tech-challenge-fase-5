using FIAP.X.AuthService.Application.Abstractions;
using FIAP.X.AuthService.Application.UseCases.Users.Login;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.Shared.Results;
using Xunit;

namespace FIAP.X.AuthService.Tests.Application.UseCases.Users.Login;

public sealed class LoginUseCaseTests
{
    private static readonly User Account = User.Create("ana@example.com", "hash");
    private readonly TestUserRepository _repository = new(Account);
    private readonly TestIssuer _issuer = new();

    [Fact]
    public async Task Issues_a_token_for_the_persisted_user_after_verification()
    {
        using var source = new CancellationTokenSource();
        var useCase = new LoginUseCase(_repository, new TestPasswordService(), _issuer);

        var result = await useCase.ExecuteAsync(new LoginCommand { Email = " Ana@Example.com ", Password = "correct password" }, source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(source.Token, _repository.ReceivedToken);
        Assert.Same(Account, _issuer.Subject);
        Assert.Equal("token", result.Value.AccessToken);
        Assert.Equal(_issuer.ExpiresAt, result.Value.ExpiresAt);
    }

    [Theory]
    [InlineData("ana@example.com", "wrong password")]
    [InlineData("unknown@example.com", "correct password")]
    public async Task Returns_the_same_failure_for_unknown_accounts_and_incorrect_passwords(string email, string password)
    {
        var useCase = new LoginUseCase(_repository, new TestPasswordService(), _issuer);

        var result = await useCase.ExecuteAsync(new LoginCommand { Email = email, Password = password });

        Assert.Equal(Error.Unauthorized("Invalid email or password."), result.Error);
        Assert.Null(_issuer.Subject);
    }

    [Theory]
    [InlineData("invalid", "correct password")]
    [InlineData("ana@example.com", "")]
    public async Task Rejects_invalid_input_without_a_lookup(string email, string password)
    {
        var useCase = new LoginUseCase(_repository, new TestPasswordService(), _issuer);

        var result = await useCase.ExecuteAsync(new LoginCommand { Email = email, Password = password });

        Assert.Equal(ErrorCode.BadRequest, result.Error.Code);
        Assert.Null(_repository.ReceivedToken);
        Assert.Null(_issuer.Subject);
    }

    private sealed class TestIssuer : IAccessTokenIssuer
    {
        public User? Subject { get; private set; }
        public DateTimeOffset ExpiresAt { get; } = DateTimeOffset.UtcNow.AddHours(1);

        public (string Token, DateTimeOffset ExpiresAt) Issue(User user)
        {
            Subject = user;
            return ("token", ExpiresAt);
        }
    }
}