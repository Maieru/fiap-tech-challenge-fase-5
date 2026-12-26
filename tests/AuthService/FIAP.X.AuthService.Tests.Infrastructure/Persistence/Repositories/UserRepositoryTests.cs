using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Infrastructure.Persistence;
using FIAP.X.AuthService.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FIAP.X.AuthService.Tests.Infrastructure.Persistence.Repositories;

public sealed class UserRepositoryTests
{
    [Fact]
    public async Task Finds_the_persisted_user_only_by_the_normalized_email()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new AuthDbContext(options);
        var repository = new UserRepository(db);
        var user = User.Create(" User@Example.com ", "hash");

        Assert.True(await repository.TryAddAsync(user));
        db.ChangeTracker.Clear();

        Assert.Null(await repository.GetByEmailAsync("other@example.com"));
        var found = await repository.GetByEmailAsync("user@example.com");
        Assert.NotNull(found);
        Assert.Equal(user.Id, found.Id);
        Assert.Equal(user.PasswordHash, found.PasswordHash);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
