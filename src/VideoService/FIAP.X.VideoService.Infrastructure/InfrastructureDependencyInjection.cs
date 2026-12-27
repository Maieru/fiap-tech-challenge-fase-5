using Azure.Communication.Email;
using Azure.Identity;
using Confluent.Kafka;
using FIAP.X.Shared.Azure;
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

        var kafka = VideoCloudClients.Kafka(configuration);
        if (kafka is not null)
        {
            services.AddSingleton<IProducer<string, string>>(_ =>
                new ProducerBuilder<string, string>(VideoCloudClients.Producer(kafka)).Build());
            services.AddScoped<IConsumer<string, string>>(_ =>
                new ConsumerBuilder<string, string>(VideoCloudClients.Consumer(kafka, configuration["Kafka:GroupId"] ?? "video-service")).Build());
            services.AddHostedService<OutboxPublisherWorker>();
            services.AddHostedService<VideoEventsConsumerWorker>();
        }

        services.AddSingleton(_ => VideoCloudClients.CreateContainerClient(configuration));
        services.AddScoped<IVideoStorage, BlobVideoStorage>();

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
        else if (string.Equals(provider, "Azure", StringComparison.OrdinalIgnoreCase))
        {
            var endpoint = VideoCloudClients.RequireHttpsEndpoint(configuration["Email:Endpoint"], "Email__Endpoint");
            services.AddSingleton(_ => new EmailClient(endpoint, new DefaultAzureCredential()));
            services.AddSingleton<IEmailService>(sp => new AzureEmailService(sp.GetRequiredService<EmailClient>(), from));
        }
        else
        {
            throw new InvalidOperationException("Set Email__Provider to Mailpit or Azure.");
        }

        services.AddHostedService<FailureEmailWorker>();
    }
}