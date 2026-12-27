using Azure;
using Azure.Communication.Email;
using FIAP.X.VideoService.Application.Abstractions;

namespace FIAP.X.VideoService.Infrastructure.Email;

internal sealed class AzureEmailService(EmailClient client, string from) : IEmailService
{
    public async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        var message = new EmailMessage(from, recipient, new EmailContent(subject) { PlainText = body });
        var operation = await client.SendAsync(WaitUntil.Completed, message, cancellationToken);
        if (!operation.HasValue || operation.Value.Status != EmailSendStatus.Succeeded)
            throw new InvalidOperationException("Azure Communication Services did not confirm the email submission.");
    }
}