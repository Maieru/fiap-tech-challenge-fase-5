using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Infrastructure.Persistence.Entities;

namespace FIAP.X.AuthService.Infrastructure.Persistence.Mappers;

public static class UserMapper
{
    public static UserEntity ToEntity(User user)
    {
        return new UserEntity
        {
            Id = user.Id,
            Email = user.Email,
            PasswordHash = user.PasswordHash
        };
    }

    public static User ToDomain(UserEntity entity)
    {
        return User.Rehydrate(entity.Id, entity.Email, entity.PasswordHash);
    }
}