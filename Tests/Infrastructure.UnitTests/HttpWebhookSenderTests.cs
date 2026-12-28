using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Email;
using App.Infrastructure.Email;
using App.Infrastructure.Webhooks;
using Microsoft.Extensions.Configuration;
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

    [TestMethod]
    public async Task SendAsync_SlackMattermostNtfyGotify_FormatsPayloadsAndHeadersCorrectly()
    {
        var handler = new CaptureHttpHandler(HttpStatusCode.OK);
        using var httpClient = new HttpClient(handler);
        var sender = new HttpWebhookSender(httpClient, NullLogger<HttpWebhookSender>.Instance);
        var payload = new WebhookDispatchPayload(
            Guid.NewGuid(),
            "Core Board",
            "CardFlagged",
            "Flagged SLD-9",
            DateTimeOffset.UtcNow
        );

        var slackResult = await sender.SendAsync(
            "https://hooks.slack.com/services/T/B/X",
            WebhookFormat.Slack,
            null,
            payload
        );
        Assert.IsTrue(slackResult.Success);
        using (var doc = JsonDocument.Parse(handler.LastBody))
        {
            Assert.Contains("Core Board", doc.RootElement.GetProperty("text").GetString()!);
            Assert.AreEqual(1, doc.RootElement.GetProperty("blocks").GetArrayLength());
        }

        var mmResult = await sender.SendAsync(
            "https://mattermost.example.com/hooks/abc",
            WebhookFormat.Mattermost,
            null,
            payload
        );
        Assert.IsTrue(mmResult.Success);
        using (var doc = JsonDocument.Parse(handler.LastBody))
        {
            Assert.AreEqual("Slide", doc.RootElement.GetProperty("username").GetString());
            Assert.Contains("Flagged SLD-9", doc.RootElement.GetProperty("text").GetString()!);
        }

        var ntfyResult = await sender.SendAsync(
            "https://ntfy.example.com/slide",
            WebhookFormat.Ntfy,
            "tk_ntfy_123",
            payload
        );
        Assert.IsTrue(ntfyResult.Success);
        Assert.AreEqual("Flagged SLD-9", handler.LastBody);
        Assert.AreEqual("[Core Board] CardFlagged", handler.LastHeaders["Title"]);
        Assert.AreEqual("Bearer tk_ntfy_123", handler.LastHeaders["Authorization"]);

        var gotifyResult = await sender.SendAsync(
            "https://gotify.example.com/message",
            WebhookFormat.Gotify,
            "app_gotify_tok",
            payload
        );
        Assert.IsTrue(gotifyResult.Success);
        Assert.AreEqual("app_gotify_tok", handler.LastHeaders["X-Gotify-Key"]);
        using (var doc = JsonDocument.Parse(handler.LastBody))
        {
            Assert.AreEqual(
                "[Core Board] CardFlagged",
                doc.RootElement.GetProperty("title").GetString()
            );
            Assert.AreEqual("Flagged SLD-9", doc.RootElement.GetProperty("message").GetString());
        }
    }

    [TestMethod]
    public async Task SendAsync_SsrfGuard_BlocksPrivateLoopbackAndMetadataUrlsUnlessAllowed()
    {
        var handler = new CaptureHttpHandler(HttpStatusCode.OK);
        using var httpClient = new HttpClient(handler);
        var sender = new HttpWebhookSender(httpClient, NullLogger<HttpWebhookSender>.Instance);
        var payload = new WebhookDispatchPayload(
            Guid.NewGuid(),
            "Security Board",
            "CardCreated",
            "Created SEC-1",
            DateTimeOffset.UtcNow
        );

        foreach (
            var blockedUrl in new[]
            {
                "http://localhost:8080/hook",
                "http://127.0.0.1/hook",
                "http://169.254.169.254/latest/meta-data",
                "http://10.0.0.1/internal",
            }
        )
        {
            var res = await sender.SendAsync(blockedUrl, WebhookFormat.GenericJson, null, payload);
            Assert.IsFalse(res.Success, $"Expected SSRF block for {blockedUrl}");
            Assert.AreEqual(0, res.StatusCode);
            Assert.IsNotNull(res.Error);
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Webhooks:AllowPrivateUrls"] = "true" }
            )
            .Build();
        var permissiveSender = new HttpWebhookSender(
            httpClient,
            NullLogger<HttpWebhookSender>.Instance,
            config
        );
        var ok = await permissiveSender.SendAsync(
            "http://127.0.0.1/hook",
            WebhookFormat.GenericJson,
            null,
            payload
        );
        Assert.IsTrue(ok.Success);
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
