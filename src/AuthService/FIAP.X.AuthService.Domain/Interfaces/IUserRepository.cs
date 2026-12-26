using FIAP.X.AuthService.Domain.Entities;

namespace FIAP.X.AuthService.Domain.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default);
}