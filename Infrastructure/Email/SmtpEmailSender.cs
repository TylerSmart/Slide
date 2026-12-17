using System.Net;
using System.Net.Mail;
using App.Core.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace App.Infrastructure.Email;

public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.Host);

    public async Task<bool> SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default
    )
    {
        var cfg = options.Value;
        if (!IsConfigured || string.IsNullOrWhiteSpace(toEmail))
        {
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(
                    string.IsNullOrWhiteSpace(cfg.FromAddress)
                        ? "slide@selfhosted.app"
                        : cfg.FromAddress,
                    cfg.FromName
                ),
                Subject = subject,
                Body = string.IsNullOrWhiteSpace(htmlBody) ? textBody : htmlBody,
                IsBodyHtml = !string.IsNullOrWhiteSpace(htmlBody),
            };
            message.To.Add(new MailAddress(toEmail));

            using var client = new SmtpClient(cfg.Host, cfg.Port)
            {
                EnableSsl = cfg.UseSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
            };

            if (!string.IsNullOrWhiteSpace(cfg.Username))
            {
                client.Credentials = new NetworkCredential(cfg.Username, cfg.Password);
            }

            await client.SendMailAsync(message, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP delivery to {Email} failed.", toEmail);
            return false;
        }
    }
}
