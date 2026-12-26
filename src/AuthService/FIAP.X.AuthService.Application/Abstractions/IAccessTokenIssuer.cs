using FIAP.X.AuthService.Domain.Entities;

namespace FIAP.X.AuthService.Application.Abstractions;

public interface IAccessTokenIssuer
{
    (string Token, DateTimeOffset ExpiresAt) Issue(User user);
}