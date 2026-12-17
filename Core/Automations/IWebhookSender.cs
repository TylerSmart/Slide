namespace App.Core.Automations;

public interface IWebhookSender
{
    Task<WebhookSendResult> SendAsync(
        string url,
        WebhookFormat format,
        string? secret,
        WebhookDispatchPayload payload,
        CancellationToken cancellationToken = default
    );
}
