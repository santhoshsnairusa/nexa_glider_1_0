using System.Net;
using System.Net.Mail;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Authentication;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions options;

    public SmtpEmailSender(EmailOptions options)
    {
        this.options = options;
    }

    public async Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Host) || string.IsNullOrWhiteSpace(options.From))
        {
            throw new InvalidOperationException("Email is not configured.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(options.From),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(to);

        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(options.UserName))
        {
            client.Credentials = new NetworkCredential(options.UserName, options.Password);
        }

        await client.SendMailAsync(message, cancellationToken);
    }
}
