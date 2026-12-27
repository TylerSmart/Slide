using System.Globalization;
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
        await Expect(
                spawnedCard
                    .GetByTestId("card-priority-chip")
                    .Filter(new() { HasText = "keyboard_double_arrow_up" })
            )
            .ToBeVisibleAsync();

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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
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

        var dueSoonSwitch = prefsPanel.GetByTestId("pref-due-toggle").GetByRole(AriaRole.Switch);
        var overdueSwitch = prefsPanel
            .GetByTestId("pref-overdue-toggle")
            .GetByRole(AriaRole.Switch);
        await Expect(dueSoonSwitch).ToBeCheckedAsync();
        await Expect(overdueSwitch).ToBeCheckedAsync();

        await prefsPanel.GetByTestId("pref-mention-toggle").GetByRole(AriaRole.Switch).ClickAsync();
        await overdueSwitch.ClickAsync();
        await Expect(dueSoonSwitch).ToBeCheckedAsync();
        await Expect(overdueSwitch).Not.ToBeCheckedAsync();

        await prefsPanel.GetByTestId("save-notification-prefs-btn").ClickAsync();
        await Expect(
                bobPage
                    .Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Notification preferences saved." })
            )
            .ToBeVisibleAsync();

        await accountDialog.Locator("button[aria-label='Close account settings']").ClickAsync();
        await Expect(accountDialog).Not.ToBeVisibleAsync();

        // Reopen Account Settings -> Notifications and verify independent toggles persisted
        await bobPage.Locator("button.user-profile-btn").ClickAsync();
        await bobPage.GetByTestId("notifications-menu-item").ClickAsync();
        await Expect(accountDialog).ToBeVisibleAsync();
        await Expect(prefsPanel).ToBeVisibleAsync();
        await Expect(prefsPanel.GetByTestId("pref-due-toggle").GetByRole(AriaRole.Switch))
            .ToBeCheckedAsync();
        await Expect(prefsPanel.GetByTestId("pref-overdue-toggle").GetByRole(AriaRole.Switch))
            .Not.ToBeCheckedAsync();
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

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CardRecurrence_ImmediateToggleWorksForAfterCompletionAndFixedSchedule_WithDistinctDueDates()
    {
        await RegisterAndLoginAsync();

        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        var picker = Page.Locator("app-board-template-picker-dialog");
        await Expect(picker).ToBeVisibleAsync();
        await picker.GetByTestId("template-option-household-chores").ClickAsync();
        await picker.GetByTestId("template-board-title-input").FillAsync("Chore Timing Lab");
        await picker.GetByTestId("template-board-prefix-input").FillAsync("CHTM");
        await picker.GetByTestId("create-from-template-submit").ClickAsync();
        await Expect(picker).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        var todoCol = Page.GetByTestId("kanban-column").First;
        var doneCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Done" });
        var targetInitialDue = DateTime.Now.Date.AddDays(10);
        var formattedInputDue = targetInitialDue.ToString("M/d/yyyy");

        // Card A: Weekly on due date weekday, Fixed schedule, immediate ON, due today+10d -> next due today+17d
        await todoCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Fixed Schedule Chore");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync(formattedInputDue);
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Weekly on ") })
            .ClickAsync();

        // Confirm only 2 options in Requeue timing dropdown
        await createDialog.GetByTestId("create-card-recurrence-mode-select").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Option)).ToHaveCountAsync(2);
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("Fixed schedule") })
            .ClickAsync();

        var createImmediateSwitch = createDialog
            .GetByTestId("create-card-recurrence-immediate-toggle")
            .GetByRole(AriaRole.Switch);
        await Expect(createImmediateSwitch).ToBeCheckedAsync();

        await Expect(createDialog.GetByTestId("create-card-recurrence-preview"))
            .ToContainTextAsync("First occurrence");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Card B: Every 7 days (Custom), After completion, immediate ON, same due date today+10d -> next due today+7d
        await todoCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog
            .GetByTestId("create-card-title-input")
            .FillAsync("After Completion Chore");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync(formattedInputDue);
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Custom..." }).ClickAsync();
        await createDialog.GetByTestId("recurrence-interval-value-input").FillAsync("7");
        await createDialog.GetByTestId("recurrence-interval-unit-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^days?$") })
            .ClickAsync();
        await Expect(createDialog.GetByTestId("create-card-recurrence-preview"))
            .ToContainTextAsync("if completed today");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Move both cards to Done via status select inside drawer
        async Task MoveCardToDoneAsync(string title)
        {
            var card = todoCol.GetByTestId("kanban-card").Filter(new() { HasText = title });
            await Expect(card).ToBeVisibleAsync();
            await card.Locator("a.card-title-link").ClickAsync();
            var drawer = Page.GetByTestId("card-detail-drawer");
            await Expect(drawer).ToBeVisibleAsync();
            await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
            await drawer.GetByTestId("drawer-status-select").ClickAsync();
            await Page.GetByRole(AriaRole.Option, new() { Name = "Done" }).ClickAsync();
            await Expect(doneCol.GetByTestId("kanban-card").Filter(new() { HasText = title }))
                .ToBeVisibleAsync();
            await drawer.GetByTestId("close-drawer-btn").ClickAsync();
            await Expect(drawer).Not.ToBeVisibleAsync();
        }

        await MoveCardToDoneAsync("Fixed Schedule Chore");
        await MoveCardToDoneAsync("After Completion Chore");

        // Both spawned successor cards appear immediately in To Do with distinct due dates
        await Expect(todoCol.GetByTestId("kanban-card")).ToHaveCountAsync(2);
        var fixedDueLabel = targetInitialDue
            .AddDays(7)
            .ToString("MMM d", CultureInfo.InvariantCulture);
        var afterDueLabel = DateTime
            .Now.Date.AddDays(7)
            .ToString("MMM d", CultureInfo.InvariantCulture);
        await Expect(
                todoCol
                    .GetByTestId("kanban-card")
                    .Filter(new() { HasText = "Fixed Schedule Chore" })
                    .GetByTestId("card-due-date-chip")
            )
            .ToContainTextAsync(fixedDueLabel);
        await Expect(
                todoCol
                    .GetByTestId("kanban-card")
                    .Filter(new() { HasText = "After Completion Chore" })
                    .GetByTestId("card-due-date-chip")
            )
            .ToContainTextAsync(afterDueLabel);
        await Expect(doneCol.GetByTestId("kanban-card")).ToHaveCountAsync(2);

        // Open one spawned card, toggle immediate OFF, save, reopen, verify persisted + 360px layout
        await todoCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Fixed Schedule Chore" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var detailDrawer = Page.GetByTestId("card-detail-drawer");
        await Expect(detailDrawer).ToBeVisibleAsync();
        await detailDrawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        var drawerImmediateSwitch = detailDrawer
            .GetByTestId("drawer-recurrence-immediate-toggle")
            .GetByRole(AriaRole.Switch);
        await Expect(drawerImmediateSwitch).ToBeCheckedAsync();
        await drawerImmediateSwitch.ClickAsync();
        await Expect(drawerImmediateSwitch).Not.ToBeCheckedAsync();
        await detailDrawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved CHTM-" })
            )
            .ToBeVisibleAsync();
        await detailDrawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(detailDrawer).Not.ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(360, 740);
        await todoCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Fixed Schedule Chore" })
            .Locator("a.card-title-link")
            .ClickAsync();
        await Expect(detailDrawer).ToBeVisibleAsync();
        await Expect(detailDrawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
        var viewOverflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            viewOverflow,
            $"Recurrence drawer view mode overflowed at 360px width: {viewOverflow}px."
        );
        await detailDrawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await Expect(
            detailDrawer
                .GetByTestId("drawer-recurrence-immediate-toggle")
                .GetByRole(AriaRole.Switch)
        )
            .Not.ToBeCheckedAsync();
        var overflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            overflow,
            $"Recurrence drawer overflowed at 360px width: {overflow}px."
        );
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task Notifications_GroupedRapidMentionsRenderGroupPillAndFitMobile()
    {
        await RegisterAndLoginAsync();

        var (_, bobPage) = await CreateIsolatedPageAsync("bobgrp");
        var (bobUsername, _) = await RegisterInPageAsync(bobPage);

        await CreateBoardAsync("Chore Group", "CGRP");

        // Share board with Bob (1 BoardShared notification)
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

        // Create card and post 3 rapid comments mentioning Bob
        var firstCol = Page.GetByTestId("kanban-column").First;
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Grouped Chore Card");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        var card = firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Grouped Chore Card" });
        await Expect(card).ToBeVisibleAsync();
        await card.Locator("a.card-title-link").ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();

        for (var i = 1; i <= 3; i++)
        {
            await drawer.GetByTestId("comment-input").FillAsync($"Ping @{bobUsername} #{i}");
            await drawer.GetByTestId("post-comment-btn").ClickAsync();
            await Expect(
                    drawer.Locator(".comment-card", new() { HasText = $"Ping @{bobUsername} #{i}" })
                )
                .ToBeVisibleAsync();
        }

        // Bob reloads -> badge shows 2 (1 share + 1 grouped mention, not 4)
        await bobPage.ReloadAsync();
        var badge = bobPage.GetByTestId("notification-unread-badge");
        await Expect(badge).ToBeVisibleAsync();
        await Expect(badge).ToHaveTextAsync("2");

        await bobPage.GetByTestId("notification-bell-btn").ClickAsync();
        var mentionItem = bobPage
            .GetByTestId("notification-feed-item")
            .Filter(new() { HasText = "3 mentions" });
        await Expect(mentionItem).ToBeVisibleAsync();
        await Expect(mentionItem.GetByTestId("notification-group-count"))
            .ToHaveTextAsync("3 grouped");

        // Verify 360px mobile viewport fits bell menu without horizontal overflow
        await bobPage.SetViewportSizeAsync(360, 740);
        var overflow = await bobPage.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            overflow,
            $"Grouped notification menu overflowed at 360px width: {overflow}px."
        );

        // Clicking grouped mention navigates to the card and reduces badge to 1
        await mentionItem.ClickAsync();
        await Expect(bobPage).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+/cards/CGRP-\\d+"));
        await Expect(badge).ToHaveTextAsync("1");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ProjectSettings_TimeZoneSelector_PersistsAcrossReopenAndFitsMobile()
    {
        await RegisterAndLoginAsync();

        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator("input[formcontrolname='title']").FillAsync("Denver Household");
        await dialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("DENV");
        await dialog.GetByTestId("board-timezone-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "America/Denver" }).ClickAsync();
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        await Page.GetByTestId("board-settings-btn").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog.GetByTestId("board-timezone-select"))
            .ToContainTextAsync("America/Denver");
        await Page.SetViewportSizeAsync(360, 740);
        var overflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            overflow,
            $"Project settings dialog overflowed at 360px width: {overflow}px."
        );
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task MonthlyRecurrencePatterns_FirstSundayAndLastDay_WorkForCardsAndRecurringRules()
    {
        await RegisterAndLoginAsync();

        // Create Household Chores board (recurrence enabled)
        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        var picker = Page.Locator("app-board-template-picker-dialog");
        await Expect(picker).ToBeVisibleAsync();
        await picker.GetByTestId("template-option-household-chores").ClickAsync();
        await picker.GetByTestId("template-board-title-input").FillAsync("Monthly Cadence Lab");
        await picker.GetByTestId("template-board-prefix-input").FillAsync("MTC");
        await picker.GetByTestId("create-from-template-submit").ClickAsync();
        await Expect(picker).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        // 1. Create a card anchored to Tue Jan 12, 2027 repeating on the 1st Sunday of every month via Custom...
        var todoCol = Page.GetByTestId("kanban-column").First;
        await todoCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Swap HVAC Filter");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("1/12/2027");
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Custom..." }).ClickAsync();

        await createDialog.GetByTestId("recurrence-interval-unit-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^months?$") })
            .ClickAsync();

        await createDialog.GetByTestId("recurrence-monthly-pattern-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on another weekday..." })
            .ClickAsync();

        await createDialog.GetByTestId("recurrence-monthly-ordinal-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "First" }).ClickAsync();

        await createDialog.GetByTestId("recurrence-monthly-day-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Sunday" }).ClickAsync();

        await Expect(createDialog.GetByTestId("create-card-recurrence-preview"))
            .ToContainTextAsync("Monthly on the 1st Sunday");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        var createdCard = todoCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Swap HVAC Filter" });
        await Expect(createdCard).ToBeVisibleAsync();
        await Expect(createdCard).ToContainTextAsync("Monthly on the 1st Sunday");

        // Open card drawer -> verify view mode -> switch to Last day of month -> save -> verify 360px
        await createdCard.Locator("a.card-title-link").ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("view-meta-recurrence"))
            .ToContainTextAsync("Monthly on the 1st Sunday");

        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.GetByTestId("drawer-recurrence-monthly-pattern-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the last day" })
            .ClickAsync();
        await Expect(drawer.GetByTestId("drawer-recurrence-preview"))
            .ToContainTextAsync("Monthly on the last day");
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved MTC-" })
            )
            .ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(360, 740);
        var drawerOverflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            drawerOverflow,
            $"Monthly recurrence drawer overflowed at 360px width: {drawerOverflow}px."
        );
        await Page.SetViewportSizeAsync(1280, 720);
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // 2. Create a Board Recurring Card Rule with Monthly -> 1st Sunday and run it now
        await Page.GetByTestId("board-automations-btn").ClickAsync();
        var autoDialog = Page.Locator("app-board-automation-dialog");
        await Expect(autoDialog).ToBeVisibleAsync();
        await autoDialog.GetByRole(AriaRole.Tab, new() { Name = "Recurring Cards" }).ClickAsync();

        await autoDialog.GetByTestId("rec-name-input").FillAsync("First Sunday Smoke Test");
        await autoDialog.GetByTestId("rec-title-pattern-input").FillAsync("Smoke Check {{date}}");
        await autoDialog.GetByTestId("rec-frequency-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Custom..." }).ClickAsync();
        await autoDialog.GetByTestId("rec-interval-unit-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^months?$") })
            .ClickAsync();
        await autoDialog.GetByTestId("rec-monthly-pattern-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on another weekday..." })
            .ClickAsync();
        await autoDialog.GetByTestId("rec-monthly-ordinal-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "First" }).ClickAsync();
        await autoDialog.GetByTestId("rec-monthly-day-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Sunday" }).ClickAsync();

        await Expect(autoDialog.GetByTestId("rec-monthly-preview"))
            .ToContainTextAsync("Monthly on the 1st Sunday");
        await autoDialog.GetByTestId("create-recurring-rule-submit").ClickAsync();

        var ruleRow = autoDialog
            .GetByTestId("recurring-rule-row")
            .Filter(new() { HasText = "First Sunday Smoke Test" });
        await Expect(ruleRow).ToBeVisibleAsync();
        await Expect(ruleRow).ToContainTextAsync("Monthly on the 1st Sunday");

        await ruleRow.GetByTestId("run-recurring-rule-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Spawned MTC-" })
            )
            .ToBeVisibleAsync();

        await autoDialog.GetByTestId("close-automations-dialog").ClickAsync();
        await Expect(autoDialog).Not.ToBeVisibleAsync();
        await Expect(todoCol.GetByTestId("kanban-card").Filter(new() { HasText = "Smoke Check " }))
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task GoogleCalendarRecurrence_PresetsFourthAndLastWeekdaysAndCustom_WorkAcrossDesktopAndMobile()
    {
        await RegisterAndLoginAsync();

        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        var picker = Page.Locator("app-board-template-picker-dialog");
        await Expect(picker).ToBeVisibleAsync();
        await picker.GetByTestId("template-option-household-chores").ClickAsync();
        await picker.GetByTestId("template-board-title-input").FillAsync("GCal Cadence Lab");
        await picker.GetByTestId("template-board-prefix-input").FillAsync("GCAL");
        await picker.GetByTestId("create-from-template-submit").ClickAsync();
        await Expect(picker).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        var todoCol = Page.GetByTestId("kanban-column").First;
        await todoCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();

        // 1. Anchor 2/24/2026 (4th & last Tuesday of Feb 2026) -> BOTH fourth and last options appear
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("2/24/2026");
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Does not repeat" }))
            .ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Daily" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Weekly on Tuesday" }))
            .ToBeVisibleAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the fourth Tuesday" })
            )
            .ToBeVisibleAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the last Tuesday" })
            )
            .ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the 24th" }))
            .ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Every weekday (Mon - Fri)" }))
            .ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Custom..." }).ClickAsync();

        await createDialog.GetByTestId("recurrence-interval-unit-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^months?$") })
            .ClickAsync();
        await createDialog.GetByTestId("recurrence-monthly-pattern-select").ClickAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the fourth Tuesday" })
            )
            .ToBeVisibleAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the last Tuesday" })
            )
            .ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");

        // 2. Anchor 12/22/2026 (4th Tuesday, NOT last) -> only fourth appears
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("12/22/2026");
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the fourth Tuesday" })
            )
            .ToBeVisibleAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the last Tuesday" })
            )
            .ToHaveCountAsync(0);
        await Page.Keyboard.PressAsync("Escape");

        // 3. Anchor 12/29/2026 (5th/last Tuesday) -> only last appears, never fourth/fifth
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("12/29/2026");
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { Name = "Monthly on the last Tuesday" })
            )
            .ToBeVisibleAsync();
        await Expect(
                Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("fourth|fifth") })
            )
            .ToHaveCountAsync(0);

        // Select Every weekday (Mon - Fri) and submit
        await Page.GetByRole(AriaRole.Option, new() { Name = "Every weekday (Mon - Fri)" })
            .ClickAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Weekday Standup");
        await Expect(createDialog.GetByTestId("create-card-recurrence-preview"))
            .ToContainTextAsync("Every weekday (Mon - Fri)");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();
        await Expect(
                todoCol.GetByTestId("kanban-card").Filter(new() { HasText = "Weekday Standup" })
            )
            .ToContainTextAsync("Every weekday (Mon - Fri)");

        // 4. Create card with Custom every 2 weeks + Sun & Thu pills and verify 360px mobile layout
        await todoCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Biweekly Trash");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("12/27/2026"); // Sunday
        await createDialog.GetByTestId("create-card-due-date-input").BlurAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Custom..." }).ClickAsync();
        await createDialog.GetByTestId("recurrence-interval-value-input").FillAsync("2");
        await createDialog.GetByTestId("recurrence-weekday-4").ClickAsync(); // Thursday
        await Expect(createDialog.GetByTestId("create-card-recurrence-preview"))
            .ToContainTextAsync("Every 2 weeks on Sun, Thu");

        await Page.SetViewportSizeAsync(360, 740);
        var dialogOverflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            dialogOverflow,
            $"Create card Custom recurrence overflowed at 360px width: {dialogOverflow}px."
        );
        await Page.SetViewportSizeAsync(1280, 720);

        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();
        var biweeklyCard = todoCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Biweekly Trash" });
        await Expect(biweeklyCard).ToContainTextAsync("Every 2 weeks on Sun, Thu");

        await biweeklyCard.Locator("a.card-title-link").ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await Expect(drawer.GetByTestId("drawer-recurrence-custom-panel")).ToBeVisibleAsync();
        await Page.SetViewportSizeAsync(360, 740);
        var drawerOverflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            drawerOverflow,
            $"Drawer Custom recurrence overflowed at 360px width: {drawerOverflow}px."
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
