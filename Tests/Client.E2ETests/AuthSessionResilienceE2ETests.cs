using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class AuthSessionResilienceE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task PersistentSession_HasNoExpClaim_AndSurvivesApiOutageAcrossReloadAndRecovery()
    {
        var (username, _) = await RegisterAndLoginAsync();
        await Expect(Page.Locator(".user-name")).ToContainTextAsync(username);

        var storageSnapshot = await Page.EvaluateAsync<string>(
            """
            () => {
                const token = localStorage.getItem('slide-token');
                const userRaw = localStorage.getItem('slide-user');
                let hasExp = null;
                if (token && token.split('.').length === 3) {
                    const b64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
                    const payload = JSON.parse(atob(b64.padEnd(b64.length + ((4 - (b64.length % 4)) % 4), '=')));
                    hasExp = Object.prototype.hasOwnProperty.call(payload, 'exp');
                }
                return JSON.stringify({
                    hasToken: Boolean(token),
                    hasExp,
                    user: userRaw ? JSON.parse(userRaw) : null,
                });
            }
            """
        );
        using (var doc = JsonDocument.Parse(storageSnapshot))
        {
            Assert.IsTrue(doc.RootElement.GetProperty("hasToken").GetBoolean());
            Assert.IsFalse(
                doc.RootElement.GetProperty("hasExp").GetBoolean(),
                "Default session JWT should omit the exp claim so logins remain persistent."
            );
            Assert.AreEqual(
                username,
                doc.RootElement.GetProperty("user").GetProperty("username").GetString()
            );
        }

        // Create a board and return to Boards Hub to verify data reloads once API recovers
        var boardTitle = $"Resilient Board {Guid.NewGuid():N}"[..22];
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator("input[formcontrolname='title']").FillAsync(boardTitle);
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        await Expect(Page.Locator("h1")).ToContainTextAsync(boardTitle);

        await Page.Locator("a[aria-label='Back to boards']").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards$"));
        await Expect(Page.GetByTestId("board-card").Filter(new() { HasText = boardTitle }).First)
            .ToBeVisibleAsync();

        var apiOffline = true;
        await Context.RouteAsync(
            "**/api/**",
            async route =>
            {
                if (apiOffline)
                {
                    await route.FulfillAsync(
                        new RouteFulfillOptions
                        {
                            Status = 502,
                            ContentType = "text/plain",
                            Body = "Bad Gateway",
                        }
                    );
                    return;
                }

                await route.ContinueAsync();
            }
        );

        await Page.ReloadAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards.*"));
        await Expect(Page.Locator(".user-name")).ToContainTextAsync(username);

        var banner = Page.GetByTestId("connection-banner");
        await Expect(banner).ToBeVisibleAsync();
        await Expect(banner).ToContainTextAsync("still signed in");

        await Page.SetViewportSizeAsync(360, 640);
        await Expect(banner).ToBeVisibleAsync();
        var hasHorizontalOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(
            hasHorizontalOverflow,
            "Connection banner should not cause horizontal overflow at 360px mobile width."
        );
        await Page.SetViewportSizeAsync(1280, 720);

        var tokenDuringOutage = await Page.EvaluateAsync<string?>(
            "() => localStorage.getItem('slide-token')"
        );
        Assert.IsFalse(string.IsNullOrWhiteSpace(tokenDuringOutage));

        apiOffline = false;
        await Expect(banner).Not.ToBeVisibleAsync(new() { Timeout = 10000 });
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards.*"));
        await Expect(Page.Locator("body"))
            .ToContainTextAsync(boardTitle, new() { Timeout = 10000 });
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task InvalidSession_Receiving401OnStartup_ClearsStorageAndRedirectsToLogin()
    {
        await RegisterAndLoginAsync();

        await Page.EvaluateAsync("() => localStorage.setItem('slide-token', 'tampered.jwt.token')");
        await Page.ReloadAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/login.*"), new() { Timeout = 10000 });

        var remainingToken = await Page.EvaluateAsync<string?>(
            "() => localStorage.getItem('slide-token')"
        );
        var remainingUser = await Page.EvaluateAsync<string?>(
            "() => localStorage.getItem('slide-user')"
        );
        Assert.IsNull(remainingToken);
        Assert.IsNull(remainingUser);
    }
}
