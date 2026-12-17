using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Email;
using App.Infrastructure.Email;
using App.Infrastructure.Webhooks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.Infrastructure.UnitTests;

[TestClass]
public sealed class HttpWebhookSenderTests
{
    [TestMethod]
    public async Task SendAsync_GenericJsonWithSecret_SignsWithHmacSha256()
    {
        var handler = new CaptureHttpHandler(HttpStatusCode.OK);
        using var httpClient = new HttpClient(handler);
        var sender = new HttpWebhookSender(httpClient, NullLogger<HttpWebhookSender>.Instance);

        var payload = new WebhookDispatchPayload(
            Guid.NewGuid(),
            "Roadmap",
            "CardCreated",
            "Created SLD-1",
            DateTimeOffset.UtcNow
        );

        var result = await sender.SendAsync(
            "https://hooks.example.com/slide",
            WebhookFormat.GenericJson,
            "top-secret-key",
            payload
        );

        Assert.IsTrue(result.Success);
        Assert.AreEqual(200, result.StatusCode);
        Assert.AreEqual("CardCreated", handler.LastHeaders["X-Slide-Event"]);

        var sigHeader = handler.LastHeaders["X-Slide-Signature"];
        var expectedHex = Convert.ToHexStringLower(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes("top-secret-key"),
                Encoding.UTF8.GetBytes(handler.LastBody)
            )
        );
        Assert.AreEqual($"sha256={expectedHex}", sigHeader);
    }

    [TestMethod]
    public async Task SendAsync_DiscordFormat_WrapsEmbedPayload()
    {
        var handler = new CaptureHttpHandler(HttpStatusCode.NoContent);
        using var httpClient = new HttpClient(handler);
        var sender = new HttpWebhookSender(httpClient, NullLogger<HttpWebhookSender>.Instance);

        var payload = new WebhookDispatchPayload(
            Guid.NewGuid(),
            "Ops Board",
            "CardMoved",
            "Moved OPS-4 to Done",
            DateTimeOffset.UtcNow
        );

        var result = await sender.SendAsync(
            "https://discord.com/api/webhooks/123/abc",
            WebhookFormat.Discord,
            null,
            payload
        );

        Assert.IsTrue(result.Success);
        Assert.AreEqual(204, result.StatusCode);

        using var doc = JsonDocument.Parse(handler.LastBody);
        var content = doc.RootElement.GetProperty("content").GetString();
        Assert.IsNotNull(content);
        Assert.Contains("Ops Board", content);
        Assert.Contains("Moved OPS-4 to Done", content);
        Assert.AreEqual(1, doc.RootElement.GetProperty("embeds").GetArrayLength());
    }

    [TestMethod]
    public async Task SmtpEmailSender_WhenHostUnconfigured_CleanlyNoOps()
    {
        var sender = new SmtpEmailSender(
            Options.Create(new EmailOptions { Host = "" }),
            NullLogger<SmtpEmailSender>.Instance
        );

        Assert.IsFalse(sender.IsConfigured);
        var sent = await sender.SendAsync("user@example.com", "Digest", "<p>Hi</p>", "Hi");
        Assert.IsFalse(sent);
    }

    private sealed class CaptureHttpHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public string LastBody { get; private set; } = string.Empty;

        public Dictionary<string, string> LastHeaders { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            LastHeaders.Clear();
            foreach (var h in request.Headers)
            {
                LastHeaders[h.Key] = string.Join(",", h.Value);
            }

            LastBody = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode);
        }
    }
}
