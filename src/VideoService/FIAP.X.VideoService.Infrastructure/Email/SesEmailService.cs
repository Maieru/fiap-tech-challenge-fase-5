using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using FIAP.X.VideoService.Application.Abstractions;

namespace FIAP.X.VideoService.Infrastructure.Email;

internal sealed class SesEmailService(IAmazonSimpleEmailServiceV2 client, string from) : IEmailService
{
    public async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        var request = new SendEmailRequest
        {
            FromEmailAddress = from,
            Destination = new Destination { ToAddresses = [recipient] },
            Content = new EmailContent
            {
                Simple = new Message
                {
                    Subject = new Content { Charset = "UTF-8", Data = subject },
                    Body = new Body { Text = new Content { Charset = "UTF-8", Data = body } }
                }
            }
        };
        var response = await client.SendEmailAsync(request, cancellationToken);
        if (string.IsNullOrWhiteSpace(response.MessageId))
            throw new InvalidOperationException("SES did not confirm email acceptance.");
    }
}