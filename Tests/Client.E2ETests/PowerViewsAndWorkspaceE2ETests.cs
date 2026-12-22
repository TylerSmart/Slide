using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class PowerViewsAndWorkspaceE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CustomFields_CreateEditValues_AndInlineListEditing_Works()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Custom Fields UX", "CFX");

        // Owner creates Text (on card face) and Dropdown custom fields
        await Page.GetByTestId("manage-custom-fields-btn").ClickAsync();
        var cfDialog = Page.Locator("app-custom-field-manager-dialog");
        await Expect(cfDialog).ToBeVisibleAsync();

        await cfDialog.GetByTestId("cf-name-input").FillAsync("Customer");
        await cfDialog.GetByTestId("cf-show-face-checkbox").Locator("input").CheckAsync();
        await cfDialog.GetByTestId("cf-submit-btn").ClickAsync();
        await Expect(cfDialog.GetByTestId("cf-field-row").Filter(new() { HasText = "Customer" }))
            .ToBeVisibleAsync();

        await cfDialog.GetByTestId("cf-name-input").FillAsync("Environment");
        await cfDialog.GetByTestId("cf-type-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Dropdown" })
            .ClickAsync();
        await cfDialog.GetByTestId("cf-options-input").FillAsync("Prod, Staging, Dev");
        await cfDialog.GetByTestId("cf-submit-btn").ClickAsync();
        await Expect(cfDialog.GetByTestId("cf-field-row").Filter(new() { HasText = "Environment" }))
            .ToBeVisibleAsync();

        await cfDialog.GetByTestId("cf-close-btn").ClickAsync();
        await Expect(cfDialog).Not.ToBeVisibleAsync();

        // Create card and set custom field values in Card Detail Drawer
        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Configure SSO");

        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Configure SSO" })
            .Locator("a.card-title-link")
            .ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();

        await drawer.GetByTestId("cf-input-Customer").FillAsync("Northwind");
        await drawer.GetByTestId("cf-select-Environment").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Prod" }).ClickAsync();
        await drawer.GetByTestId("save-custom-fields-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved custom fields" })
            )
            .ToBeVisibleAsync();

        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Switch Density to Detailed -> card face shows Customer: Northwind
        await Page.GetByTestId("board-more-menu-btn").ClickAsync();
        await Page.GetByTestId("density-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Detailed" }).ClickAsync();
        await Expect(
                firstCol
                    .GetByTestId("card-face-custom-field")
                    .Filter(new() { HasText = "Northwind" })
            )
            .ToBeVisibleAsync();

        // Switch to List View, verify values & perform inline priority + column edits
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();

        var row = listView.GetByTestId("list-view-row").Filter(new() { HasText = "Configure SSO" });
        await Expect(row).ToContainTextAsync("Northwind");
        await Expect(row).ToContainTextAsync("Prod");

        await row.GetByTestId("list-priority-select").ClickAsync();
        var urgentOption = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Urgent" }
        ).First;
        await Expect(urgentOption).ToBeVisibleAsync();
        await urgentOption.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        await Expect(row.GetByTestId("list-priority-select")).ToContainTextAsync("Urgent");

        await row.GetByTestId("list-col-select").ClickAsync();
        var doneOption = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Done" }
        ).First;
        await Expect(doneOption).ToBeVisibleAsync();
        await doneOption.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        await Expect(row.GetByTestId("list-col-select")).ToContainTextAsync("Done");

        // Reload page and confirm view mode + inline list edits persisted without switching back to Kanban
        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("board-list-view")).ToBeVisibleAsync();
        var reloadedRow = Page.GetByTestId("board-list-view")
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Configure SSO" });
        await Expect(reloadedRow.GetByTestId("list-priority-select")).ToContainTextAsync("Urgent");
        await Expect(reloadedRow.GetByTestId("list-col-select")).ToContainTextAsync("Done");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task TimeTracking_LiveTimerCrossCardSwitch_AndManualEntry_Works()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Time Tracker Board", "TIME");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Backend Engine");
        await QuickAddCardAsync(firstCol, "Frontend Polish");

        // Start timer on Card 1
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Backend Engine" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();

        await drawer.GetByTestId("card-timer-toggle-btn").ClickAsync();
        await Expect(drawer.GetByTestId("card-timer-toggle-btn")).ToContainTextAsync("Stop");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();

        // Start timer on Card 2 -> single active timer invariant auto-stops Card 1
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Frontend Polish" })
            .Locator("a.card-title-link")
            .ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("card-timer-toggle-btn").ClickAsync();
        await Expect(drawer.GetByTestId("card-timer-toggle-btn")).ToContainTextAsync("Stop");

        // Stop Card 2 timer explicitly
        await drawer.GetByTestId("card-timer-toggle-btn").ClickAsync();
        await Expect(drawer.GetByTestId("card-timer-toggle-btn")).ToContainTextAsync("Start Timer");

        // Log manual time entry
        await drawer.GetByTestId("manual-time-minutes-input").FillAsync("30");
        await drawer.GetByTestId("manual-time-note-input").FillAsync("UI polish pass");
        await drawer.GetByTestId("manual-time-submit-btn").ClickAsync();

        await Expect(
                drawer.GetByTestId("time-entry-row").Filter(new() { HasText = "UI polish pass" })
            )
            .ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("card-total-tracked")).ToContainTextAsync("30m");

        // Verify Card 1 timer was stopped automatically (Start Timer shown, completed entry present)
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Backend Engine" })
            .Locator("a.card-title-link")
            .ClickAsync();
        await Expect(drawer.GetByTestId("card-timer-toggle-btn")).ToContainTextAsync("Start Timer");
        await Expect(drawer.GetByTestId("time-entry-row")).ToHaveCountAsync(1);
        await Expect(drawer.GetByTestId("time-entry-row").First).Not.ToContainTextAsync("Running");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CalendarView_SavedViews_AndBulkActions_Work()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Release Calendar", "REL");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Cut Release Branch");
        await QuickAddCardAsync(firstCol, "Update Release Notes");

        // Schedule Card 1 for today
        var today = DateTime.Now.Date;
        var todayIso = today.ToString("yyyy-MM-dd");
        var targetDate =
            today.DayOfWeek == DayOfWeek.Saturday ? today.AddDays(-1) : today.AddDays(1);
        var targetIso = targetDate.ToString("yyyy-MM-dd");

        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Cut Release Branch" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.Locator("input[formcontrolname='dueDate']").FillAsync(todayIso);
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved REL-1" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();

        // Calendar View: verify card plotted today, switch Month <-> Week, drag to adjacent day
        await Page.GetByTestId("view-mode-calendar").ClickAsync();
        var calendarView = Page.GetByTestId("board-calendar-view");
        await Expect(calendarView).ToBeVisibleAsync();

        var todayCell = calendarView.GetByTestId($"calendar-day-{todayIso}");
        var chip = todayCell.GetByTestId("calendar-card-REL-1");
        await Expect(chip).ToBeVisibleAsync();

        await calendarView.GetByTestId("calendar-mode-week").ClickAsync();
        await Expect(calendarView.GetByTestId($"calendar-day-{todayIso}")).ToBeVisibleAsync();

        var targetCell = calendarView.GetByTestId($"calendar-day-{targetIso}");
        await DragWithStepsAsync(chip, targetCell);
        await Expect(targetCell.GetByTestId("calendar-card-REL-1")).ToBeVisibleAsync();

        await calendarView.GetByTestId("calendar-mode-month").ClickAsync();
        await Expect(targetCell.GetByTestId("calendar-card-REL-1")).ToBeVisibleAsync();

        // Save current view -> switch back to Board -> apply Saved View -> returns to Calendar
        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        await Page.GetByTestId("open-save-view-btn").ClickAsync();
        await Page.GetByTestId("save-view-name-input").FillAsync("Release Cal View");
        await Page.GetByTestId("save-view-submit-btn").ClickAsync();
        await Expect(Page.GetByTestId("save-view-composer")).Not.ToBeVisibleAsync();

        await Page.GetByTestId("view-mode-board").ClickAsync();
        await Expect(Page.GetByTestId("kanban-column").First).ToBeVisibleAsync();

        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        await Page.GetByTestId("apply-saved-view-Release Cal View").ClickAsync();
        await Expect(calendarView).ToBeVisibleAsync();

        // Switch back to Board and test Multi-Select & Bulk Action Bar
        await Page.GetByTestId("view-mode-board").ClickAsync();
        await Page.GetByTestId("toggle-select-mode-btn").ClickAsync();
        await Page.GetByTestId("card-select-REL-1").Locator("input").CheckAsync();
        await Page.GetByTestId("card-select-REL-2").Locator("input").CheckAsync();

        var bulkBar = Page.GetByTestId("bulk-action-bar");
        await Expect(bulkBar).ToBeVisibleAsync();
        await Expect(bulkBar.GetByTestId("bulk-selected-count")).ToContainTextAsync("2 selected");

        await bulkBar.GetByTestId("bulk-move-menu-btn").ClickAsync();
        await Page.GetByTestId("bulk-move-col-Done").ClickAsync();

        var doneCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Done" });
        await Expect(doneCol.GetByTestId("kanban-card")).ToHaveCountAsync(2);
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CommandPalette_AndMyFocus_WorkAcrossBoards_AndMobile360HasNoOverflow()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Alpha Ops", "ALP");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Overdue Billing Fix");

        // Set overdue due date & add distinctive comment keyword for Ctrl+K deep search
        var overdueIso = DateTime.UtcNow.AddDays(-2).ToString("yyyy-MM-dd");
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Overdue Billing Fix" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.Locator("input[formcontrolname='dueDate']").FillAsync(overdueIso);
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved ALP-1" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("comment-input").FillAsync("Searchable ZebraTelemetryToken");
        await drawer.GetByTestId("post-comment-btn").ClickAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();

        // Navigate away to Boards Hub, wait for shell mount, focus document & press Ctrl+K
        await Page.GotoAsync($"{ServerUrl}/boards");
        await Expect(Page.GetByTestId("command-palette-trigger")).ToBeVisibleAsync();
        await Page.Locator("main h1").First.ClickAsync();
        await Page.Keyboard.PressAsync("Control+k");

        var palette = Page.GetByTestId("command-palette-dialog");
        await Expect(palette).ToBeVisibleAsync();

        // Ctrl+K again toggles the palette closed; press once more to reopen
        await Page.Keyboard.PressAsync("Control+k");
        await Expect(palette).Not.ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Control+k");
        await Expect(palette).ToBeVisibleAsync();

        // Verify unmatched query empty state + clear button recovery
        await palette.GetByTestId("command-palette-input").FillAsync("xyznomatchquery");
        await Expect(palette.Locator(".empty-state"))
            .ToContainTextAsync("No matches for \"xyznomatchquery\"");
        await palette.GetByTestId("command-palette-clear-btn").ClickAsync();
        await Expect(palette).ToContainTextAsync("Quick Actions");

        await palette.GetByTestId("command-palette-input").FillAsync("ZebraTelemetryToken");

        var cardResult = palette
            .GetByTestId("command-palette-item")
            .Filter(new() { HasText = "Overdue Billing Fix" });
        await Expect(cardResult).ToBeVisibleAsync();
        await cardResult.ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+/cards/ALP-1"));
        await Expect(Page.GetByTestId("card-detail-drawer")).ToBeVisibleAsync();
        await Page.GetByTestId("close-drawer-btn").ClickAsync();

        // Verify Mobile 360px horizontal overflow is zero on List View
        await Page.GetByTestId("view-mode-list").ClickAsync();
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();

        // Navigate to My Focus (/focus) and verify 360px fits without horizontal overflow
        await Page.SetViewportSizeAsync(1280, 720);
        await Page.GetByTestId("nav-focus-link").ClickAsync();
        var focusPage = Page.GetByTestId("my-focus-page");
        await Expect(focusPage).ToBeVisibleAsync();

        var overdueBucket = focusPage.GetByTestId("focus-bucket-overdue");
        await Expect(overdueBucket).ToBeVisibleAsync();
        await Expect(overdueBucket).ToContainTextAsync("Overdue Billing Fix");

        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();

        // Mark Done from My Focus removes card from active focus buckets
        await overdueBucket.GetByTestId("focus-mark-done-btn").First.ClickAsync();
        await Expect(focusPage.GetByTestId("focus-bucket-overdue")).ToHaveCountAsync(0);
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task UrlStatePersistence_AcrossRefreshAndCardDrawer_PreservesViewsFiltersAndHub()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("URL State Lab", "URL");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Alpha Spec");
        await QuickAddCardAsync(firstCol, "Beta Bug");

        // Switch to List View, sort by Priority, and filter by search query
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=list"));

        await listView.Locator("button.sort-btn", new() { HasText = "Priority" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]sort=priority"));

        await Page.GetByTestId("card-filter-input").FillAsync("Alpha");
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]q=Alpha"));
        await Expect(listView.GetByTestId("list-view-row")).ToHaveCountAsync(1);

        // Reload preserves List view, sort param, and filtered query
        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("board-list-view")).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=list"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]sort=priority"));
        await Expect(Page.GetByTestId("card-filter-input")).ToHaveValueAsync("Alpha");
        await Expect(Page.GetByTestId("board-list-view").GetByTestId("list-view-row"))
            .ToHaveCountAsync(1);

        // Clear search, open card drawer from List view -> URL keeps view=list, survives reload & drawer close
        await Page.GetByTestId("card-filter-input").FillAsync("");
        await Expect(Page.GetByTestId("board-list-view").GetByTestId("list-view-row"))
            .ToHaveCountAsync(2);
        await Page.GetByTestId("board-list-view")
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Alpha Spec" })
            .Locator("button.title-link-btn")
            .ClickAsync();

        await Expect(Page.GetByTestId("card-detail-drawer")).ToBeVisibleAsync();
        await Expect(Page)
            .ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+/cards/URL-1\\?.*view=list"));

        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("card-detail-drawer")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("board-list-view")).ToBeVisibleAsync();

        await Page.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(Page.GetByTestId("card-detail-drawer")).Not.ToBeVisibleAsync();
        await Expect(Page.GetByTestId("board-list-view")).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=list"));

        // Calendar View (Week mode) survives refresh
        await Page.GetByTestId("view-mode-calendar").ClickAsync();
        var calendarView = Page.GetByTestId("board-calendar-view");
        await Expect(calendarView).ToBeVisibleAsync();
        await calendarView.GetByTestId("calendar-mode-week").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=calendar"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]calMode=week"));

        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("board-calendar-view")).ToBeVisibleAsync();
        await Expect(Page.Locator(".calendar-day-cell")).ToHaveCountAsync(7);

        // Analytics View (90 days, Story Points) survives refresh
        await Page.GetByTestId("view-mode-analytics").ClickAsync();
        var analyticsView = Page.GetByTestId("board-analytics-view");
        await Expect(analyticsView).ToBeVisibleAsync();
        await analyticsView.GetByTestId("analytics-window-select").ClickAsync();
        var opt90 = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Last 90 days" }
        ).First;
        await Expect(opt90).ToBeVisibleAsync();
        await opt90.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);

        await analyticsView
            .GetByTestId("analytics-weight-toggle")
            .Locator("mat-button-toggle", new() { HasText = "Story Points" })
            .ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=analytics"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]days=90"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]weight=points"));

        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("analytics-kpi-grid")).ToContainTextAsync("Completed (90d)");
        await Expect(Page.GetByTestId("analytics-kpi-grid")).ToContainTextAsync("pts");

        // Boards Hub: tab + filter persist across refresh
        await Page.GotoAsync($"{ServerUrl}/boards");
        await Page.GetByTestId("hub-tab-projects").ClickAsync();
        await Page.Locator("mat-chip-option", new() { HasText = "Starred" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]tab=projects"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]filter=starred"));

        await Page.ReloadAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]tab=projects"));
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]filter=starred"));
        await Expect(Page.GetByTestId("board-search-input")).ToBeVisibleAsync();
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

    private async Task QuickAddCardAsync(ILocator column, string title)
    {
        await column.GetByTestId("quick-add-trigger").ClickAsync();
        var dialog = Page.GetByTestId("create-card-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByTestId("create-card-title-input").FillAsync(title);
        await dialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(column.GetByTestId("kanban-card").Filter(new() { HasText = title }))
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ListView_BulkEditDialog_ShowsCommonAndMixedFields_AndUpdatesSimultaneously()
    {
        await RegisterAndLoginAsync();

        await Page.GetByTestId("new-board-btn").ClickAsync();
        var boardDialog = Page.Locator("app-board-dialog");
        await Expect(boardDialog).ToBeVisibleAsync();
        await boardDialog.Locator("input[formcontrolname='title']").FillAsync("Bulk Fields Lab");
        await boardDialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("BFL");
        await boardDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(boardDialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        var firstCol = Page.GetByTestId("kanban-column").First;

        // Card 1: High priority, Story Points 3, Due Dec 20 2026
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Alpha Work");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "High" }).ClickAsync();
        await createDialog.GetByTestId("create-card-story-points-input").FillAsync("3");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("12/20/2026");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Card 2: High priority (common!), Story Points 8 (mixed!), Due Dec 25 2026 (mixed!)
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Beta Work");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "High" }).ClickAsync();
        await createDialog.GetByTestId("create-card-story-points-input").FillAsync("8");
        await createDialog.GetByTestId("create-card-due-date-input").FillAsync("12/25/2026");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Switch to List View and select both cards
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var rows = Page.GetByTestId("list-view-row");
        await Expect(rows).ToHaveCountAsync(2);
        await rows.Nth(0).GetByTestId("list-row-checkbox").ClickAsync();
        await rows.Nth(1).GetByTestId("list-row-checkbox").ClickAsync();

        var bulkBar = Page.GetByTestId("bulk-action-bar");
        await Expect(bulkBar).ToBeVisibleAsync();
        await bulkBar.GetByTestId("bulk-edit-btn").ClickAsync();

        var editDialog = Page.GetByTestId("bulk-edit-dialog");
        await Expect(editDialog).ToBeVisibleAsync();

        // Priority is common (High) -> no Mixed badge
        await Expect(editDialog.GetByTestId("bulk-field-mixed-priority")).ToHaveCountAsync(0);
        await Expect(editDialog.GetByTestId("bulk-edit-priority-select"))
            .ToContainTextAsync("High");

        // Story Points and Due Date differ -> Mixed badges visible
        await Expect(editDialog.GetByTestId("bulk-field-mixed-story-points")).ToBeVisibleAsync();
        await Expect(editDialog.GetByTestId("bulk-field-mixed-due-date")).ToBeVisibleAsync();

        // Verify mobile width layout inside dialog
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();
        await Page.SetViewportSizeAsync(1280, 720);

        // Edit Priority -> Urgent and Due Date -> 12/29/2026 simultaneously (leaving Story Points mixed & untouched)
        await editDialog.GetByTestId("bulk-edit-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Urgent" }).ClickAsync();
        await editDialog.GetByTestId("bulk-edit-due-date-input").FillAsync("12/29/2026");
        await editDialog.GetByTestId("bulk-edit-due-date-input").BlurAsync();

        await Expect(Page.GetByTestId("bulk-edit-changes-count")).ToContainTextAsync("2 fields");
        await Page.GetByTestId("bulk-edit-submit-btn").ClickAsync();
        await Expect(editDialog).Not.ToBeVisibleAsync();

        // Verify both rows now show Urgent & Dec 29, while Story Points 3 & 8 remain preserved
        var alphaRow = rows.Filter(new() { HasText = "Alpha Work" });
        var betaRow = rows.Filter(new() { HasText = "Beta Work" });
        await Expect(alphaRow.GetByTestId("list-priority-select")).ToContainTextAsync("Urgent");
        await Expect(betaRow.GetByTestId("list-priority-select")).ToContainTextAsync("Urgent");
        await Expect(alphaRow.GetByTestId("list-due-input")).ToHaveValueAsync("12/29/2026");
        await Expect(betaRow.GetByTestId("list-due-input")).ToHaveValueAsync("12/29/2026");
        await Expect(alphaRow.Locator("input[type='number']")).ToHaveValueAsync("3");
        await Expect(betaRow.Locator("input[type='number']")).ToHaveValueAsync("8");
    }

    private async Task DragWithStepsAsync(ILocator source, ILocator target)
    {
        var sourceBox = await source.BoundingBoxAsync();
        var targetBox = await target.BoundingBoxAsync();
        Assert.IsNotNull(sourceBox);
        Assert.IsNotNull(targetBox);

        var startX = sourceBox.X + sourceBox.Width / 2;
        var startY = sourceBox.Y + sourceBox.Height / 2;
        var endX = targetBox.X + targetBox.Width / 2;
        var endY = targetBox.Y + targetBox.Height / 2;

        await Page.Mouse.MoveAsync(startX, startY);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(startX + 12, startY + 4, new() { Steps = 4 });
        await Page.Mouse.MoveAsync(endX, endY, new() { Steps = 16 });
        await Page.Mouse.UpAsync();
    }

    private async Task ExpectNoHorizontalOverflowAsync()
    {
        var overflow = await Page.EvaluateAsync<int>(
            "() => Math.max(0, document.documentElement.scrollWidth - window.innerWidth)"
        );
        Assert.IsLessThanOrEqualTo(
            1,
            overflow,
            $"Expected no horizontal overflow at mobile width, but overflow was {overflow}px."
        );
    }
}
