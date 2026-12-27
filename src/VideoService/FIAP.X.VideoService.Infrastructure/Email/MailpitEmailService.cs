using FIAP.X.VideoService.Application.Abstractions;
using System.Net.Mail;
using System.Text;

namespace FIAP.X.VideoService.Infrastructure.Email;

internal sealed class MailpitEmailService(string from, string host, int port) : IEmailService
{
    public async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(host, port) { EnableSsl = true };
        using var message = new MailMessage(from, recipient, subject, body)
        {
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}