using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Domain.Interfaces;
using FIAP.X.AuthService.Infrastructure.Persistence.Mappers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FIAP.X.AuthService.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AuthDbContext db) : IUserRepository
{
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var entity = await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Email == email, cancellationToken);
        return entity is null ? null : UserMapper.ToDomain(entity);
    }

    public async Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default)
    {
        var entity = UserMapper.ToEntity(user);
        db.Users.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: AuthDbContext.EmailIndex })
        {
            db.Entry(entity).State = EntityState.Detached;
            return false;
        }
    }
}