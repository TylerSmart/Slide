using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.Client.E2ETests;

[TestClass]
public sealed class VisualGeometryAndReadOnlyDefaultE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task VisualGeometry_ReadOnlyDrawerDefault_LightDarkAndMobile_WorkCleanly()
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

        await Page.SetViewportSizeAsync(1280, 800);
        await RegisterAndLoginAsync();

        // Explicit Light theme for desktop audit
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Light" }).ClickAsync();

        // 1. /boards & /projects
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("hub-1280-light");

        await Page.GotoAsync($"{ServerUrl}/projects");
        await Expect(Page).ToHaveURLAsync(new Regex(".*/projects"));
        await ExpectNoHorizontalOverflowAsync();

        // 2. /focus
        await Page.GotoAsync($"{ServerUrl}/focus");
        await Expect(Page).ToHaveURLAsync(new Regex(".*/focus"));
        await Expect(Page.GetByTestId("my-focus-page")).ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("focus-1280-light");

        // 3. Create project board with Timeline enabled & add a card
        await Page.GotoAsync($"{ServerUrl}/boards");
        await CreateBoardAsync("QA Visual Audit", "QVA");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await firstCol.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog
            .GetByTestId("create-card-title-input")
            .FillAsync("Verify Read-Only Default");
        await createDialog.GetByTestId("create-card-priority-select").ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "High" }).ClickAsync();
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        // 4. CRITICAL CONSTRAINT: Card Detail Drawer opens in Read-Only View Mode by default
        var card = firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Verify Read-Only Default" });
        await Expect(card).ToBeVisibleAsync();
        await card.Locator("a.card-title-link").ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
        await Expect(drawer.Locator("form.card-details-form")).ToHaveCountAsync(0);
        await CaptureAsync("drawer-readonly-1280-light");

        // Clicking Edit details switches to Edit Mode
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await Expect(drawer.Locator("form.card-details-form")).ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // 5. Audit Board views at 1280x800 Light
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("board-kanban-1280-light");

        await Page.GetByTestId("view-mode-list").ClickAsync();
        await Expect(Page.GetByTestId("board-list-view")).ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();

        // Verify lightweight click-to-edit inline select opens dropdown cleanly
        var row = Page.GetByTestId("list-view-row")
            .Filter(new() { HasText = "Verify Read-Only Default" });
        await row.GetByTestId("list-priority-select").ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option").First).ToBeVisibleAsync();
        await CaptureAsync("board-list-1280-light");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);

        if (await Page.GetByTestId("view-mode-tree").IsVisibleAsync())
        {
            await Page.GetByTestId("view-mode-tree").ClickAsync();
            await Expect(Page.GetByTestId("board-hierarchy-view")).ToBeVisibleAsync();
            await ExpectNoHorizontalOverflowAsync();
        }

        if (await Page.GetByTestId("view-mode-calendar").IsVisibleAsync())
        {
            await Page.GetByTestId("view-mode-calendar").ClickAsync();
            await Expect(Page.GetByTestId("board-calendar-view")).ToBeVisibleAsync();
            await ExpectNoHorizontalOverflowAsync();
        }

        if (await Page.GetByTestId("view-mode-timeline").IsVisibleAsync())
        {
            await Page.GetByTestId("view-mode-timeline").ClickAsync();
            await Expect(Page.GetByTestId("timeline-view")).ToBeVisibleAsync();
            await ExpectNoHorizontalOverflowAsync();
            await CaptureAsync("board-timeline-1280-light");
        }

        if (await Page.GetByTestId("view-mode-analytics").IsVisibleAsync())
        {
            await Page.GetByTestId("view-mode-analytics").ClickAsync();
            await Expect(Page.GetByTestId("board-analytics-view")).ToBeVisibleAsync();
            await ExpectNoHorizontalOverflowAsync();
        }

        await Page.GetByTestId("view-mode-board").ClickAsync();

        // 6. Verify Import/Export dialog exposes .slide.zip export & Automations dialog opens cleanly
        await Page.GetByTestId("board-portability-btn").ClickAsync();
        await Expect(Page.GetByTestId("export-zip-btn")).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.GetByTestId("export-zip-btn")).Not.ToBeVisibleAsync();

        await Page.GetByTestId("board-automations-btn").ClickAsync();
        await Expect(Page.Locator("app-board-automation-dialog")).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("app-board-automation-dialog")).Not.ToBeVisibleAsync();

        // 7. Dark Theme at 1280x800
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Dark" }).ClickAsync();
        await ExpectNoHorizontalOverflowAsync();
        await AssertCircularAvatarsCenteredAsync();
        await CaptureAsync("board-kanban-1280-dark");

        // 8. Mobile 360x800 Dark Theme (let sidebar transition settle)
        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(350);
        await ExpectNoHorizontalOverflowAsync();
        await Page.GetByTestId("mobile-filter-toggle-btn").ClickAsync();
        await Expect(Page.GetByTestId("mobile-filter-close-btn")).ToBeVisibleAsync();
        await Expect(Page.Locator(".assignee-filter-avatar").First).ToBeVisibleAsync();
        await AssertCircularAvatarsCenteredAsync();
        await Page.GetByTestId("mobile-filter-close-btn").ClickAsync();
        await CaptureAsync("board-kanban-360-dark");

        await card.Locator("a.card-title-link").ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
        await Expect(drawer.Locator("form.card-details-form")).ToHaveCountAsync(0);
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("drawer-readonly-360-dark");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        await Page.GotoAsync($"{ServerUrl}/boards");
        await ExpectNoHorizontalOverflowAsync();
        await CaptureAsync("hub-360-dark");

        Assert.IsEmpty(
            consoleErrors,
            $"Unexpected console errors:\n{string.Join("\n", consoleErrors)}"
        );
        Assert.IsEmpty(
            serverErrors,
            $"Unexpected 5xx responses:\n{string.Join("\n", serverErrors)}"
        );
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task WorkItemList_RowsHaveFlatGeometryAndCleanDividers_DesktopMobileLightDark()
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

        async Task AssertWorkItemListGeometryAsync(string contextLabel)
        {
            var issues = await Page.EvaluateAsync<string[]>(
                """
                () => {
                    const errs = [];
                    const lists = Array.from(document.querySelectorAll('.work-item-list'));
                    if (lists.length === 0) {
                        errs.push('Expected at least one .work-item-list on /boards.');
                        return errs;
                    }

                    for (const [listIdx, list] of lists.entries()) {
                        const listStyle = getComputedStyle(list);
                        const listRect = list.getBoundingClientRect();
                        if (listStyle.overflow !== 'hidden') {
                            errs.push(`List[${listIdx}] overflow=${listStyle.overflow}, expected hidden`);
                        }
                        if (parseFloat(listStyle.borderTopLeftRadius) < 10) {
                            errs.push(`List[${listIdx}] borderTopLeftRadius=${listStyle.borderTopLeftRadius}, expected >= 10px`);
                        }

                        const rows = Array.from(list.querySelectorAll('.work-item-row'));
                        if (rows.length === 0) {
                            errs.push(`List[${listIdx}] has no .work-item-row elements`);
                        }
                        for (const [rowIdx, row] of rows.entries()) {
                            const rs = getComputedStyle(row);
                            const corners = [
                                rs.borderTopLeftRadius,
                                rs.borderTopRightRadius,
                                rs.borderBottomLeftRadius,
                                rs.borderBottomRightRadius,
                            ];
                            if (corners.some((c) => c !== '0px')) {
                                errs.push(`List[${listIdx}] row[${rowIdx}] has non-zero border-radius: ${corners.join(', ')}`);
                            }
                            if (rs.borderBottomWidth !== '0px') {
                                errs.push(`List[${listIdx}] row[${rowIdx}] borderBottomWidth=${rs.borderBottomWidth}, expected 0px`);
                            }
                        }

                        const dividers = Array.from(list.querySelectorAll('mat-divider.work-item-divider'));
                        const expectedDividers = Math.max(0, rows.length - 1);
                        if (dividers.length !== expectedDividers) {
                            errs.push(`List[${listIdx}] dividers=${dividers.length}, expected ${expectedDividers}`);
                        }
                        for (const [divIdx, div] of dividers.entries()) {
                            const dr = div.getBoundingClientRect();
                            if (dr.height < 0.5 || dr.height > 2) {
                                errs.push(`List[${listIdx}] divider[${divIdx}] height=${dr.height.toFixed(2)}, expected [0.5, 2]`);
                            }
                            if (dr.width < listRect.width - 6) {
                                errs.push(`List[${listIdx}] divider[${divIdx}] width=${dr.width.toFixed(2)} < listRect.width-6 (${(listRect.width - 6).toFixed(2)})`);
                            }
                        }
                    }

                    return errs;
                }
                """
            );
            Assert.IsEmpty(
                issues,
                $"Work item list geometry issues ({contextLabel}):\n{string.Join("\n", issues)}"
            );
        }

        async Task QuickAddAsync(ILocator column, string title)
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

        await Page.SetViewportSizeAsync(1440, 900);
        await RegisterAndLoginAsync();

        await CreateBoardAsync("Household Chores", "CHORE");
        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddAsync(firstCol, "Dust");
        await QuickAddAsync(firstCol, "Vacuum the Rug");

        await Page.GotoAsync($"{ServerUrl}/boards");
        var workList = Page.Locator(".work-item-list").First;
        await Expect(workList).ToBeVisibleAsync();
        await Expect(workList.Locator(".work-item-row")).ToHaveCountAsync(2);

        // 1. Desktop 1440x900 Dark theme
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Dark" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Menu)).Not.ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();
        await AssertWorkItemListGeometryAsync("1440x900 Dark");
        await CaptureAsync("work-item-list-1440-dark");

        // 2. Desktop 1440x900 Light theme
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Light" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Menu)).Not.ToBeVisibleAsync();
        await ExpectNoHorizontalOverflowAsync();
        await AssertWorkItemListGeometryAsync("1440x900 Light");
        await CaptureAsync("work-item-list-1440-light");

        // 3. Mobile 360x800 Dark theme
        await Page.Locator("button[aria-label^='Theme:']").ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Dark" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Menu)).Not.ToBeVisibleAsync();
        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(200);
        await ExpectNoHorizontalOverflowAsync();
        await AssertWorkItemListGeometryAsync("360x800 Dark");
        await CaptureAsync("work-item-list-360-dark");

        Assert.IsEmpty(
            consoleErrors,
            $"Unexpected console errors:\n{string.Join("\n", consoleErrors)}"
        );
        Assert.IsEmpty(
            serverErrors,
            $"Unexpected 5xx responses:\n{string.Join("\n", serverErrors)}"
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

    private async Task ExpectNoHorizontalOverflowAsync()
    {
        var overflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(
            overflow,
            $"Horizontal overflow detected at viewport {Page.ViewportSize?.Width}x{Page.ViewportSize?.Height} on {Page.Url}"
        );
    }

    private async Task AssertCircularAvatarsCenteredAsync()
    {
        var issues = await Page.EvaluateAsync<string[]>(
            """
            () => {
                const errs = [];
                const avatars = Array.from(document.querySelectorAll('.assignee-filter-avatar'));
                if (avatars.length === 0) {
                    errs.push('Expected at least one .assignee-filter-avatar element on the board toolbar.');
                    return errs;
                }
                for (const btn of avatars) {
                    const rect = btn.getBoundingClientRect();
                    if (Math.abs(rect.width - rect.height) > 0.5 || rect.width < 28) {
                        errs.push(`Avatar button not 1:1 circle: ${rect.width.toFixed(2)}x${rect.height.toFixed(2)}`);
                    }
                    const child = btn.querySelector('.avatar-initials');
                    if (!child) {
                        errs.push('Missing .avatar-initials wrapper inside .assignee-filter-avatar.');
                        continue;
                    }
                    const cr = child.getBoundingClientRect();
                    const dx = Math.abs((cr.left + cr.width / 2) - (rect.left + rect.width / 2));
                    const dy = Math.abs((cr.top + cr.height / 2) - (rect.top + rect.height / 2));
                    if (dx > 1.0 || dy > 1.0) {
                        errs.push(`Avatar initials off-center: dx=${dx.toFixed(2)} dy=${dy.toFixed(2)}`);
                    }
                }
                return errs;
            }
            """
        );
        Assert.IsEmpty(
            issues,
            $"Avatar circle geometry issues at {Page.ViewportSize?.Width}x{Page.ViewportSize?.Height}:\n{string.Join("\n", issues)}"
        );
    }
}
