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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();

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
        var resolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(resolutionDialog).ToBeVisibleAsync();
        await resolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync();
        await Expect(resolutionDialog).Not.ToBeVisibleAsync();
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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();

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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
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
        await Expect(drawer).Not.ToBeVisibleAsync();
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Backend Engine" })
            .Locator("a.card-title-link")
            .ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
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
        var todayInput = $"{today.Month:D2}/{today.Day:D2}/{today.Year:D4}";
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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        var dueInput = drawer.Locator("input[formcontrolname='dueDate']");
        await dueInput.FillAsync(todayInput);
        await dueInput.BlurAsync();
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

        // Save current view as shared -> toggle default star icon (verify filled star) -> clear default -> switch back to Board -> apply Saved View -> returns to Calendar
        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        await Page.GetByTestId("open-save-view-btn").ClickAsync();
        await Page.GetByTestId("save-view-name-input").FillAsync("Release Cal View");
        await Page.GetByTestId("save-view-shared-checkbox").Locator("input").CheckAsync();
        await Page.GetByTestId("save-view-submit-btn").ClickAsync();
        await Expect(Page.GetByTestId("save-view-composer")).Not.ToBeVisibleAsync();

        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        var defaultStarBtn = Page.GetByTestId("toggle-default-saved-view-btn");
        var defaultStarIcon = defaultStarBtn.Locator("mat-icon");
        await Expect(defaultStarIcon).ToBeVisibleAsync();
        await Expect(defaultStarIcon).ToHaveTextAsync("star_outline");
        await Expect(defaultStarIcon).Not.ToHaveClassAsync(new Regex(@"\bstar-filled\b"));

        await defaultStarBtn.ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "as default view for everyone" })
            )
            .ToBeVisibleAsync();

        await Expect(Page.GetByTestId("saved-view-default-badge")).ToBeVisibleAsync();
        await Expect(defaultStarIcon).ToHaveTextAsync("star");
        await Expect(defaultStarIcon).ToHaveClassAsync(new Regex(@"\bstar-filled\b"));
        var starFontVariations = await defaultStarIcon.EvaluateAsync<string>(
            "el => getComputedStyle(el).fontVariationSettings"
        );
        Assert.IsTrue(
            Regex.IsMatch(starFontVariations, "(?:\"|')FILL(?:\"|')\\s+1\\b"),
            $"Expected default view star icon to have FILL 1, got: {starFontVariations}"
        );

        await defaultStarBtn.ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Removed" })
            )
            .ToBeVisibleAsync();

        await Expect(Page.GetByTestId("saved-view-default-badge")).ToHaveCountAsync(0);
        await Expect(defaultStarIcon).ToHaveTextAsync("star_outline");
        await Expect(defaultStarIcon).Not.ToHaveClassAsync(new Regex(@"\bstar-filled\b"));
        await Page.Locator(".cdk-overlay-backdrop.cdk-overlay-backdrop-showing").ClickAsync();
        await Expect(defaultStarIcon).ToHaveCountAsync(0);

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
        var bulkResolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(bulkResolutionDialog).ToBeVisibleAsync();
        await bulkResolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync();
        await Expect(bulkResolutionDialog).Not.ToBeVisibleAsync();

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
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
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
    public async Task MyFocus_HidesTimerButtonForProjectsWithoutTimeTrackingEnabled()
    {
        await RegisterAndLoginAsync();

        // Project 1: Timing enabled (default)
        await CreateBoardAsync("Timed Work", "TMD");
        await QuickAddCardAsync(Page.GetByTestId("kanban-column").First, "Tracked Task");

        // Project 2: Household Chores template (TimeTracking disabled)
        await Page.GotoAsync($"{ServerUrl}/boards");
        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-from-template-btn").ClickAsync();
        var picker = Page.Locator("app-board-template-picker-dialog");
        await Expect(picker).ToBeVisibleAsync();
        await picker.GetByTestId("template-option-household-chores").ClickAsync();
        await picker.GetByTestId("template-board-title-input").FillAsync("Untimed Chores");
        await picker.GetByTestId("template-board-prefix-input").FillAsync("UTM");
        await picker.GetByTestId("create-from-template-submit").ClickAsync();
        await Expect(picker).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        await QuickAddCardAsync(Page.GetByTestId("kanban-column").First, "Empty Dishwasher");

        // Open My Focus and verify timer button visibility per project setting
        await Page.GetByTestId("nav-focus-link").ClickAsync();
        var focusPage = Page.GetByTestId("my-focus-page");
        await Expect(focusPage).ToBeVisibleAsync();

        var timedCard = focusPage.Locator(".focus-card-row[data-card-key='TMD-1']");
        var untimedCard = focusPage.Locator(".focus-card-row[data-card-key='UTM-1']");
        await Expect(timedCard).ToBeVisibleAsync();
        await Expect(untimedCard).ToBeVisibleAsync();

        await Expect(timedCard.GetByTestId("focus-start-timer-btn")).ToBeVisibleAsync();
        await Expect(untimedCard.GetByTestId("focus-start-timer-btn")).ToHaveCountAsync(0);
        await Expect(untimedCard.GetByTestId("focus-mark-done-btn")).ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task MyFocus_DisplaysAssignedCardLabelsInBucketsAndTodayPlan()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Focus Labels Board", "FLB");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Labeled Focus Item");

        await createDialog.GetByTestId("create-card-labels-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Bug" }).ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Feature" })
            .ClickAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);

        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Navigate to My Focus (/focus) and confirm labels appear on the card row
        await Page.GetByTestId("nav-focus-link").ClickAsync();
        var focusPage = Page.GetByTestId("my-focus-page");
        await Expect(focusPage).ToBeVisibleAsync();

        var backlogCard = focusPage.Locator(
            "[data-testid='focus-bucket-backlog'] .focus-card-row[data-card-key='FLB-1']"
        );
        await Expect(backlogCard).ToBeVisibleAsync();
        var bucketLabels = backlogCard.GetByTestId("focus-card-label");
        await Expect(bucketLabels).ToHaveCountAsync(2);
        await Expect(bucketLabels.Nth(0)).ToContainTextAsync("Bug");
        await Expect(bucketLabels.Nth(1)).ToContainTextAsync("Feature");

        // Pin card into Today's Plan and confirm labels also render in the pinned row
        await backlogCard.GetByTestId("focus-pin-btn").ClickAsync();
        var pinnedCard = focusPage.Locator(
            "[data-testid='focus-bucket-today-plan'] .focus-card-row[data-card-key='FLB-1']"
        );
        await Expect(pinnedCard).ToBeVisibleAsync();
        var pinnedLabels = pinnedCard.GetByTestId("focus-card-label");
        await Expect(pinnedLabels).ToHaveCountAsync(2);
        await Expect(pinnedLabels.Nth(0)).ToContainTextAsync("Bug");
        await Expect(pinnedLabels.Nth(1)).ToContainTextAsync("Feature");

        var alignmentIssues = await Page.EvaluateAsync<string[]>(
            """
            () => {
                const errs = [];
                for (const pill of document.querySelectorAll('[data-testid="focus-card-label"]')) {
                    const pr = pill.getBoundingClientRect();
                    const pCenterY = pr.top + pr.height / 2;
                    for (const sel of ['.focus-label-dot', '.focus-label-name']) {
                        const el = pill.querySelector(sel);
                        if (!el) {
                            errs.push(`Missing ${sel} inside focus-card-label`);
                            continue;
                        }
                        const r = el.getBoundingClientRect();
                        const dy = Math.abs((r.top + r.height / 2) - pCenterY);
                        if (dy > 1.0) {
                            errs.push(`${sel} vertically off-center (${dy.toFixed(2)}px) inside pill "${pill.textContent?.trim()}"`);
                        }
                    }
                }
                return errs;
            }
            """
        );
        Assert.IsEmpty(
            alignmentIssues,
            $"Focus label pill alignment issues:\n{string.Join("\n", alignmentIssues)}"
        );

        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();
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

        await listView.Locator("th.col-priority .mat-sort-header-container").ClickAsync();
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

        // Story Points is hidden by default at 1280px; reveal it via the column chooser
        await Page.GetByTestId("list-columns-btn").ClickAsync();
        var colsMenu = Page.GetByTestId("list-columns-menu");
        await Expect(colsMenu).ToBeVisibleAsync();
        await colsMenu.GetByTestId("list-col-toggle-storyPoints").Locator("input").CheckAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(colsMenu).Not.ToBeVisibleAsync();

        await Expect(alphaRow.Locator("input[type='number']")).ToHaveValueAsync("3");
        await Expect(betaRow.Locator("input[type='number']")).ToHaveValueAsync("8");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ListView_ColumnWidthsColumnChooser_AndComposableAndOrFilters_Work()
    {
        await RegisterAndLoginAsync();

        // Create a board with recurrence enabled so the Repeat column renders
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var boardDialog = Page.Locator("app-board-dialog");
        await Expect(boardDialog).ToBeVisibleAsync();
        await boardDialog.Locator("input[formcontrolname='title']").FillAsync("List Power Lab");
        await boardDialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("LPL");
        await boardDialog.GetByTestId("feature-toggle-recurrence").Locator("input").CheckAsync();
        await boardDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(boardDialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        // Create a label "Backend"
        await Page.GetByTestId("labels-btn").ClickAsync();
        var labelDialog = Page.Locator("app-label-manager-dialog");
        await Expect(labelDialog).ToBeVisibleAsync();
        await labelDialog.Locator("input[formcontrolname='name']").FillAsync("Backend");
        await labelDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(labelDialog).ToContainTextAsync("Backend");
        await labelDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(labelDialog).Not.ToBeVisibleAsync();

        var firstCol = Page.GetByTestId("kanban-column").First;

        // Card 1: Urgent, recurring weekly (stays in To Do to verify Repeat column width & single-line badge)
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Weekly Sync");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Urgent" }).ClickAsync();
        await createDialog.GetByTestId("create-card-recurrence-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Weekly on ") })
            .ClickAsync();
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Card 2: Low, non-recurring (moved to Done in List View)
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Completed Spec");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Low" }).ClickAsync();
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Card 3: High, non-recurring (stays in To Do)
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("High Priority UI");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "High" }).ClickAsync();
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Card 4: Low, non-recurring, labeled Backend (stays in To Do)
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Labeled Low Task");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Low" }).ClickAsync();
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Open Card 4 to attach "Backend" label
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Labeled Low Task" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.Locator("mat-chip-option", new() { HasText = "Backend" }).ClickAsync();
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved LPL-4" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Switch to List View
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();
        var rows = listView.GetByTestId("list-view-row");
        await Expect(rows).ToHaveCountAsync(4);

        // Move Card 2 ("Completed Spec") to Done via inline status select
        var completedRow = rows.Filter(new() { HasText = "Completed Spec" });
        await completedRow.GetByTestId("list-col-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Done" })
            .First.ClickAsync();
        var resolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(resolutionDialog).ToBeVisibleAsync();
        await resolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync();
        await Expect(resolutionDialog).Not.ToBeVisibleAsync();
        await Expect(completedRow.GetByTestId("list-col-select")).ToContainTextAsync("Done");

        // Verify Repeat column stays compact/single-line with minimum width >= 180px
        var weeklyRow = rows.Filter(new() { HasText = "Weekly Sync" });
        var repeatBadge = weeklyRow.GetByTestId("list-recurrence-badge");
        await Expect(repeatBadge).ToBeVisibleAsync();
        var badgeBox = await repeatBadge.BoundingBoxAsync();
        var repeatCellBox = await weeklyRow.Locator("td.col-recurrence").BoundingBoxAsync();
        Assert.IsNotNull(badgeBox);
        Assert.IsNotNull(repeatCellBox);
        Assert.IsLessThan(
            44f,
            badgeBox.Height,
            $"Repeat badge wrapped vertically: {badgeBox.Height}px"
        );
        Assert.IsGreaterThanOrEqualTo(
            180f,
            repeatCellBox.Width,
            $"Repeat cell too narrow: {repeatCellBox.Width}px"
        );

        // Open Column Chooser and enable Stage, Labels, Blocked, Created
        await listView.GetByTestId("list-columns-btn").ClickAsync();
        var colsMenu = Page.GetByTestId("list-columns-menu");
        await Expect(colsMenu).ToBeVisibleAsync();
        foreach (var colId in new[] { "stage", "labels", "blocked", "createdAt" })
        {
            await colsMenu.GetByTestId($"list-col-toggle-{colId}").Locator("input").CheckAsync();
        }
        await Page.Keyboard.PressAsync("Escape");
        await Expect(colsMenu).Not.ToBeVisibleAsync();

        await Expect(listView.Locator("th.col-stage")).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-labels")).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-blocked")).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-date", new() { HasText = "Created" }))
            .ToBeVisibleAsync();
        await Expect(rows.Filter(new() { HasText = "Labeled Low Task" }))
            .ToContainTextAsync("Backend");

        // Reload confirms selected columns persist in localStorage
        await Page.ReloadAsync();
        listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-stage")).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-labels")).ToBeVisibleAsync();

        // Open Filter Builder and test Root OR: Status is Done OR Priority is High
        await Page.GetByTestId("filters-menu-btn").ClickAsync();
        var builder = Page.GetByTestId("board-filter-builder");
        await Expect(builder).ToBeVisibleAsync();

        await builder.GetByTestId("filter-root-logic-or").ClickAsync();
        await builder.GetByTestId("filter-add-rule-btn").ClickAsync();
        var rule1 = builder.GetByTestId("filter-rule-row").Nth(0);
        await rule1.GetByTestId("filter-rule-value").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "Done", Exact = true })
            .ClickAsync();

        await builder.GetByTestId("filter-add-rule-btn").ClickAsync();
        var rule2 = builder.GetByTestId("filter-rule-row").Nth(1);
        await rule2.GetByTestId("filter-rule-field").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "Priority", Exact = true })
            .ClickAsync();
        await rule2.GetByTestId("filter-rule-value").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "High", Exact = true })
            .ClickAsync();

        await Expect(listView.GetByTestId("list-view-row")).ToHaveCountAsync(2);
        await Expect(
                listView.GetByTestId("list-view-row").Filter(new() { HasText = "Completed Spec" })
            )
            .ToBeVisibleAsync();
        await Expect(
                listView.GetByTestId("list-view-row").Filter(new() { HasText = "High Priority UI" })
            )
            .ToBeVisibleAsync();

        // Switch to nested AND / OR: Status is not Done AND (Priority is High OR Labels has any of Backend)
        await builder.GetByTestId("filter-clear-rules-btn").ClickAsync();
        await builder.GetByTestId("filter-root-logic-and").ClickAsync();
        await builder.GetByTestId("filter-add-rule-btn").ClickAsync();
        var rootRule = builder.GetByTestId("filter-rule-row").Nth(0);
        await rootRule.GetByTestId("filter-rule-operator").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "is not", Exact = true })
            .ClickAsync();
        await rootRule.GetByTestId("filter-rule-value").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "Done", Exact = true })
            .ClickAsync();

        await builder.GetByTestId("filter-add-group-btn").ClickAsync();
        var nested = builder.GetByTestId("filter-nested-group");
        await Expect(nested).ToBeVisibleAsync();
        var nRule1 = nested.GetByTestId("filter-rule-row").Nth(0);
        await nRule1.GetByTestId("filter-rule-value").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "High", Exact = true })
            .ClickAsync();

        await nested.GetByTestId("filter-group-add-rule").ClickAsync();
        var nRule2 = nested.GetByTestId("filter-rule-row").Nth(1);
        await nRule2.GetByTestId("filter-rule-value").ClickAsync();
        await Page.Locator(".cdk-overlay-pane")
            .GetByRole(AriaRole.Option, new() { Name = "Backend", Exact = true })
            .ClickAsync();
        await Page.Keyboard.PressAsync("Escape");

        await Expect(listView.GetByTestId("list-view-row")).ToHaveCountAsync(2);
        await Expect(
                listView.GetByTestId("list-view-row").Filter(new() { HasText = "High Priority UI" })
            )
            .ToBeVisibleAsync();
        await Expect(
                listView.GetByTestId("list-view-row").Filter(new() { HasText = "Labeled Low Task" })
            )
            .ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]f="));

        // Verify mobile 360px has no horizontal overflow with Filter Builder open on List View
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();
        await Page.SetViewportSizeAsync(1280, 720);

        // Reload preserves URL filter state and chips strip
        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("board-list-view").GetByTestId("list-view-row"))
            .ToHaveCountAsync(2);
        await Expect(Page.GetByTestId("active-filter-chips-strip")).ToBeVisibleAsync();

        // Save current view with custom columns + nested filter
        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        await Page.GetByTestId("open-save-view-btn").ClickAsync();
        await Page.GetByTestId("save-view-name-input").FillAsync("Nested Triage");
        await Page.GetByTestId("save-view-submit-btn").ClickAsync();
        await Expect(Page.GetByTestId("save-view-composer")).Not.ToBeVisibleAsync();

        // Clear filters and reset columns
        await Page.GetByTestId("clear-filter-chips-btn").ClickAsync();
        await Page.GetByTestId("list-columns-btn").ClickAsync();
        await Page.GetByTestId("list-columns-reset-btn").ClickAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.GetByTestId("board-list-view").GetByTestId("list-view-row"))
            .ToHaveCountAsync(4);
        await Expect(Page.GetByTestId("board-list-view").Locator("th.col-stage"))
            .ToHaveCountAsync(0);

        // Re-apply saved view restores both nested filter and custom columns
        await Page.GetByTestId("saved-views-trigger").ClickAsync();
        await Page.GetByTestId("apply-saved-view-Nested Triage").ClickAsync();
        await Expect(Page.GetByTestId("board-list-view").GetByTestId("list-view-row"))
            .ToHaveCountAsync(2);
        await Expect(Page.GetByTestId("board-list-view").Locator("th.col-stage"))
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CardFlagging_PromptNotesSwimlaneListColumnAndFilter_Work()
    {
        await RegisterAndLoginAsync();

        // Create a board
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var boardDialog = Page.Locator("app-board-dialog");
        await Expect(boardDialog).ToBeVisibleAsync();
        await boardDialog.Locator("input[formcontrolname='title']").FillAsync("Flagging Lab");
        await boardDialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("FLG");
        await boardDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(boardDialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        // Create two cards
        var firstCol = Page.GetByTestId("kanban-column").First;
        var createDialog = Page.GetByTestId("create-card-dialog");

        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Flagged Ticket");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("Normal Ticket");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // Add flag via card context menu with optional note
        var flaggedCard = Page.GetByTestId("kanban-card")
            .Filter(new() { HasText = "Flagged Ticket" });
        await Expect(flaggedCard).ToBeVisibleAsync();
        await flaggedCard.Locator("button.card-menu-btn").ClickAsync();
        await Page.GetByTestId("card-menu-flag-btn").ClickAsync();

        var flagDialog = Page.GetByTestId("card-flag-dialog");
        await Expect(flagDialog).ToBeVisibleAsync();
        await flagDialog.GetByTestId("flag-note-input").FillAsync("Waiting on vendor API key");
        await flagDialog.GetByTestId("flag-confirm-btn").ClickAsync();
        await Expect(flagDialog).Not.ToBeVisibleAsync();

        // Verify amber flagged badge and class on board card
        await Expect(flaggedCard.GetByTestId("card-flagged-badge")).ToBeVisibleAsync();
        await Expect(flaggedCard).ToHaveClassAsync(new Regex(@"\bis-flagged\b"));

        // Open card detail drawer and verify flag banner + comment
        await flaggedCard.Locator("a.card-title-link").ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-flag-banner")).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-flag-note"))
            .ToContainTextAsync("Waiting on vendor API key");
        await Expect(drawer).ToContainTextAsync("Flag added:");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Group By Flagged -> verify Flagged (1) and Not Flagged (1) swimlanes
        await Page.GetByTestId("group-by-btn").ClickAsync();
        await Page.GetByTestId("group-by-flagged-option").ClickAsync();
        var swimlanes = Page.GetByTestId("swimlane-row");
        await Expect(swimlanes).ToHaveCountAsync(2);
        var flaggedLane = swimlanes.Filter(new() { HasText = "Flagged" }).First;
        var notFlaggedLane = swimlanes.Filter(new() { HasText = "Not Flagged" });
        await Expect(flaggedLane.GetByTestId("swimlane-row-count")).ToHaveTextAsync("1");
        await Expect(notFlaggedLane.GetByTestId("swimlane-row-count")).ToHaveTextAsync("1");

        // Verify mobile 360px layout has no horizontal overflow with Flagged swimlanes & drawer header
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();

        await Page.GetByTestId("kanban-card")
            .Filter(new() { HasText = "Flagged Ticket" })
            .Locator("a.card-title-link")
            .ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();
        await Expect(drawer.GetByTestId("drawer-flag-btn")).Not.ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("toggle-drawer-expand-btn")).Not.ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-more-actions-btn")).ToBeVisibleAsync();
        await drawer.GetByTestId("drawer-more-actions-btn").ClickAsync();
        await Expect(Page.GetByTestId("drawer-menu-flag-btn")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("drawer-menu-flag-btn")).ToContainTextAsync("Remove Flag");
        await Expect(Page.GetByTestId("drawer-menu-copy-link-btn")).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(1280, 720);

        // Switch to List View -> Flagged column auto-visible with badge + note preview
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();
        await Expect(listView.Locator("th.col-flagged")).ToBeVisibleAsync();
        var flaggedRow = listView
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Flagged Ticket" });
        await Expect(flaggedRow.GetByTestId("list-flagged-badge")).ToBeVisibleAsync();
        await Expect(flaggedRow.GetByTestId("list-flagged-badge"))
            .ToContainTextAsync("Waiting on vendor API key");

        // Filter Builder quick preset: Flagged
        await Page.GetByTestId("filters-menu-btn").ClickAsync();
        var builder = Page.GetByTestId("board-filter-builder");
        await Expect(builder).ToBeVisibleAsync();
        await builder.GetByTestId("filter-preset-flagged").ClickAsync();
        await Expect(builder.GetByTestId("filter-match-summary"))
            .ToContainTextAsync("1 of 2 matching");
        await Expect(listView.GetByTestId("list-view-row")).ToHaveCountAsync(1);
        await builder.GetByTestId("filter-preset-flagged").ClickAsync();
        await Expect(listView.GetByTestId("list-view-row")).ToHaveCountAsync(2);

        // Remove flag from List View badge -> verify existing note shown, add removal note
        await flaggedRow.GetByTestId("list-flagged-badge").ClickAsync();
        await Expect(flagDialog).ToBeVisibleAsync();
        await Expect(flagDialog.GetByTestId("flag-existing-note"))
            .ToContainTextAsync("Waiting on vendor API key");
        await flagDialog.GetByTestId("flag-note-input").FillAsync("Vendor API key arrived");
        await flagDialog.GetByTestId("flag-confirm-btn").ClickAsync();
        await Expect(flagDialog).Not.ToBeVisibleAsync();

        // Flagged badge removed, and removal note saved in card comments
        await Expect(flaggedRow.GetByTestId("list-flagged-badge")).ToHaveCountAsync(0);
        await flaggedRow.Locator(".title-link-btn").ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-flag-banner")).Not.ToBeVisibleAsync();
        await Expect(drawer).ToContainTextAsync("Flag removed:");
        await Expect(drawer).ToContainTextAsync("Vendor API key arrived");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CalendarView_HidesCompletedItemsByDefault_AndStylesThemWhenShown()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Completed Calendar", "CCAL");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Open Launch Task");
        await QuickAddCardAsync(firstCol, "Finished Release Prep");
        await QuickAddCardAsync(firstCol, "Finished Unscheduled Note");

        var today = DateTime.Now.Date;
        var todayIso = today.ToString("yyyy-MM-dd");
        var todayInput = $"{today.Month:D2}/{today.Day:D2}/{today.Year:D4}";

        foreach (
            var (title, cardNum) in new[] { ("Open Launch Task", 1), ("Finished Release Prep", 2) }
        )
        {
            await firstCol
                .GetByTestId("kanban-card")
                .Filter(new() { HasText = title })
                .Locator("a.card-title-link")
                .ClickAsync();
            var drawer = Page.GetByTestId("card-detail-drawer");
            await Expect(drawer).ToBeVisibleAsync();
            await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
            var dueInput = drawer.Locator("input[formcontrolname='dueDate']");
            await dueInput.FillAsync(todayInput);
            await dueInput.BlurAsync();
            await drawer.GetByTestId("save-card-btn").ClickAsync();
            await Expect(
                    Page.Locator("mat-snack-bar-container:not([mat-exit])")
                        .Filter(new() { HasText = $"Saved CCAL-{cardNum}" })
                )
                .ToBeVisibleAsync();
            await drawer.GetByTestId("close-drawer-btn").ClickAsync();
            await Expect(drawer).Not.ToBeVisibleAsync();
        }

        // Move CCAL-2 and CCAL-3 to Done
        await Page.GetByTestId("toggle-select-mode-btn").ClickAsync();
        await Page.GetByTestId("card-select-CCAL-2").Locator("input").CheckAsync();
        await Page.GetByTestId("card-select-CCAL-3").Locator("input").CheckAsync();

        var bulkBar = Page.GetByTestId("bulk-action-bar");
        await Expect(bulkBar).ToBeVisibleAsync();
        await bulkBar.GetByTestId("bulk-move-menu-btn").ClickAsync();
        await Page.GetByTestId("bulk-move-col-Done").ClickAsync();
        var bulkResolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(bulkResolutionDialog).ToBeVisibleAsync();
        await bulkResolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync();
        await Expect(bulkResolutionDialog).Not.ToBeVisibleAsync();

        var doneCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Done" });
        await Expect(doneCol.GetByTestId("kanban-card")).ToHaveCountAsync(2);

        // Switch to Calendar View: completed cards are hidden by default
        await Page.GetByTestId("view-mode-calendar").ClickAsync();
        var calendarView = Page.GetByTestId("board-calendar-view");
        await Expect(calendarView).ToBeVisibleAsync();

        var todayCell = calendarView.GetByTestId($"calendar-day-{todayIso}");
        await Expect(todayCell.GetByTestId("calendar-card-CCAL-1")).ToBeVisibleAsync();
        await Expect(todayCell.GetByTestId("calendar-card-CCAL-2")).ToHaveCountAsync(0);
        await Expect(calendarView.GetByTestId("unscheduled-card-CCAL-3")).ToHaveCountAsync(0);

        var completedToggle = calendarView.GetByTestId("calendar-toggle-completed");
        await Expect(completedToggle).ToContainTextAsync("Show completed (2)");
        await Expect(completedToggle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(calendarView.GetByTestId("unscheduled-empty-state"))
            .ToContainTextAsync("1 completed hidden");

        // Show completed cards: verify distinct styling and URL sync
        await completedToggle.ClickAsync();
        await Expect(completedToggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]calCompleted=1"));

        var doneScheduledChip = todayCell.GetByTestId("calendar-card-CCAL-2");
        await Expect(doneScheduledChip).ToBeVisibleAsync();
        await Expect(doneScheduledChip).ToHaveClassAsync(new Regex(@"\bis-completed\b"));
        await Expect(doneScheduledChip.GetByTestId("calendar-card-completed-icon"))
            .ToBeVisibleAsync();

        var textDecoration = await doneScheduledChip
            .Locator(".chip-title")
            .EvaluateAsync<string>("el => getComputedStyle(el).textDecorationLine");
        Assert.AreEqual("line-through", textDecoration);

        var doneUnscheduledChip = calendarView.GetByTestId("unscheduled-card-CCAL-3");
        await Expect(doneUnscheduledChip).ToBeVisibleAsync();
        await Expect(doneUnscheduledChip).ToHaveClassAsync(new Regex(@"\bis-completed\b"));
        await Expect(doneUnscheduledChip.GetByTestId("calendar-card-completed-icon"))
            .ToBeVisibleAsync();

        // Persists across reload
        await Page.ReloadAsync();
        await Expect(calendarView).ToBeVisibleAsync();
        await Expect(todayCell.GetByTestId("calendar-card-CCAL-2")).ToBeVisibleAsync();
        await Expect(todayCell.GetByTestId("calendar-card-CCAL-2"))
            .ToHaveClassAsync(new Regex(@"\bis-completed\b"));
        await Expect(calendarView.GetByTestId("unscheduled-card-CCAL-3")).ToBeVisibleAsync();

        // Mobile 360px layout check
        await Page.SetViewportSizeAsync(360, 800);
        await Expect(completedToggle).ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();

        // Restore viewport and toggle off again
        await Page.SetViewportSizeAsync(1280, 720);
        await completedToggle.ClickAsync();
        await Expect(completedToggle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(todayCell.GetByTestId("calendar-card-CCAL-2")).ToHaveCountAsync(0);
        await Expect(calendarView.GetByTestId("unscheduled-card-CCAL-3")).ToHaveCountAsync(0);
        await Expect(Page).Not.ToHaveURLAsync(new Regex("[?&]calCompleted="));
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task ProjectSettings_DisableTimelineView_HidesNavRedirectsActiveViewAndPersists()
    {
        var consoleErrors = new List<string>();
        var serverErrors = new List<string>();

        Page.Console += (_, msg) =>
        {
            if (string.Equals(msg.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Add(msg.Text);
            }
        };
        Page.Response += (_, resp) =>
        {
            if (resp.Status >= 500)
            {
                serverErrors.Add($"{resp.Status} {resp.Url}");
            }
        };

        var screenshotDir = Environment.GetEnvironmentVariable("SLIDE_AUDIT_SCREENSHOT_DIR");
        if (!string.IsNullOrWhiteSpace(screenshotDir))
        {
            Directory.CreateDirectory(screenshotDir);
        }

        async Task CaptureAsync(string name)
        {
            if (string.IsNullOrWhiteSpace(screenshotDir))
            {
                return;
            }

            await Page.ScreenshotAsync(
                new PageScreenshotOptions
                {
                    Path = Path.Combine(screenshotDir, $"{name}.png"),
                    FullPage = false,
                }
            );
        }

        await Page.SetViewportSizeAsync(1440, 900);
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Timeline Toggle Board", "TTB");

        var boardUrl = Page.Url.Split('?')[0];

        // Timeline view is enabled by default
        var timelineNav = Page.GetByTestId("view-mode-timeline");
        await Expect(timelineNav).ToBeVisibleAsync();
        await timelineNav.ClickAsync();
        var timelineView = Page.GetByTestId("timeline-view");
        await Expect(timelineView).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("[?&]view=timeline"));

        // Open Project Settings in Light mode & check 1440px + 360px layout
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Light" }).ClickAsync();

        await Page.GetByTestId("board-settings-btn").ClickAsync();
        var settingsDialog = Page.Locator("app-board-dialog");
        await Expect(settingsDialog).ToBeVisibleAsync();

        var timelineCheckbox = settingsDialog
            .GetByTestId("feature-toggle-timelineView")
            .Locator("input");
        await Expect(timelineCheckbox).ToBeVisibleAsync();
        await Expect(timelineCheckbox).ToBeCheckedAsync();
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("settings-timeline-1440-light");

        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(200);
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("settings-timeline-360-light");

        // Disable Timeline view and save settings
        await Page.SetViewportSizeAsync(1440, 900);
        await timelineCheckbox.UncheckAsync();
        await Expect(timelineCheckbox).Not.ToBeCheckedAsync();
        await settingsDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(settingsDialog).Not.ToBeVisibleAsync();

        // Nav button hides, active Timeline view redirects to Board view
        await Expect(timelineNav).ToHaveCountAsync(0);
        await Expect(timelineView).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId("kanban-column").First).ToBeVisibleAsync();

        // Direct deep-link to ?view=timeline and reload stay redirected off Timeline
        await Page.GotoAsync($"{boardUrl}?view=timeline");
        await Expect(Page.GetByTestId("kanban-column").First).ToBeVisibleAsync();
        await Expect(timelineNav).ToHaveCountAsync(0);
        await Expect(timelineView).ToHaveCountAsync(0);

        await Page.ReloadAsync();
        await Expect(Page.GetByTestId("kanban-column").First).ToBeVisibleAsync();
        await Expect(timelineNav).ToHaveCountAsync(0);
        await Expect(timelineView).ToHaveCountAsync(0);

        // Verify Dark mode Project Settings dialog & re-enable Timeline view
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Dark" }).ClickAsync();

        await Page.GetByTestId("board-settings-btn").ClickAsync();
        await Expect(settingsDialog).ToBeVisibleAsync();
        await Expect(timelineCheckbox).Not.ToBeCheckedAsync();
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("settings-timeline-1440-dark");

        await timelineCheckbox.CheckAsync();
        await Expect(timelineCheckbox).ToBeCheckedAsync();
        await settingsDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(settingsDialog).Not.ToBeVisibleAsync();

        await Expect(timelineNav).ToBeVisibleAsync();
        await timelineNav.ClickAsync();
        await Expect(timelineView).ToBeVisibleAsync();

        Assert.IsEmpty(
            consoleErrors,
            $"Unexpected console errors: {string.Join("; ", consoleErrors)}"
        );
        Assert.IsEmpty(
            serverErrors,
            $"Unexpected 5xx responses: {string.Join("; ", serverErrors)}"
        );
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
