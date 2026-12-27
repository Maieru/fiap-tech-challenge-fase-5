using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using FIAP.X.VideoService.Infrastructure.Email;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Email;

public sealed class SesEmailServiceTests
{
    [Theory]
    [InlineData("accepted")]
    [InlineData(null)]
    public async Task Requires_confirmation_for_a_single_utf8_message(string? messageId)
    {
        using var source = new CancellationTokenSource();
        var client = new Mock<IAmazonSimpleEmailServiceV2>(MockBehavior.Strict);
        client.Setup(s => s.SendEmailAsync(It.Is<SendEmailRequest>(request =>
            request.FromEmailAddress == "sender@example.com" &&
            request.Destination.ToAddresses.Single() == "user@example.com" &&
            request.Content.Simple.Subject.Data == "Vídeo" &&
            request.Content.Simple.Subject.Charset == "UTF-8" &&
            request.Content.Simple.Body.Text.Data == "Falha" &&
            request.Content.Simple.Body.Text.Charset == "UTF-8"), source.Token))
            .ReturnsAsync(new SendEmailResponse { MessageId = messageId });

        var service = new SesEmailService(client.Object, "sender@example.com");
        var delivery = service.SendAsync("user@example.com", "Vídeo", "Falha", source.Token);
        if (messageId is null)
            await Assert.ThrowsAsync<InvalidOperationException>(() => delivery);
        else
            await delivery;

        client.VerifyAll();
    }
}
