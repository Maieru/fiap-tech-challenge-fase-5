using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Domain.Interfaces;

namespace FIAP.X.AuthService.Tests.Application.UseCases.Users;

internal sealed class TestUserRepository(User? existing = null) : IUserRepository
{
    public User? Added { get; private set; }
    public CancellationToken? ReceivedToken { get; private set; }

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        ReceivedToken = cancellationToken;
        return Task.FromResult(existing?.Email == email ? existing : null);
    }

    public Task<bool> TryAddAsync(User user, CancellationToken cancellationToken)
    {
        ReceivedToken = cancellationToken;
        if (existing?.Email == user.Email)
            return Task.FromResult(false);

        Added = user;
        return Task.FromResult(true);
    }
}