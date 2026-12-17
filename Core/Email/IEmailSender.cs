namespace App.Core.Email;

public interface IEmailSender
{
    bool IsConfigured { get; }

    Task<bool> SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default
    );
}
