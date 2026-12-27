using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.SimpleEmailV2;
using Confluent.Kafka;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Interfaces;
using FIAP.X.VideoService.Infrastructure.Email;
using FIAP.X.VideoService.Infrastructure.Messaging;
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
        AddEmail(services, configuration);

        var bootstrapServers = configuration["Kafka:BootstrapServers"];
        if (!string.IsNullOrWhiteSpace(bootstrapServers))
        {
            services.AddSingleton<IProducer<string, string>>(_ => new ProducerBuilder<string, string>(new ProducerConfig
            {
                BootstrapServers = bootstrapServers,
                EnableIdempotence = true,
                Acks = Acks.All,
                MessageTimeoutMs = 15_000
            }).Build());
            services.AddScoped<IConsumer<string, string>>(_ => new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers,
                GroupId = configuration["Kafka:GroupId"] ?? "video-service",
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false,
                EnableAutoOffsetStore = false,
                AllowAutoCreateTopics = false
            }).Build());
            services.AddHostedService<OutboxPublisherWorker>();
            services.AddHostedService<VideoEventsConsumerWorker>();
        }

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

    private static void AddEmail(IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Email:Provider"];
        var from = configuration["Email:From"];
        if (string.IsNullOrWhiteSpace(provider) && string.IsNullOrWhiteSpace(from))
        {
            // Standalone API and migration tools can run without a mail transport.
            services.AddSingleton<IEmailService>(_ => throw new InvalidOperationException("Email delivery is not configured."));
            return;
        }

        if (from is null || !Video.IsValidEmail(from))
            throw new InvalidOperationException("Set Email__From to a valid sender address.");

        if (string.Equals(provider, "Mailpit", StringComparison.OrdinalIgnoreCase))
        {
            var host = configuration["Email:SmtpHost"] ?? "localhost";
            if (!int.TryParse(configuration["Email:SmtpPort"] ?? "1025", out var port) || port is < 1 or > 65535)
                throw new InvalidOperationException("Set Email__SmtpPort to a valid port number.");
            services.AddSingleton<IEmailService>(new MailpitEmailService(from, host, port));
        }
        else if (string.Equals(provider, "SES", StringComparison.OrdinalIgnoreCase))
        {
            var region = configuration["Email:Region"] ?? configuration["AWS_REGION"] ?? configuration["Storage:Region"] ?? "us-east-1";
            services.AddSingleton<IAmazonSimpleEmailServiceV2>(_ => new AmazonSimpleEmailServiceV2Client(RegionEndpoint.GetBySystemName(region)));
            services.AddSingleton<IEmailService>(sp => new SesEmailService(sp.GetRequiredService<IAmazonSimpleEmailServiceV2>(), from));
        }
        else
        {
            throw new InvalidOperationException("Set Email__Provider to Mailpit or SES.");
        }

        services.AddHostedService<FailureEmailWorker>();
    }
}