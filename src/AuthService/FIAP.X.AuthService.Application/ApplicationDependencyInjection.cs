using FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;
using FIAP.X.AuthService.Application.UseCases.Users.Login;
using Microsoft.Extensions.DependencyInjection;

namespace FIAP.X.AuthService.Application;

public static class ApplicationDependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICreateAccountUseCase, CreateAccountUseCase>();
        services.AddScoped<ILoginUseCase, LoginUseCase>();
        return services;
    }
}