using FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.Shared.Results;
using Xunit;

namespace FIAP.X.AuthService.Tests.Application.UseCases.Users.CreateAccount;

public sealed class CreateAccountUseCaseTests
{
    private static readonly CreateAccountCommand Command = new() { Email = " Ana@Example.com ", Password = " correct password " };

    [Fact]
    public async Task Saves_only_the_hash_and_returns_the_created_identity()
    {
        using var source = new CancellationTokenSource();
        var repository = new TestUserRepository();
        var passwords = new TestPasswordService();
        var useCase = new CreateAccountUseCase(repository, passwords);

        var result = await useCase.ExecuteAsync(Command, source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(Command.Password, passwords.HashedPassword);
        Assert.Equal(source.Token, repository.ReceivedToken);
        Assert.NotNull(repository.Added);
        Assert.Equal("hash", repository.Added.PasswordHash);
        Assert.Equal(repository.Added.Id, result.Value.UserId);
        Assert.Equal("ana@example.com", result.Value.Email);
    }

    [Theory]
    [InlineData("invalid", "correct password")]
    [InlineData("ana@example.com", "short")]
    public async Task Rejects_invalid_input_before_hashing_or_writing(string email, string password)
    {
        var repository = new TestUserRepository();
        var passwords = new TestPasswordService();
        var useCase = new CreateAccountUseCase(repository, passwords);

        var result = await useCase.ExecuteAsync(new CreateAccountCommand { Email = email, Password = password });

        Assert.Equal(ErrorCode.BadRequest, result.Error.Code);
        Assert.Null(passwords.HashedPassword);
        Assert.Null(repository.ReceivedToken);
    }

    [Fact]
    public async Task Reports_conflict_when_the_repository_rejects_a_duplicate_email()
    {
        var repository = new TestUserRepository(User.Create("ana@example.com", "previous hash"));
        var useCase = new CreateAccountUseCase(repository, new TestPasswordService());

        var result = await useCase.ExecuteAsync(Command);

        Assert.Equal(ErrorCode.Conflict, result.Error.Code);
        Assert.Null(repository.Added);
    }
}