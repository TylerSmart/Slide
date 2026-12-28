using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class AnalyticsPortabilityAndCalendarE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task AnalyticsView_DisplaysFlowMetricsWeightToggleAndMobile360px_Works()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Flow Analytics E2E", "FLO");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Completed Feature");
        await QuickAddCardAsync(firstCol, "In Flight Item");

        // Set story points = 5 on "Completed Feature" via drawer
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Completed Feature" })
            .Locator("a.card-title-link")
            .ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.Locator("input[formcontrolname='storyPoints']").FillAsync("5");
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved FLO-1" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Move "Completed Feature" to Done via List View to populate cycle time and throughput
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();

        var completedRow = listView
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Completed Feature" });
        await completedRow.GetByTestId("list-col-select").ClickAsync();
        var doneOption = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Done" }
        ).First;
        await Expect(doneOption).ToBeVisibleAsync();
        await doneOption.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        var resolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(resolutionDialog).ToBeVisibleAsync();
        await Page.RunAndWaitForResponseAsync(
            () => resolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync(),
            resp => resp.Url.Contains("/move", StringComparison.OrdinalIgnoreCase) && resp.Ok
        );
        await Expect(resolutionDialog).Not.ToBeVisibleAsync();
        await Expect(completedRow.GetByTestId("list-col-select")).ToContainTextAsync("Done");

        // Switch to Analytics View and assert charts + KPI cards render
        await Page.GetByTestId("view-mode-analytics").ClickAsync();
        var analyticsView = Page.GetByTestId("board-analytics-view");
        await Expect(analyticsView).ToBeVisibleAsync();

        var kpiGrid = analyticsView.GetByTestId("analytics-kpi-grid");
        await Expect(kpiGrid).ToBeVisibleAsync();
        await Expect(kpiGrid).ToContainTextAsync("Completed (30d)");
        await Expect(kpiGrid).ToContainTextAsync("1 cards");
        await Expect(kpiGrid).ToContainTextAsync("5 pts");

        await Expect(analyticsView.GetByTestId("analytics-cfd-chart")).ToBeVisibleAsync();
        await Expect(analyticsView.GetByTestId("analytics-throughput-chart")).ToBeVisibleAsync();

        var dist = analyticsView.GetByTestId("analytics-column-distribution");
        await Expect(dist).ToBeVisibleAsync();
        await Expect(dist).ToContainTextAsync("Done");

        // Toggle weight metric to Story Points
        var weightToggle = analyticsView.GetByTestId("analytics-weight-toggle");
        await weightToggle.Locator("mat-button-toggle[value='points'] button").ClickAsync();
        await Expect(dist).ToContainTextAsync("5 pts");

        // Change analytics window selector to Last 90 days
        await analyticsView.GetByTestId("analytics-window-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Last 90 days" })
            .ClickAsync();
        await Expect(kpiGrid).ToContainTextAsync("Completed (90d)");

        // Verify mobile 360px viewport fits cleanly without horizontal overflow
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task AnalyticsCharts_RenderDistinctColorsAndHoverTooltipsAcrossLightAndDarkModes_Works()
    {
        var consoleErrors = new List<string>();
        Page.Console += (_, msg) =>
        {
            if (string.Equals(msg.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Add(msg.Text);
            }
        };
        Page.PageError += (_, err) => consoleErrors.Add(err);

        await RegisterAndLoginAsync();
        await CreateBoardAsync("Chart Readability E2E", "CHR");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Backlog Sample Card");
        await QuickAddCardAsync(firstCol, "Active Sample Card");
        await QuickAddCardAsync(firstCol, "Done Sample Card");

        // Populate all three CFD stages (Backlog, Active, Done) via List View
        await Page.GetByTestId("view-mode-list").ClickAsync();
        var listView = Page.GetByTestId("board-list-view");
        await Expect(listView).ToBeVisibleAsync();

        var activeRow = listView
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Active Sample Card" });
        await activeRow.GetByTestId("list-col-select").ClickAsync();
        var inProgressOpt = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "In Progress" }
        ).First;
        await Expect(inProgressOpt).ToBeVisibleAsync();
        await Page.RunAndWaitForResponseAsync(
            () => inProgressOpt.ClickAsync(),
            resp => resp.Url.Contains("/move", StringComparison.OrdinalIgnoreCase) && resp.Ok
        );
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        await Expect(activeRow.GetByTestId("list-col-select")).ToContainTextAsync("In Progress");

        var doneRow = listView
            .GetByTestId("list-view-row")
            .Filter(new() { HasText = "Done Sample Card" });
        await doneRow.GetByTestId("list-col-select").ClickAsync();
        var doneOpt = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Done" }
        ).First;
        await Expect(doneOpt).ToBeVisibleAsync();
        await doneOpt.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        var resolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(resolutionDialog).ToBeVisibleAsync();
        await Page.RunAndWaitForResponseAsync(
            () => resolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync(),
            resp => resp.Url.Contains("/move", StringComparison.OrdinalIgnoreCase) && resp.Ok
        );
        await Expect(resolutionDialog).Not.ToBeVisibleAsync();
        await Expect(doneRow.GetByTestId("list-col-select")).ToContainTextAsync("Done");

        // Switch to Analytics View and verify both Light and Dark chart rendering + hover tooltips
        await Page.GetByTestId("view-mode-analytics").ClickAsync();
        var analyticsView = Page.GetByTestId("board-analytics-view");
        await Expect(analyticsView).ToBeVisibleAsync();

        // Wait for move confirmation snackbar to dismiss so overlays cannot intercept chart hovers
        await Expect(Page.Locator("mat-snack-bar-container, .mdc-snackbar")).ToHaveCountAsync(0);

        var cfdCanvas = analyticsView.GetByTestId("analytics-cfd-chart").Locator("canvas");
        var throughputCanvas = analyticsView
            .GetByTestId("analytics-throughput-chart")
            .Locator("canvas");
        await Expect(cfdCanvas).ToBeVisibleAsync();
        await Expect(throughputCanvas).ToBeVisibleAsync();

        async Task VerifyChartsInModeAsync(string modeName, string menuLabel)
        {
            await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
            await Page.GetByRole(AriaRole.Menuitem, new() { Name = menuLabel }).ClickAsync();
            await Page.WaitForFunctionAsync(
                "expected => document.documentElement.getAttribute('data-theme') === expected",
                modeName
            );

            // Let Angular effect() repaint Canvas frames after theme switch
            await Page.WaitForTimeoutAsync(200);

            var colorStats = await cfdCanvas.EvaluateAsync<int[]>(
                """
                canvas => {
                    const ctx = canvas.getContext('2d');
                    if (!ctx || canvas.width === 0 || canvas.height === 0) return [0, 0, 0, 0];
                    const data = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
                    let green = 0, amber = 0, blue = 0, saturated = 0;
                    for (let i = 0; i < data.length; i += 4) {
                        const r = data[i], g = data[i + 1], b = data[i + 2], a = data[i + 3];
                        if (a < 180) continue;
                        const max = Math.max(r, g, b);
                        const min = Math.min(r, g, b);
                        if (max - min <= 25) continue;
                        saturated++;
                        if (g > r + 25 && g > b + 20) green++;
                        else if (r > b + 60 && g > b + 35) amber++;
                        else if (b > r + 50) blue++;
                    }
                    return [saturated, green, amber, blue];
                }
                """
            );

            Assert.IsGreaterThan(
                50,
                colorStats[0],
                $"Expected colored chart pixels in {modeName} mode, got saturated={colorStats[0]}."
            );
            Assert.IsGreaterThan(
                0,
                colorStats[1],
                $"Expected green Done series pixels in {modeName} mode."
            );
            Assert.IsGreaterThan(
                0,
                colorStats[2],
                $"Expected amber Active series pixels in {modeName} mode."
            );
            Assert.IsGreaterThan(
                0,
                colorStats[3],
                $"Expected blue Backlog series pixels in {modeName} mode."
            );

            // Verify hover tooltip actually repaints pixels on both CFD & Throughput canvases
            async Task AssertHoverRepaintsTooltipAsync(
                ILocator canvas,
                string label,
                float xOffsetFromRight
            )
            {
                await canvas.ScrollIntoViewIfNeededAsync();
                var box = await canvas.BoundingBoxAsync();
                Assert.IsNotNull(box, $"Missing bounding box for {label}.");

                await canvas.EvaluateAsync(
                    "c => { c.__slideBeforePixels = new Uint8ClampedArray(c.getContext('2d').getImageData(0, 0, c.width, c.height).data); }"
                );

                await Page.Mouse.MoveAsync(
                    box.X + box.Width - xOffsetFromRight,
                    box.Y + box.Height * 0.5f
                );
                await Page.WaitForTimeoutAsync(200);

                var diffCount = await canvas.EvaluateAsync<int>(
                    """
                    c => {
                        const before = c.__slideBeforePixels;
                        delete c.__slideBeforePixels;
                        if (!before) return 0;
                        const after = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
                        let diffs = 0;
                        for (let i = 0; i < after.length; i += 4) {
                            if (Math.abs(after[i] - before[i]) > 8
                                || Math.abs(after[i + 1] - before[i + 1]) > 8
                                || Math.abs(after[i + 2] - before[i + 2]) > 8) {
                                diffs++;
                            }
                        }
                        return diffs;
                    }
                    """
                );

                Assert.IsGreaterThan(
                    200,
                    diffCount,
                    $"Expected hover tooltip to paint on {label} in {modeName} mode (diffPixels={diffCount})."
                );

                await Page.Mouse.MoveAsync(5f, 5f);
                await Page.WaitForTimeoutAsync(100);
            }

            await AssertHoverRepaintsTooltipAsync(cfdCanvas, "CFD chart", 18f);
            await AssertHoverRepaintsTooltipAsync(throughputCanvas, "Weekly Throughput chart", 36f);
        }

        await VerifyChartsInModeAsync("light", "Light");
        await VerifyChartsInModeAsync("dark", "Dark");

        Assert.IsEmpty(
            consoleErrors,
            $"Unexpected console errors:\n{string.Join("\n", consoleErrors)}"
        );
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task Portability_CsvImportMapperAndJsonExportImportRoundTrip_Works()
    {
        await RegisterAndLoginAsync();
        var boardId = await CreateBoardAsync("Portability Source", "PRT");

        await Page.GetByTestId("board-portability-btn").ClickAsync();
        var portDialog = Page.Locator("app-board-portability-dialog");
        await Expect(portDialog).ToBeVisibleAsync();

        // Export buttons present on Export tab
        await Expect(portDialog.GetByTestId("export-json-btn")).ToBeVisibleAsync();
        await Expect(portDialog.GetByTestId("export-csv-btn")).ToBeVisibleAsync();
        await Expect(portDialog.GetByTestId("export-md-btn")).ToBeVisibleAsync();

        // Switch to CSV Import tab and map/import 2 cards including a new column & labels
        await portDialog.Locator(".mat-mdc-tab", new() { HasText = "CSV Import" }).ClickAsync();
        const string csvPayload =
            "Title,Status,Priority,Points,Labels\nMigrate DNS,QA Review,High,3,Infra\nRotate Certs,Done,Urgent,2,Security";
        await portDialog.GetByTestId("csv-import-textarea").FillAsync(csvPayload);

        // Verify auto-detected column mapper dropdown is populated and submit
        await Expect(portDialog.GetByTestId("csv-map-title-select")).ToContainTextAsync("Title");
        await Expect(portDialog.GetByTestId("csv-map-column-select")).ToContainTextAsync("Status");
        await portDialog.GetByTestId("csv-import-submit-btn").ClickAsync();

        var csvResult = portDialog.GetByTestId("csv-import-result");
        await Expect(csvResult).ToBeVisibleAsync();
        await Expect(csvResult).ToContainTextAsync("Imported 2 card(s)");
        await Expect(csvResult).ToContainTextAsync("1 new column(s)");
        await Expect(csvResult).ToContainTextAsync("2 new label(s)");

        await portDialog.GetByTestId("close-portability-dialog").ClickAsync();
        await Expect(portDialog).Not.ToBeVisibleAsync();

        // Verify imported column and card appear on source board
        var qaColumn = Page.GetByTestId("kanban-column").Filter(new() { HasText = "QA Review" });
        await Expect(qaColumn).ToBeVisibleAsync();
        await Expect(qaColumn.GetByTestId("kanban-card").Filter(new() { HasText = "Migrate DNS" }))
            .ToBeVisibleAsync();

        // Export lossless Slide JSON via API and restore as a brand new board via Boards Hub dialog
        var token = await GetAccessTokenAsync();
        using var httpClient = new HttpClient { BaseAddress = new Uri(ServerUrl) };
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );

        var exportResp = await httpClient.GetAsync($"/api/boards/{boardId}/export/json");
        Assert.AreEqual(HttpStatusCode.OK, exportResp.StatusCode);
        var exportedJson = await exportResp.Content.ReadAsStringAsync();
        Assert.IsTrue(exportedJson.Contains("Migrate DNS", StringComparison.Ordinal));

        await Page.GotoAsync($"{ServerUrl}/boards");
        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("import-json-board-btn").ClickAsync();

        var importDialog = Page.Locator("app-board-json-import-dialog");
        await Expect(importDialog).ToBeVisibleAsync();
        await importDialog.GetByTestId("json-import-textarea").FillAsync(exportedJson);
        await importDialog
            .GetByTestId("json-import-title-input")
            .FillAsync("Restored Portability Board");
        await importDialog.GetByTestId("json-import-prefix-input").FillAsync("RPT");
        await importDialog.GetByTestId("json-import-submit-btn").ClickAsync();

        await Expect(importDialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        Assert.AreNotEqual($"{ServerUrl}/boards/{boardId}", Page.Url);

        await Expect(Page.Locator(".board-heading-wrap h1"))
            .ToHaveTextAsync("Restored Portability Board");
        await Expect(Page.Locator(".prefix-tag")).ToHaveTextAsync("RPT");
        await Expect(Page.GetByTestId("kanban-card").Filter(new() { HasText = "Migrate DNS" }))
            .ToBeVisibleAsync();
        await Expect(Page.GetByTestId("kanban-card").Filter(new() { HasText = "Rotate Certs" }))
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CalendarFeed_GenerateCopyFetchIcsRotateAndRevoke_Works()
    {
        await RegisterAndLoginAsync();
        await Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await CreateBoardAsync("Calendar Feed E2E", "CAL");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Submit Quarterly Audit");

        // Add due date so card appears in personal .ics feed
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Submit Quarterly Audit" })
            .Locator("a.card-title-link")
            .ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        var dueDate = DateTime.Now.Date.AddDays(3);
        var dueInputValue = $"{dueDate.Month:D2}/{dueDate.Day:D2}/{dueDate.Year:D4}";
        var dueInput = drawer.Locator("input[formcontrolname='dueDate']");
        await dueInput.FillAsync(dueInputValue);
        await dueInput.BlurAsync();
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved CAL-1" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();

        // Open Account Settings -> Notifications -> Calendar Feed panel
        await Page.Locator("button.user-profile-btn").ClickAsync();
        await Page.GetByTestId("notifications-menu-item").ClickAsync();

        var accountDialog = Page.Locator("app-account-settings-dialog");
        await Expect(accountDialog).ToBeVisibleAsync();

        var feedPanel = accountDialog.GetByTestId("calendar-feed-panel");
        await Expect(feedPanel).ToBeVisibleAsync();

        await feedPanel.GetByTestId("generate-ics-token-btn").ClickAsync();
        var urlInput = feedPanel.GetByTestId("ics-feed-url-input");
        await Expect(urlInput).ToBeVisibleAsync();

        var initialFeedUrl = await urlInput.InputValueAsync();
        Assert.IsTrue(
            Regex.IsMatch(initialFeedUrl, ".*/api/calendar/[A-Za-z0-9_-]+\\.ics$"),
            $"Unexpected .ics URL format: {initialFeedUrl}"
        );

        await feedPanel.GetByTestId("copy-ics-url-btn").ClickAsync();

        // Fetch .ics anonymously without auth header
        using var anonymousClient = new HttpClient();
        var icsResp = await anonymousClient.GetAsync(initialFeedUrl);
        Assert.AreEqual(HttpStatusCode.OK, icsResp.StatusCode);
        Assert.AreEqual("text/calendar", icsResp.Content.Headers.ContentType?.MediaType);
        var icsBody = await icsResp.Content.ReadAsStringAsync();
        Assert.IsTrue(icsBody.Contains("BEGIN:VCALENDAR", StringComparison.Ordinal));
        Assert.IsTrue(icsBody.Contains("BEGIN:VEVENT", StringComparison.Ordinal));
        Assert.IsTrue(icsBody.Contains("BEGIN:VTODO", StringComparison.Ordinal));
        Assert.IsTrue(icsBody.Contains("Submit Quarterly Audit", StringComparison.Ordinal));

        // Rotate URL: old link returns 404, new link returns 200
        await feedPanel.GetByTestId("generate-ics-token-btn").ClickAsync();
        await Expect(urlInput).Not.ToHaveValueAsync(initialFeedUrl);
        var rotatedFeedUrl = await urlInput.InputValueAsync();
        Assert.AreNotEqual(initialFeedUrl, rotatedFeedUrl);

        var oldResp = await anonymousClient.GetAsync(initialFeedUrl);
        Assert.AreEqual(HttpStatusCode.NotFound, oldResp.StatusCode);
        var rotatedResp = await anonymousClient.GetAsync(rotatedFeedUrl);
        Assert.AreEqual(HttpStatusCode.OK, rotatedResp.StatusCode);

        // Verify 360px viewport inside Notifications dialog has no horizontal overflow
        await Page.SetViewportSizeAsync(360, 740);
        await ExpectNoHorizontalOverflowAsync();

        // Revoke token: input disappears and rotated URL returns 404
        await feedPanel.GetByTestId("revoke-ics-token-btn").ClickAsync();
        await Expect(urlInput).ToHaveCountAsync(0);
        var revokedResp = await anonymousClient.GetAsync(rotatedFeedUrl);
        Assert.AreEqual(HttpStatusCode.NotFound, revokedResp.StatusCode);
    }

    private async Task<string> CreateBoardAsync(string title, string keyPrefix)
    {
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator("input[formcontrolname='title']").FillAsync(title);
        await dialog.Locator("input[formcontrolname='keyPrefix']").FillAsync(keyPrefix);
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        var match = Regex.Match(Page.Url, "/boards/([0-9a-f-]+)");
        Assert.IsTrue(match.Success, $"Could not extract boardId from URL: {Page.Url}");
        return match.Groups[1].Value;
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

    private async Task<string> GetAccessTokenAsync()
    {
        var token = await Page.EvaluateAsync<string?>(
            """
            () => {
                for (let i = 0; i < window.localStorage.length; i++) {
                    const k = window.localStorage.key(i);
                    if (k && k.endsWith('-token')) return window.localStorage.getItem(k);
                }
                return null;
            }
            """
        );
        Assert.IsFalse(string.IsNullOrWhiteSpace(token), "Expected auth JWT in localStorage.");
        return token!;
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
