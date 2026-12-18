using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class AutomationTemplatesNotificationsE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardTemplates_CreateFromBuiltInAndSaveCustomTemplate_Works()
    {
        await RegisterAndLoginAsync();

        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        var picker = Page.Locator("app-board-template-picker-dialog");
        await Expect(picker).ToBeVisibleAsync();

        await picker.GetByTestId("template-option-personal-sprint").ClickAsync();
        await picker.GetByTestId("template-board-title-input").FillAsync("My Weekly Sprint");
        await picker.GetByTestId("template-board-prefix-input").FillAsync("SPRNT");
        await picker.GetByTestId("create-from-template-submit").ClickAsync();

        await Expect(picker).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        await Expect(Page.Locator("h1")).ToContainTextAsync("My Weekly Sprint");
        await Expect(Page.GetByTestId("kanban-column")).ToHaveCountAsync(4);
        await Expect(Page.GetByTestId("kanban-column").Filter(new() { HasText = "This Week" }))
            .ToBeVisibleAsync();

        // Save board as custom template
        await Page.GetByTestId("board-more-menu-btn").ClickAsync();
        await Page.GetByTestId("save-board-template-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved \"My Weekly Sprint Template\"" })
            )
            .ToBeVisibleAsync();

        // Return to hub and confirm custom template is listed in picker
        await Page.Locator("a[routerLink='/boards']").First.ClickAsync();
        await Expect(Page.GetByTestId("hub-more-menu-btn")).ToBeVisibleAsync();
        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        await Expect(picker).ToBeVisibleAsync();
        await Expect(picker).ToContainTextAsync("My Weekly Sprint Template");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CardTemplates_CreateAndInstantiateWithTokensAndChecklist_Works()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Card Template Lab", "CTL");

        await Page.GetByTestId("board-automations-btn").ClickAsync();
        var autoDialog = Page.Locator("app-board-automation-dialog");
        await Expect(autoDialog).ToBeVisibleAsync();

        await autoDialog.GetByTestId("ct-name-input").FillAsync("Daily Standup");
        await autoDialog.GetByTestId("ct-title-pattern-input").FillAsync("Daily Check {{date}}");
        await autoDialog.GetByTestId("ct-checklist-title-input").FillAsync("Steps");
        await autoDialog.GetByTestId("ct-checklist-items-input").FillAsync("Build\nVerify");
        await autoDialog.GetByTestId("create-card-template-submit").ClickAsync();

        var templateRow = autoDialog
            .GetByTestId("card-template-row")
            .Filter(new() { HasText = "Daily Standup" });
        await Expect(templateRow).ToBeVisibleAsync();

        await templateRow.GetByTestId("instantiate-card-template-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Created CTL-" })
            )
            .ToBeVisibleAsync();

        await autoDialog.GetByTestId("close-automations-dialog").ClickAsync();
        await Expect(autoDialog).Not.ToBeVisibleAsync();

        var expectedDate = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        var spawnedCard = Page.GetByTestId("kanban-card")
            .Filter(new() { HasText = $"Daily Check {expectedDate}" });
        await Expect(spawnedCard).ToBeVisibleAsync();
        await Expect(spawnedCard).ToContainTextAsync("0/2");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task AutomationsAndRecurringRules_RunNowFiresCardCreatedAutomation_Works()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Auto Engine", "AENG");

        await Page.GetByTestId("board-automations-btn").ClickAsync();
        var autoDialog = Page.Locator("app-board-automation-dialog");
        await Expect(autoDialog).ToBeVisibleAsync();

        // Create CardCreated -> SetPriority(Urgent) automation rule
        await autoDialog.GetByRole(AriaRole.Tab, new() { Name = "Automation Rules" }).ClickAsync();
        await autoDialog.GetByTestId("auto-name-input").FillAsync("Auto Urgent");
        await autoDialog.GetByTestId("create-automation-rule-submit").ClickAsync();

        await Expect(
                autoDialog
                    .GetByTestId("automation-rule-row")
                    .Filter(new() { HasText = "Auto Urgent" })
            )
            .ToBeVisibleAsync();

        // Create Recurring Card Rule and click Run Now
        await autoDialog.GetByRole(AriaRole.Tab, new() { Name = "Recurring Cards" }).ClickAsync();
        await autoDialog.GetByTestId("rec-name-input").FillAsync("Ops Digest");
        await autoDialog.GetByTestId("rec-title-pattern-input").FillAsync("Ops Sync {{date}}");
        await autoDialog.GetByTestId("create-recurring-rule-submit").ClickAsync();

        var recRow = autoDialog
            .GetByTestId("recurring-rule-row")
            .Filter(new() { HasText = "Ops Digest" });
        await Expect(recRow).ToBeVisibleAsync();

        await recRow.GetByTestId("run-recurring-rule-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Spawned AENG-" })
            )
            .ToBeVisibleAsync();

        await autoDialog.GetByTestId("close-automations-dialog").ClickAsync();
        await Expect(autoDialog).Not.ToBeVisibleAsync();

        var spawnedCard = Page.GetByTestId("kanban-card").Filter(new() { HasText = "Ops Sync " });
        await Expect(spawnedCard).ToBeVisibleAsync();
        await Expect(spawnedCard.Locator(".priority-dot[title='Urgent']")).ToBeVisibleAsync();

        // Verify automation rule execution counter incremented
        await Page.GetByTestId("board-automations-btn").ClickAsync();
        await Expect(autoDialog).ToBeVisibleAsync();
        await autoDialog.GetByRole(AriaRole.Tab, new() { Name = "Automation Rules" }).ClickAsync();
        await Expect(
                autoDialog.GetByTestId("automation-rule-row").Filter(new() { HasText = "Ran 1x" })
            )
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task Notifications_MentionBellBadgeMarkAllReadPreferencesAndMobileLayout_Work()
    {
        await RegisterAndLoginAsync();

        var (_, bobPage) = await CreateIsolatedPageAsync("bob");
        var (bobUsername, _) = await RegisterInPageAsync(bobPage);

        await CreateBoardAsync("Notify Team", "NTFY");

        // Share board with Bob (triggers BoardShared notification for Bob)
        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();
        await shareDialog.GetByTestId("invite-identifier-input").FillAsync(bobUsername);
        await shareDialog.GetByTestId("invite-member-btn").ClickAsync();
        await Expect(
                shareDialog.GetByTestId("board-member-row").Filter(new() { HasText = bobUsername })
            )
            .ToBeVisibleAsync();
        await shareDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(shareDialog).Not.ToBeVisibleAsync();

        // Create card and @mention Bob in a comment
        var firstCol = Page.GetByTestId("kanban-column").First;
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Review Alert Card");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        var card = firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Review Alert Card" });
        await Expect(card).ToBeVisibleAsync();
        await card.Locator("a.card-title-link").ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("comment-input").FillAsync($"Hey @{bobUsername} please inspect!");
        await drawer.GetByTestId("post-comment-btn").ClickAsync();
        await Expect(drawer.Locator(".comment-card", new() { HasText = bobUsername }))
            .ToBeVisibleAsync();

        // Bob reloads to refresh unread count, sees badge, opens bell menu, marks all read
        await bobPage.ReloadAsync();
        var badge = bobPage.GetByTestId("notification-unread-badge");
        await Expect(badge).ToBeVisibleAsync();

        await bobPage.GetByTestId("notification-bell-btn").ClickAsync();
        var feedItem = bobPage
            .GetByTestId("notification-feed-item")
            .Filter(new() { HasText = "mentioned you" });
        await Expect(feedItem).ToBeVisibleAsync();

        await bobPage.GetByTestId("mark-all-read-btn").ClickAsync();
        await Expect(badge).ToHaveCountAsync(0);

        // Close menu and open Account Settings -> Notifications tab to save preferences
        await bobPage.Keyboard.PressAsync("Escape");
        await bobPage.Locator("button.user-profile-btn").ClickAsync();
        await bobPage.GetByTestId("notifications-menu-item").ClickAsync();

        var accountDialog = bobPage.Locator("app-account-settings-dialog");
        await Expect(accountDialog).ToBeVisibleAsync();
        var prefsPanel = accountDialog.GetByTestId("notification-preferences-panel");
        await Expect(prefsPanel).ToBeVisibleAsync();

        await prefsPanel.GetByTestId("pref-mention-toggle").ClickAsync();
        await prefsPanel.GetByTestId("save-notification-prefs-btn").ClickAsync();
        await Expect(
                bobPage
                    .Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Notification preferences saved." })
            )
            .ToBeVisibleAsync();

        await accountDialog.Locator("button[aria-label='Close account settings']").ClickAsync();
        await Expect(accountDialog).Not.ToBeVisibleAsync();

        // Verify 360px mobile viewport renders notification bell with zero horizontal overflow
        await bobPage.SetViewportSizeAsync(360, 740);
        await Expect(bobPage.GetByTestId("notification-bell-btn")).ToBeVisibleAsync();
        var overflow = await bobPage.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            overflow,
            $"Mobile shell overflowed at 360px width: {overflow}px."
        );
    }

    private async Task CreateBoardAsync(string title, string keyPrefix)
    {
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator("input[formcontrolname='title']").FillAsync(title);
        await dialog.Locator("input[formcontrolname='keyPrefix']").FillAsync(keyPrefix);
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
    }

    private async Task<(string Username, string Email)> RegisterInPageAsync(IPage targetPage)
    {
        var username = $"user_{Guid.NewGuid():N}"[..12];
        var email = $"user_{Guid.NewGuid():N}@example.com";

        await targetPage.GotoAsync($"{ServerUrl}/login");
        await targetPage.Locator(".mat-mdc-tab", new() { HasText = "Create Account" }).ClickAsync();

        var registerForm = targetPage.Locator("form[aria-label='Create account form']");
        await registerForm.Locator("input[formcontrolname='username']").FillAsync(username);
        await registerForm.Locator("input[formcontrolname='email']").FillAsync(email);
        await registerForm.Locator("input[formcontrolname='password']").FillAsync("AppSecret123!");
        await registerForm
            .Locator("input[formcontrolname='confirmPassword']")
            .FillAsync("AppSecret123!");
        await registerForm.Locator("button[type='submit']").ClickAsync();
        await Expect(targetPage)
            .ToHaveURLAsync(new Regex(".*/boards.*"), new() { Timeout = 15000 });

        return (username, email);
    }
}
