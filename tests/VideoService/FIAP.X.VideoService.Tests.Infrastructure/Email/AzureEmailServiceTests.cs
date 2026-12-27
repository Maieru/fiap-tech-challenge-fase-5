using Azure;
using Azure.Communication.Email;
using FIAP.X.VideoService.Infrastructure.Email;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Email;

public sealed class AzureEmailServiceTests
{
    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    [InlineData("Canceled")]
    [InlineData("Running")]
    public async Task Only_confirms_success_for_a_single_plain_text_message(string status)
    {
        using var source = new CancellationTokenSource();
        var operation = new Mock<EmailSendOperation>();
        operation.SetupGet(o => o.HasValue).Returns(true);
        operation.SetupGet(o => o.Value).Returns(EmailModelFactory.EmailSendResult("id", new EmailSendStatus(status)));
        var client = new Mock<EmailClient>(MockBehavior.Strict);
        client.Setup(s => s.SendAsync(WaitUntil.Completed, It.Is<EmailMessage>(message =>
            message.SenderAddress == "sender@example.com" &&
            message.Recipients.To.Single().Address == "user@example.com" &&
            message.Content.Subject == "Vídeo" &&
            message.Content.PlainText == "Falha"), source.Token))
            .ReturnsAsync(operation.Object);

        var service = new AzureEmailService(client.Object, "sender@example.com");
        var delivery = service.SendAsync("user@example.com", "Vídeo", "Falha", source.Token);
        if (status == "Succeeded")
            await delivery;
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => delivery);

        client.VerifyAll();
    }
}
