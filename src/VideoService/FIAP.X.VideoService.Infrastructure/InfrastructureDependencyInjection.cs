using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Interfaces;
using FIAP.X.VideoService.Infrastructure.Persistence;
using FIAP.X.VideoService.Infrastructure.Persistence.Repositories;
using FIAP.X.VideoService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FIAP.X.VideoService.Infrastructure;

public static class InfrastructureDependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VideoDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Videos") ??
                throw new InvalidOperationException("Set ConnectionStrings__Videos.")));
        services.AddScoped<IVideoRepository, VideoRepository>();

        services.AddSingleton<IAmazonS3>(_ =>
        {
            var endpoint = configuration["Storage:ServiceUrl"];
            var region = configuration["Storage:Region"] ?? "us-east-1";
            var options = string.IsNullOrWhiteSpace(endpoint)
                ? new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(region) }
                : new AmazonS3Config
                {
                    ServiceURL = endpoint,
                    ForcePathStyle = true,
                    AuthenticationRegion = region,
                    RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                    ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
                };
            return new AmazonS3Client(options);
        });
        services.AddScoped<IVideoStorage>(provider =>
            new S3VideoStorage(provider.GetRequiredService<IAmazonS3>(), configuration["Storage:Bucket"] ?? "fiap-videos",
                provider.GetRequiredService<ILogger<S3VideoStorage>>()));

        return services;
    }
}