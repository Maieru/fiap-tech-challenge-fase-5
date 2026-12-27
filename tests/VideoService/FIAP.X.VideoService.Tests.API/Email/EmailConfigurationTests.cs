using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.API.Email;

public sealed class EmailConfigurationTests
{
    [Fact]
    public async Task Ses_configuration_sends_through_the_sdk_with_the_configured_sender()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(Configuration("SES", "sender@example.com"));
        var ses = new Mock<IAmazonSimpleEmailServiceV2>(MockBehavior.Strict);
        ses.Setup(s => s.SendEmailAsync(It.Is<SendEmailRequest>(r =>
                r.FromEmailAddress == "sender@example.com" && r.Destination.ToAddresses.Single() == "owner@example.com"),
            CancellationToken.None)).ReturnsAsync(new SendEmailResponse { MessageId = "accepted" });
        services.AddSingleton(ses.Object);
        await using var provider = services.BuildServiceProvider();
        Assert.Single(provider.GetServices<IHostedService>());
        await using var scope = provider.CreateAsyncScope();
        var useCase = scope.ServiceProvider.GetRequiredService<ISendFailureEmailUseCase>();
        var video = Video.Create(Guid.NewGuid(), "owner", "aula.mp4", "private.mp4", 42, DateTimeOffset.UtcNow, "owner@example.com");
        video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid()));

        var result = await useCase.ExecuteAsync(new(video));

        Assert.True(result.IsSuccess);
        ses.VerifyAll();
    }

    [Theory]
    [InlineData("SES", null)]
    [InlineData("SES", "invalid")]
    [InlineData("Unknown", "sender@example.com")]
    public void Rejects_incomplete_or_unsupported_configuration(string provider, string? sender)
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddInfrastructure(Configuration(provider, sender)));
    }

    private static IConfiguration Configuration(string provider, string? sender)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:Provider"] = provider,
            ["Email:From"] = sender,
            ["Email:Region"] = "us-east-1"
        }).Build();
    }
}
