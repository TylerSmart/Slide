using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class NavigationAndThemeE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ThemeAndAccountSettings_PersistAndLogOutCleanly()
    {
        var (username, _) = await RegisterAndLoginAsync();

        // 1. Open Theme Customizer Dialog and change mode to dark
        await Page.Locator("button[aria-label*='Theme:']").First.ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Customize Theme" })
            .ClickAsync();

        var themeDialog = Page.Locator("app-theme-customizer-dialog");
        await Expect(themeDialog).ToBeVisibleAsync();
        await themeDialog.Locator("h2").WaitForAsync();
        await themeDialog.Locator("button", new() { HasText = "Dark" }).ClickAsync();
        await themeDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(themeDialog).Not.ToBeVisibleAsync();

        // Reload and verify dark theme persisted
        await Page.ReloadAsync();
        var themeAttr = await Page.Locator("html").GetAttributeAsync("data-theme");
        Assert.AreEqual("dark", themeAttr);

        // 2. Open Account Settings and update username
        await Page.Locator("button.user-profile-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Account Settings" })
            .ClickAsync();

        var accountDialog = Page.Locator("app-account-settings-dialog");
        await Expect(accountDialog).ToBeVisibleAsync();
        var updatedUsername = $"{username}_v2";
        await accountDialog.Locator("input[formcontrolname='username']").FillAsync(updatedUsername);
        await accountDialog.Locator("button", new() { HasText = "Save Profile" }).ClickAsync();
        await Expect(Page.Locator(".user-name")).ToContainTextAsync(updatedUsername);
        await accountDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(accountDialog).Not.ToBeVisibleAsync();

        // 3. Check 360px mobile layout has no horizontal overflow
        await Page.SetViewportSizeAsync(360, 640);
        await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");
        var hasOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hasOverflow, "Boards hub overflowed horizontally at 360px width.");
        await Page.SetViewportSizeAsync(1280, 720);

        // 4. Logout
        await Page.Locator("button.user-profile-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Log Out" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/login.*"));
        await Expect(Page.Locator("h1")).ToContainTextAsync("Welcome to Slide");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ResponsiveLayoutAndCircularButtons_MobileTabletDesktop_StayInBoundsAndAligned()
    {
        await Page.SetViewportSizeAsync(360, 800);
        await Page.GotoAsync($"{ServerUrl}/login");
        await Expect(Page.Locator(".auth-card")).ToBeVisibleAsync();

        await AssertNoHorizontalOverflowAsync("login sign-in at 360px");
        await AssertButtonCircularAndCenteredAsync(
            Page.Locator("button.theme-toggle-btn"),
            360,
            "login theme toggle"
        );

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Create Account" }).ClickAsync();
        await Expect(Page.Locator("form[aria-label='Create account form']")).ToBeVisibleAsync();
        await AssertNoHorizontalOverflowAsync("login create-account at 360px");

        await Page.SetViewportSizeAsync(1280, 800);
        await RegisterAndLoginAsync();

        foreach (var (width, height) in new[] { (360, 800), (768, 1024), (1280, 800) })
        {
            await Page.SetViewportSizeAsync(width, height);
            await Page.WaitForTimeoutAsync(150);
            await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");
            await AssertNoHorizontalOverflowAsync($"boards at {width}x{height}");
            await AssertVisibleIconButtonsCircularAsync(
                Page.Locator(".top-actions button[mat-icon-button]"),
                width,
                $"navbar at {width}x{height}"
            );

            if (width <= 768)
            {
                await Expect(Page.GetByTestId("mobile-bottom-nav")).ToBeVisibleAsync();
                await Expect(Page.Locator(".desktop-nav")).Not.ToBeVisibleAsync();
            }
            else
            {
                await Expect(Page.GetByTestId("mobile-bottom-nav")).Not.ToBeVisibleAsync();
                await Expect(Page.Locator(".desktop-nav")).ToBeVisibleAsync();
            }
        }

        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(150);

        await Page.GetByTestId("mobile-nav-focus-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/focus"));
        await AssertNoHorizontalOverflowAsync("focus at 360x800");

        await Page.GetByTestId("mobile-nav-projects-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/projects"));
        await AssertNoHorizontalOverflowAsync("projects at 360x800");

        await Page.GetByTestId("mobile-nav-your-work-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards"));
        await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");

        await Page.GetByTestId("new-board-btn").ClickAsync();
        var boardDialog = Page.Locator("app-board-dialog");
        await Expect(boardDialog).ToBeVisibleAsync();
        await AssertDialogMobileHeaderAndBoundsAsync(boardDialog, 360, "board dialog");
        await boardDialog.Locator("button.close-btn").ClickAsync();
        await Expect(boardDialog).Not.ToBeVisibleAsync();

        await Page.Locator("button.user-profile-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Account Settings" })
            .ClickAsync();
        var accountDialog = Page.Locator("app-account-settings-dialog");
        await Expect(accountDialog).ToBeVisibleAsync();
        await AssertDialogMobileHeaderAndBoundsAsync(accountDialog, 360, "account dialog");
        await accountDialog.Locator("button.close-btn").ClickAsync();
        await Expect(accountDialog).Not.ToBeVisibleAsync();

        await Page.Locator("button[aria-label*='Theme:']").First.ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Customize Theme" })
            .ClickAsync();
        var themeDialog = Page.Locator("app-theme-customizer-dialog");
        await Expect(themeDialog).ToBeVisibleAsync();
        await AssertDialogMobileHeaderAndBoundsAsync(themeDialog, 360, "theme dialog");
        await themeDialog.Locator("button.close-btn").ClickAsync();
        await Expect(themeDialog).Not.ToBeVisibleAsync();
    }

    private async Task AssertNoHorizontalOverflowAsync(string context)
    {
        var hasOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hasOverflow, $"Horizontal overflow detected on {context}.");
    }

    private async Task AssertVisibleIconButtonsCircularAsync(
        ILocator buttons,
        int viewportWidth,
        string context
    )
    {
        var count = await buttons.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var btn = buttons.Nth(i);
            if (await btn.IsVisibleAsync())
            {
                await AssertButtonCircularAndCenteredAsync(btn, viewportWidth, $"{context} #{i}");
            }
        }
    }

    private async Task AssertButtonCircularAndCenteredAsync(
        ILocator button,
        int viewportWidth,
        string label
    )
    {
        await Expect(button).ToBeVisibleAsync();
        var box = await button.BoundingBoxAsync();
        Assert.IsNotNull(box, $"Missing bounding box for {label}.");
        Assert.IsTrue(
            box.X >= -0.5f && box.X + box.Width <= viewportWidth + 0.5f,
            $"{label} clipped horizontally ({box.X}..{box.X + box.Width}) for viewport {viewportWidth}."
        );
        Assert.IsLessThanOrEqualTo(
            1.5f,
            Math.Abs(box.Width - box.Height),
            $"{label} must be circular (got {box.Width}x{box.Height})."
        );

        var iconOffset = await button.EvaluateAsync<double[]?>(
            @"btn => {
                const icon = btn.querySelector('mat-icon');
                if (!icon) return null;
                const b = btn.getBoundingClientRect();
                const i = icon.getBoundingClientRect();
                if (i.width <= 0 || i.height <= 0) return null;
                return [
                    Math.abs((i.left + i.width / 2) - (b.left + b.width / 2)),
                    Math.abs((i.top + i.height / 2) - (b.top + b.height / 2))
                ];
            }"
        );
        if (iconOffset is not null)
        {
            Assert.IsTrue(
                iconOffset[0] <= 2.5 && iconOffset[1] <= 2.5,
                $"{label} icon should be centered (dx={iconOffset[0]:F2}, dy={iconOffset[1]:F2})."
            );
        }
    }

    private async Task AssertDialogMobileHeaderAndBoundsAsync(
        ILocator dialogRoot,
        int viewportWidth,
        string label
    )
    {
        await Page.WaitForTimeoutAsync(200);
        var box = await dialogRoot.BoundingBoxAsync();
        Assert.IsNotNull(box, $"Missing dialog box for {label}.");
        Assert.IsTrue(
            box.X >= -0.5f && box.X + box.Width <= viewportWidth + 0.5f,
            $"{label} overflows mobile viewport ({box.X}..{box.X + box.Width})."
        );

        var badge = dialogRoot.Locator(".header-icon-badge, .dialog-icon-badge").First;
        var title = dialogRoot.Locator("h2").First;
        var badgeBox = await badge.BoundingBoxAsync();
        var titleBox = await title.BoundingBoxAsync();
        Assert.IsNotNull(badgeBox, $"Missing badge box for {label}.");
        Assert.IsNotNull(titleBox, $"Missing title box for {label}.");
        Assert.IsLessThanOrEqualTo(
            titleBox.X + 4,
            badgeBox.X + badgeBox.Width,
            $"{label} badge and title must sit side by side cleanly (badge right={badgeBox.X + badgeBox.Width}, title left={titleBox.X})."
        );

        var closeBtn = dialogRoot.Locator("button.close-btn").First;
        await AssertButtonCircularAndCenteredAsync(
            closeBtn,
            viewportWidth,
            $"{label} close button"
        );
    }
}
