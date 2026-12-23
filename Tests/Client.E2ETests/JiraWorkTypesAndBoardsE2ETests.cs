using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class JiraWorkTypesAndBoardsE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task YourWorkHome_ProjectsDirectory_CollapsibleSidebar_AndMobile360px_StayCleanAndInBounds()
    {
        await RegisterAndLoginAsync();

        await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");
        await Expect(Page.GetByTestId("hub-tab-work")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("hub-tab-projects")).ToBeVisibleAsync();

        // Navigate via top nav bar to Projects directory (/projects)
        await Page.GetByTestId("nav-projects-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/projects$"));
        await Expect(Page.Locator("h1")).ToContainTextAsync("Projects");

        // Create a project and check ordinal column order: Backlog, To Do, In Progress, Done
        await CreateProjectAsync("Platform Core", "PLAT");
        var colTitles = await Page.GetByTestId("kanban-column")
            .Locator(".column-title")
            .AllTextContentsAsync();
        CollectionAssert.AreEqual(
            new[] { "Backlog", "To Do", "In Progress", "Done" },
            colTitles.Select(t => t.Trim()).ToArray()
        );

        // Collapse & expand desktop Left Project Sidebar
        var sidebar = Page.GetByTestId("project-sidebar");
        await Expect(sidebar).ToBeVisibleAsync();
        await Page.GetByTestId("toggle-project-sidebar-btn").ClickAsync();
        await Expect(Page.Locator(".jira-workspace-shell.sidebar-collapsed")).ToBeVisibleAsync();
        await Page.GetByTestId("toggle-project-sidebar-btn").ClickAsync();
        await Expect(Page.Locator(".jira-workspace-shell.sidebar-collapsed")).ToHaveCountAsync(0);

        // Verify 360px mobile layout: filter bar collapsed by default, toggles cleanly, sidebar drawer opens/closes, zero horizontal overflow
        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(150);

        await Expect(Page.Locator(".jira-filter-bar")).Not.ToBeVisibleAsync();
        await Page.GetByTestId("mobile-filter-toggle-btn").ClickAsync();
        await Expect(Page.Locator(".jira-filter-bar.mobile-filters-open")).ToBeVisibleAsync();
        await Page.GetByTestId("mobile-filter-close-btn").ClickAsync();
        await Expect(Page.Locator(".jira-filter-bar")).Not.ToBeVisibleAsync();

        await Page.GetByTestId("mobile-project-sidebar-btn").ClickAsync();
        await Expect(Page.Locator(".jira-workspace-shell.mobile-sidebar-open")).ToBeVisibleAsync();
        await Page.GetByTestId("mobile-sidebar-close-btn").ClickAsync();
        await Expect(Page.Locator(".jira-workspace-shell.mobile-sidebar-open")).ToHaveCountAsync(0);

        var workspaceOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(workspaceOverflow, "Project workspace overflowed at 360px mobile width.");

        // Return to Your Work home and check both tab fit and zero horizontal overflow
        await Page.Locator("a[aria-label='Back to boards']").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards$"));
        await Expect(Page.GetByTestId("recent-projects-strip")).ToBeVisibleAsync();

        var projectsTabBox = await Page.GetByTestId("hub-tab-projects").BoundingBoxAsync();
        Assert.IsNotNull(projectsTabBox);
        Assert.IsLessThanOrEqualTo(
            360.0f,
            projectsTabBox.X + projectsTabBox.Width,
            $"All Projects tab clipped at 360px ({projectsTabBox.X}..{projectsTabBox.X + projectsTabBox.Width})."
        );

        var hubOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hubOverflow, "Your Work home overflowed at 360px mobile width.");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task WorkItemTypes_EpicHierarchy_WorkflowStatusRules_AndSpecializedSubBoards_WorkEndToEnd()
    {
        await RegisterAndLoginAsync();
        await CreateProjectAsync("Jira Workflow Lab", "JWL");

        var backlogCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Backlog" });
        await QuickAddTypedCardAsync(backlogCol, "Epic", "Auth Overhaul");
        await QuickAddTypedCardAsync(backlogCol, "Story", "PKCE Flow");
        await QuickAddTypedCardAsync(backlogCol, "Bug", "Token Race");

        // Link PKCE Flow (Story) to Auth Overhaul (Epic) via Card Detail Drawer
        await backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "PKCE Flow" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.GetByTestId("drawer-parent-epic-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "JWL-1" })
            .ClickAsync();
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(drawer.GetByTestId("drawer-parent-epic-crumb")).ToContainTextAsync("JWL-1");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Card face displays colored Epic lozenge & Epic drawer lists child Story
        var storyCard = backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "PKCE Flow" });
        await Expect(storyCard.GetByTestId("card-epic-lozenge")).ToContainTextAsync("JWL-1");

        await backlogCol.Locator("article[data-card-key='JWL-1'] a.card-title-link").ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-child-items")).ToContainTextAsync("PKCE Flow");
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Configure custom Work Item Type "Incident" restricted to In Progress & Done
        await Page.GetByTestId("manage-work-types-btn").ClickAsync();
        var witDialog = Page.GetByTestId("work-item-types-dialog");
        await Expect(witDialog).ToBeVisibleAsync();
        await witDialog.GetByTestId("wit-new-btn").ClickAsync();
        await witDialog.GetByTestId("wit-name-input").FillAsync("Incident");
        await witDialog
            .Locator("[data-testid='wit-status-checkbox'][data-status-title='Backlog'] input")
            .UncheckAsync();
        await witDialog
            .Locator("[data-testid='wit-status-checkbox'][data-status-title='To Do'] input")
            .UncheckAsync();
        await witDialog.GetByTestId("wit-save-btn").ClickAsync();
        await Expect(witDialog.GetByTestId("wit-row").Filter(new() { HasText = "Incident" }))
            .ToBeVisibleAsync();
        await witDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(witDialog).Not.ToBeVisibleAsync();

        // Verify selecting Incident restricts allowed columns (Backlog is excluded)
        await backlogCol.GetByTestId("quick-add-trigger").ClickAsync();
        var dialog = Page.GetByTestId("create-card-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByTestId("create-card-type-select").ClickAsync();
        var incidentOption = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = "Incident" }
        ).First;
        await Expect(incidentOption).ToBeVisibleAsync();
        await incidentOption.ClickAsync();

        await dialog.GetByTestId("create-card-column-select").ClickAsync();
        var overlayOptions = Page.Locator(".cdk-overlay-pane mat-option");
        await Expect(overlayOptions.First).ToBeVisibleAsync();
        var allowedColTitles = await overlayOptions.AllInnerTextsAsync();
        Assert.IsFalse(
            allowedColTitles.Any(t => t.Contains("Backlog", StringComparison.OrdinalIgnoreCase)),
            "Backlog must not be selectable for Incident under workflow status rules."
        );
        await Page.Keyboard.PressAsync("Escape");
        await Expect(overlayOptions).ToHaveCountAsync(0);
        await dialog.GetByTestId("create-card-cancel-btn").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();

        var inProgressCol = Page.GetByTestId("kanban-column")
            .Filter(new() { HasText = "In Progress" });
        await QuickAddTypedCardAsync(inProgressCol, "Incident", "Edge Cache Stampede");

        // Create second specialized board "Bug Triage" scoped to Bugs & custom column mappings
        await Page.GetByTestId("create-sub-board-btn").ClickAsync();
        var boardBuilder = Page.GetByTestId("project-board-dialog");
        await Expect(boardBuilder).ToBeVisibleAsync();
        await boardBuilder.GetByTestId("sub-board-name-input").FillAsync("Bug Triage");
        await boardBuilder
            .Locator("[data-testid='sub-board-type-chip'][data-type-name='Bug']")
            .ClickAsync();

        // Remove To Do column and rename Backlog -> Intake mapping both Backlog & To Do
        var builderRows = boardBuilder.GetByTestId("sub-board-column-row");
        await builderRows.Nth(0).GetByTestId("sub-board-col-title-input").FillAsync("Intake");
        await builderRows
            .Nth(0)
            .Locator("[data-testid='sub-board-col-status-toggle'][data-status-title='To Do'] input")
            .CheckAsync();
        await builderRows.Nth(1).GetByTestId("sub-board-remove-col-btn").ClickAsync();
        await boardBuilder.GetByTestId("sub-board-save-btn").ClickAsync();
        await Expect(boardBuilder).Not.ToBeVisibleAsync();

        // Active board switches to Bug Triage: shows only Token Race (Bug) under Intake, Done, In Progress
        await Expect(Page.Locator("h1")).ToContainTextAsync("Bug Triage");
        await Expect(Page.GetByTestId("kanban-column")).ToHaveCountAsync(3);
        await Expect(Page.GetByTestId("kanban-card")).ToHaveCountAsync(1);
        await Expect(Page.GetByTestId("kanban-card")).ToContainTextAsync("Token Race");

        // Switch back to Main Board in left sidebar -> all 4 work items remain visible
        await Page.GetByTestId("sub-board-nav-item")
            .Filter(new() { HasText = "Main Board" })
            .ClickAsync();
        await Expect(Page.Locator("h1")).ToContainTextAsync("Jira Workflow Lab");
        await Expect(Page.GetByTestId("kanban-column")).ToHaveCountAsync(4);
        await Expect(Page.GetByTestId("kanban-card")).ToHaveCountAsync(4);
    }

    private async Task CreateProjectAsync(string title, string keyPrefix)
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

    private async Task QuickAddTypedCardAsync(ILocator column, string workTypeName, string title)
    {
        await column.GetByTestId("quick-add-trigger").ClickAsync();
        var dialog = Page.GetByTestId("create-card-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        var typeSelect = dialog.GetByTestId("create-card-type-select");
        await typeSelect.ClickAsync();
        var option = Page.Locator(
            ".cdk-overlay-pane mat-option",
            new() { HasText = workTypeName }
        ).First;
        await Expect(option).ToBeVisibleAsync();
        await option.ClickAsync();
        await Expect(Page.Locator(".cdk-overlay-pane mat-option")).ToHaveCountAsync(0);
        await dialog.GetByTestId("create-card-title-input").FillAsync(title);
        await dialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(column.GetByTestId("kanban-card").Filter(new() { HasText = title }))
            .ToBeVisibleAsync();
    }
}
