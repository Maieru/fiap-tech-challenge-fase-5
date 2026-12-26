namespace FIAP.X.AuthService.Application.Abstractions;

public interface IPasswordService
{
    string Hash(string email, string password);
    bool Verify(string email, string? passwordHash, string password);
}