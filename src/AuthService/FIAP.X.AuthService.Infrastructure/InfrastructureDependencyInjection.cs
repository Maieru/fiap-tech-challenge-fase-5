using FIAP.X.AuthService.Application.Abstractions;
using FIAP.X.AuthService.Domain.Interfaces;
using FIAP.X.AuthService.Infrastructure.Persistence;
using FIAP.X.AuthService.Infrastructure.Persistence.Repositories;
using FIAP.X.AuthService.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FIAP.X.AuthService.Infrastructure;

public static class InfrastructureDependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Auth");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set ConnectionStrings__Auth.");

        services.AddDbContext<AuthDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordService, IdentityPasswordService>();
        services.AddSingleton(TimeProvider.System);
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection("Jwt"))
            .Validate(jwt => !string.IsNullOrWhiteSpace(jwt.Issuer) && !string.IsNullOrWhiteSpace(jwt.Audience), "Set Jwt__Issuer and Jwt__Audience.")
            .Validate(jwt => jwt.LifetimeMinutes > 0, "Jwt__LifetimeMinutes must be positive.")
            .Validate(jwt => jwt.HasValidSigningKey(), "Set Jwt__SigningKey to a Base64 key of at least 32 bytes.")
            .ValidateOnStart();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        return services;
    }
}