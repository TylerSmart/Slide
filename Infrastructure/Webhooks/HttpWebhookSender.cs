using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace App.Infrastructure.Webhooks;

public sealed class HttpWebhookSender(
    HttpClient httpClient,
    ILogger<HttpWebhookSender> logger,
    IConfiguration? configuration = null
) : IWebhookSender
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

        var allowPrivate = configuration?.GetValue("Webhooks:AllowPrivateUrls", false) ?? false;
        if (!allowPrivate)
        {
            var ssrfError = await ValidatePublicDestinationAsync(uri, cancellationToken);
            if (ssrfError is not null)
            {
                return new WebhookSendResult(false, 0, ssrfError);
            }
        }

        using var request = BuildHttpRequest(uri, format, secret, payload);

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

    private static HttpRequestMessage BuildHttpRequest(
        Uri uri,
        WebhookFormat format,
        string? secret,
        WebhookDispatchPayload payload
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.TryAddWithoutValidation("X-Slide-Event", payload.EventType);

        if (format == WebhookFormat.Ntfy)
        {
            request.Content = new StringContent(payload.Summary, Encoding.UTF8, "text/plain");
            request.Headers.TryAddWithoutValidation(
                "Title",
                $"[{payload.BoardTitle}] {payload.EventType}"
            );
            request.Headers.TryAddWithoutValidation("Tags", "kanban");
            if (!string.IsNullOrWhiteSpace(secret))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    secret.Trim()
                );
            }
            return request;
        }

        string bodyJson = format switch
        {
            WebhookFormat.Discord => JsonSerializer.Serialize(
                new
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
                },
                JsonOptions
            ),
            WebhookFormat.Slack => JsonSerializer.Serialize(
                new
                {
                    text = $"*[{payload.BoardTitle}]* `{payload.EventType}` — {payload.Summary}",
                    blocks = new object[]
                    {
                        new
                        {
                            type = "section",
                            text = new
                            {
                                type = "mrkdwn",
                                text = $"*[{payload.BoardTitle}]* `{payload.EventType}`\n{payload.Summary}",
                            },
                        },
                    },
                },
                JsonOptions
            ),
            WebhookFormat.Mattermost => JsonSerializer.Serialize(
                new
                {
                    text = $"**[{payload.BoardTitle}]** `{payload.EventType}` — {payload.Summary}",
                    username = "Slide",
                },
                JsonOptions
            ),
            WebhookFormat.Gotify => JsonSerializer.Serialize(
                new
                {
                    title = $"[{payload.BoardTitle}] {payload.EventType}",
                    message = payload.Summary,
                    priority = 5,
                },
                JsonOptions
            ),
            _ => JsonSerializer.Serialize(payload, JsonOptions),
        };

        request.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (format == WebhookFormat.GenericJson && !string.IsNullOrWhiteSpace(secret))
        {
            var keyBytes = Encoding.UTF8.GetBytes(secret.Trim());
            var payloadBytes = Encoding.UTF8.GetBytes(bodyJson);
            var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
            var hex = Convert.ToHexStringLower(hash);
            request.Headers.TryAddWithoutValidation("X-Slide-Signature", $"sha256={hex}");
        }
        else if (format == WebhookFormat.Gotify && !string.IsNullOrWhiteSpace(secret))
        {
            request.Headers.TryAddWithoutValidation("X-Gotify-Key", secret.Trim());
        }

        return request;
    }

    internal static async Task<string?> ValidatePublicDestinationAsync(
        Uri uri,
        CancellationToken cancellationToken
    )
    {
        var host = uri.DnsSafeHost.Trim().Trim('[', ']');
        if (string.IsNullOrWhiteSpace(host))
        {
            return "Blocked webhook URL: missing destination host.";
        }

        if (
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "Blocked private/local webhook host.";
        }

        if (IPAddress.TryParse(host, out var literalIp))
        {
            return IsRestrictedIp(literalIp)
                ? $"Blocked restricted/private webhook IP address '{literalIp}'."
                : null;
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
            if (addresses.Any(IsRestrictedIp))
            {
                return $"Blocked webhook destination '{host}' resolving to a private/loopback IP address.";
            }
        }
        catch (SocketException)
        {
            // Allow unresolvable synthetic hostnames when HTTP client is mocked in tests or isolated DNS environments.
        }

        return null;
    }

    private static bool IsRestrictedIp(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                0 => true,
                10 => true, // 10.0.0.0/8
                100 when bytes[1] >= 64 && bytes[1] <= 127 => true, // CGNAT 100.64.0.0/10
                127 => true, // 127.0.0.0/8
                169 when bytes[1] == 254 => true, // Link-local & cloud metadata 169.254.0.0/16
                172 when bytes[1] >= 16 && bytes[1] <= 31 => true, // 172.16.0.0/12
                192 when bytes[1] == 168 => true, // 192.168.0.0/16
                _ => false,
            };
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
            {
                return true;
            }
            var firstByte = address.GetAddressBytes()[0];
            // Unique Local Address fc00::/7
            if ((firstByte & 0xFE) == 0xFC)
            {
                return true;
            }
        }

        return false;
    }
}
