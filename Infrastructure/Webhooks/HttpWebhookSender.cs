using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using Microsoft.Extensions.Logging;

namespace App.Infrastructure.Webhooks;

public sealed class HttpWebhookSender(HttpClient httpClient, ILogger<HttpWebhookSender> logger)
    : IWebhookSender
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task<WebhookSendResult> SendAsync(
        string url,
        WebhookFormat format,
        string? secret,
        WebhookDispatchPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        )
        {
            return new WebhookSendResult(false, 0, "Invalid webhook URL.");
        }

        string bodyJson;
        if (format == WebhookFormat.Discord)
        {
            var discordPayload = new
            {
                content = $"**[{payload.BoardTitle}]** `{payload.EventType}` — {payload.Summary}",
                embeds = new[]
                {
                    new
                    {
                        title = payload.EventType,
                        description = payload.Summary,
                        color = 2450411,
                        timestamp = payload.OccurredAt.ToString("O"),
                    },
                },
            };
            bodyJson = JsonSerializer.Serialize(discordPayload, JsonOptions);
        }
        else
        {
            bodyJson = JsonSerializer.Serialize(payload, JsonOptions);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(bodyJson, Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("X-Slide-Event", payload.EventType);

        if (format == WebhookFormat.GenericJson && !string.IsNullOrWhiteSpace(secret))
        {
            var keyBytes = Encoding.UTF8.GetBytes(secret.Trim());
            var payloadBytes = Encoding.UTF8.GetBytes(bodyJson);
            var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
            var hex = Convert.ToHexStringLower(hash);
            request.Headers.TryAddWithoutValidation("X-Slide-Signature", $"sha256={hex}");
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var response = await httpClient.SendAsync(request, cts.Token);
            var code = (int)response.StatusCode;
            return response.IsSuccessStatusCode
                ? new WebhookSendResult(true, code)
                : new WebhookSendResult(false, code, $"HTTP {code} {response.ReasonPhrase}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Webhook delivery to {Host} failed.", uri.Host);
            return new WebhookSendResult(false, 0, ex.Message);
        }
    }
}
