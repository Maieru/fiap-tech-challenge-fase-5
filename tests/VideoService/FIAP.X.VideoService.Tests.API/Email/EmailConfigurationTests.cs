using Azure;
using Azure.Communication.Email;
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
    public async Task Azure_configuration_sends_through_the_sdk_with_the_configured_sender()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(Configuration("Azure", "sender@example.com"));
        var operation = new Mock<EmailSendOperation>();
        operation.SetupGet(o => o.HasValue).Returns(true);
        operation.SetupGet(o => o.Value).Returns(EmailModelFactory.EmailSendResult("accepted", EmailSendStatus.Succeeded));
        var email = new Mock<EmailClient>(MockBehavior.Strict);
        email.Setup(s => s.SendAsync(WaitUntil.Completed, It.Is<EmailMessage>(r =>
                r.SenderAddress == "sender@example.com" && r.Recipients.To.Single().Address == "owner@example.com"),
            CancellationToken.None)).ReturnsAsync(operation.Object);
        services.AddSingleton(email.Object);
        await using var provider = services.BuildServiceProvider();
        Assert.Single(provider.GetServices<IHostedService>());
        await using var scope = provider.CreateAsyncScope();
        var useCase = scope.ServiceProvider.GetRequiredService<ISendFailureEmailUseCase>();
        var video = Video.Create(Guid.NewGuid(), "owner", "aula.mp4", "private.mp4", 42, DateTimeOffset.UtcNow, "owner@example.com");
        video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid()));

        var result = await useCase.ExecuteAsync(new(video));

        Assert.True(result.IsSuccess);
        email.VerifyAll();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://fiap-test.communication.azure.com")]
    [InlineData("https://fiap-test.communication.azure.com/path")]
    public void Requires_the_communication_services_https_endpoint(string? endpoint)
    {
        var services = new ServiceCollection();
        var config = Configuration("Azure", "sender@example.com");
        config["Email:Endpoint"] = endpoint;
        Assert.Throws<InvalidOperationException>(() => services.AddInfrastructure(config));
    }

    [Theory]
    [InlineData("Azure", null)]
    [InlineData("Azure", "invalid")]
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
            ["Email:Endpoint"] = "https://fiap-test.communication.azure.com"
        }).Build();
    }
}
