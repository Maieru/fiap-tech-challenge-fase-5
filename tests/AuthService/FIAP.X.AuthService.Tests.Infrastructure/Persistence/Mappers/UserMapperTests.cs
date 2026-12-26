using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Infrastructure.Persistence.Mappers;
using Xunit;

namespace FIAP.X.AuthService.Tests.Infrastructure.Persistence.Mappers;

public sealed class UserMapperTests
{
    [Fact]
    public void Preserves_the_identity_and_hash_when_rehydrating_a_user()
    {
        var user = User.Create("ana@example.com", "hash");

        var restored = UserMapper.ToDomain(UserMapper.ToEntity(user));

        Assert.Equal(user.Id, restored.Id);
        Assert.Equal(user.Email, restored.Email);
        Assert.Equal(user.PasswordHash, restored.PasswordHash);
    }
}