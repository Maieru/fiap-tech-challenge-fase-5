using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FIAP.X.AuthService.API.Controllers;
using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Domain.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FIAP.X.AuthService.Tests.API.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task Registers_and_authenticates_without_exposing_passwords()
    {
        await using var factory = new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Auth", "Host=localhost;Database=auth_test");
            builder.UseSetting("Database:MigrateOnStartup", "false");
            builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            builder.ConfigureServices(services => services.AddSingleton<IUserRepository, TestRepository>());
        });
        using var client = factory.CreateClient();
        var credentials = new { email = "ana@example.com", password = "example password" };

        var created = await client.PostAsJsonAsync("/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var account = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, account.GetProperty("userId").GetGuid());
        Assert.Equal(credentials.email, account.GetProperty("email").GetString());
        Assert.False(account.TryGetProperty("password", out _));
        Assert.False(account.TryGetProperty("passwordHash", out _));

        var duplicate = await client.PostAsJsonAsync("/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var denied = await client.PostAsJsonAsync("/auth/login", new { credentials.email, password = "wrong password" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var login = await client.PostAsJsonAsync("/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl?.NoStore);
        var response = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(response.GetProperty("accessToken").GetString()!);
        Assert.True(response.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
    }

    private sealed class TestRepository : IUserRepository
    {
        private User? _account;

        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken)
        {
            return Task.FromResult(_account?.Email == email ? _account : null);
        }

        public Task<bool> TryAddAsync(User user, CancellationToken cancellationToken)
        {
            if (_account is not null)
                return Task.FromResult(false);

            _account = user;
            return Task.FromResult(true);
        }
    }
}