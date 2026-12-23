using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class KanbanBoardE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardsHub_CreateFolderStarAndOpenBoard_WorksEndToEnd()
    {
        await RegisterAndLoginAsync();
        await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");

        // Create a folder via More menu
        await Page.GetByTestId("hub-more-menu-btn").ClickAsync();
        await Page.GetByTestId("new-folder-btn").ClickAsync();
        var folderDialog = Page.Locator("app-folder-dialog");
        await Expect(folderDialog).ToBeVisibleAsync();
        await folderDialog.Locator("input[formcontrolname='name']").FillAsync("Personal Ops");
        await folderDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(folderDialog).Not.ToBeVisibleAsync();

        var folderSection = Page.GetByTestId("folder-section")
            .Filter(new() { HasText = "Personal Ops" });
        await Expect(folderSection).ToBeVisibleAsync();

        // Create a project inside the folder
        await folderSection.GetByTestId("folder-add-project-btn").ClickAsync();
        var boardDialog = Page.Locator("app-board-dialog");
        await Expect(boardDialog).ToBeVisibleAsync();
        await boardDialog.Locator("input[formcontrolname='title']").FillAsync("Home Lab");
        await boardDialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("HLAB");
        await boardDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(boardDialog).Not.ToBeVisibleAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        await Expect(Page.Locator("h1")).ToContainTextAsync("Home Lab");

        // Return to hub and star the board
        await Page.Locator("a[aria-label='Back to boards']").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards$"));

        var boardCard = Page.GetByTestId("board-card").Filter(new() { HasText = "Home Lab" }).First;
        await boardCard.GetByTestId("star-board-btn").ClickAsync();

        await Expect(Page.Locator("h2", new() { HasText = "Starred Projects" })).ToBeVisibleAsync();
        await Page.ReloadAsync();
        await Expect(Page.Locator("h2", new() { HasText = "Starred Projects" })).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("board-card").Filter(new() { HasText = "Home Lab" }).First)
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardWorkspace_CreateMoveCardsEnforceWipAndUndoArchive_WorksEndToEnd()
    {
        await RegisterAndLoginAsync();

        await CreateBoardAsync("Flow Test", "FLW");

        // Configure strict WIP limit = 1 on "In Progress" column
        var inProgressCol = Page.GetByTestId("kanban-column")
            .Filter(new() { HasText = "In Progress" });
        await inProgressCol
            .Locator("button[aria-label='Options for column In Progress']")
            .ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Edit Column" })
            .ClickAsync();

        var colDialog = Page.Locator("app-column-dialog");
        await Expect(colDialog).ToBeVisibleAsync();
        await colDialog.Locator("input[formcontrolname='wipLimit']").FillAsync("1");
        await colDialog
            .Locator("[data-testid='enforce-wip-toggle'] button[role='switch']")
            .ClickAsync();
        await colDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(colDialog).Not.ToBeVisibleAsync();

        // Create two cards in Backlog
        var backlogCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Backlog" });
        await QuickAddCardAsync(backlogCol, "Task Alpha");
        await QuickAddCardAsync(backlogCol, "Task Beta");

        // Move Task Alpha into In Progress (succeeds)
        var alphaCard = backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Task Alpha" });
        await MoveCardViaMenuAsync(alphaCard, "In Progress");
        await Expect(
                inProgressCol.GetByTestId("kanban-card").Filter(new() { HasText = "Task Alpha" })
            )
            .ToBeVisibleAsync();

        // Attempt to move Task Beta into full strict WIP column (blocked -> toast error)
        var betaCard = backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Task Beta" });
        await MoveCardViaMenuAsync(betaCard, "In Progress");
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "WIP limit" })
            )
            .ToBeVisibleAsync();
        await Expect(backlogCol.GetByTestId("kanban-card").Filter(new() { HasText = "Task Beta" }))
            .ToBeVisibleAsync();

        // Archive Task Beta and click Undo toast to restore it
        await betaCard.Locator("button[aria-label^='Options for']").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Archive Card" })
            .ClickAsync();
        await Expect(backlogCol.GetByTestId("kanban-card").Filter(new() { HasText = "Task Beta" }))
            .ToHaveCountAsync(0);

        var undoSnackbar = Page.Locator("mat-snack-bar-container, .mdc-snackbar")
            .Filter(new() { HasText = "Archived FLW-2" });
        await Expect(undoSnackbar).ToBeVisibleAsync();
        await undoSnackbar.Locator("button", new() { HasText = "Undo" }).ClickAsync();

        await Expect(backlogCol.GetByTestId("kanban-card").Filter(new() { HasText = "Task Beta" }))
            .ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CardDrawer_PermalinkEditChecklistsCommentsAndActivity_Persists()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Drawer Test", "DRW");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Verify Drawer");

        var cardLink = firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Verify Drawer" })
            .Locator("a.card-title-link");
        await cardLink.ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+/cards/DRW-1$"));
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();

        // Read-only view is the default when opening an editable work item
        await Expect(drawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("drawer-status-pill")).ToBeVisibleAsync();
        await Expect(drawer.Locator("form.card-details-form")).ToHaveCountAsync(0);
        await Expect(drawer.GetByTestId("toggle-card-edit-mode-btn")).ToBeVisibleAsync();

        // Enter edit mode and update title, priority, description
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.Locator("input[formcontrolname='title']").FillAsync("Verify Drawer Updated");
        var descriptionSection = drawer.GetByTestId("description-section");
        await descriptionSection.GetByTestId("md-mode-markdown").ClickAsync();
        await descriptionSection
            .GetByTestId("description-input")
            .FillAsync("## Checklist\nShip **Slide**");
        await drawer.Locator("mat-select[formcontrolname='priority']").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "High" }).ClickAsync();
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("h1, a.card-title-link")
                    .Filter(new() { HasText = "Verify Drawer Updated" })
                    .First
            )
            .ToBeVisibleAsync();

        // Add checklist and toggle item
        await drawer.GetByTestId("add-checklist-input").FillAsync("QA");
        await drawer.GetByTestId("add-checklist-btn").ClickAsync();
        var checklistBox = drawer.Locator(".checklist-box", new() { HasText = "QA" });
        await Expect(checklistBox).ToBeVisibleAsync();

        await checklistBox.Locator("input").FillAsync("Run Playwright");
        await checklistBox.Locator("button", new() { HasText = "Add Item" }).ClickAsync();
        await checklistBox.Locator("mat-checkbox input").ClickAsync();

        // Post comment
        await drawer.GetByTestId("comment-input").FillAsync("Ready to merge!");
        await drawer.GetByTestId("post-comment-btn").ClickAsync();
        await Expect(drawer.Locator(".comment-card", new() { HasText = "Ready to merge!" }))
            .ToBeVisibleAsync();

        // Reload permalink URL and confirm read-only default & full persistence
        await Page.ReloadAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
        await Expect(drawer.Locator(".card-view-title")).ToHaveTextAsync("Verify Drawer Updated");
        await Expect(drawer.Locator("form.card-details-form")).ToHaveCountAsync(0);
        await Expect(drawer.Locator(".checklist-box", new() { HasText = "QA (1/1)" }))
            .ToBeVisibleAsync();
        await Expect(drawer.Locator(".comment-card", new() { HasText = "Ready to merge!" }))
            .ToBeVisibleAsync();
        await Expect(drawer.Locator(".activity-list")).ToContainTextAsync("Created DRW-1");

        // Toggle into edit mode and back to read-only view
        await drawer.GetByTestId("toggle-card-edit-mode-btn").ClickAsync();
        await Expect(drawer.Locator("input[formcontrolname='title']"))
            .ToHaveValueAsync("Verify Drawer Updated");
        await drawer.GetByTestId("toggle-card-edit-mode-btn").ClickAsync();
        await Expect(drawer.GetByTestId("card-view-mode")).ToBeVisibleAsync();
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardWorkspace_DynamicSwimlanesDensityAndMobile360pxPager_WorksCleanly()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Responsive Board", "RSP");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Mobile Card");

        // Add custom swimlane via board options menu and verify swimlane matrix
        await Page.GetByTestId("board-more-menu-btn").ClickAsync();
        await Page.GetByTestId("swimlanes-menu-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Add Swimlane" })
            .ClickAsync();
        var laneDialog = Page.Locator("app-swimlane-dialog");
        await Expect(laneDialog).ToBeVisibleAsync();
        await laneDialog.Locator("input[formcontrolname='title']").FillAsync("Platform");
        await laneDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(laneDialog).Not.ToBeVisibleAsync();

        await Expect(Page.GetByTestId("swimlane-row").Filter(new() { HasText = "Platform" }))
            .ToBeVisibleAsync();
        await Expect(Page.GetByTestId("swimlane-row").Filter(new() { HasText = "General" }))
            .ToBeVisibleAsync();

        // Dynamic grouping by Priority + Compact density
        await Page.GetByTestId("group-by-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Priority" }).ClickAsync();
        await Expect(Page.GetByTestId("swimlane-row").Filter(new() { HasText = "Urgent Priority" }))
            .ToBeVisibleAsync();

        await Page.GetByTestId("board-more-menu-btn").ClickAsync();
        await Page.GetByTestId("density-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Compact" }).ClickAsync();

        // Switch back to None for mobile 360px column pager check
        await Page.GetByTestId("group-by-btn").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "None (Columns only)" })
            .ClickAsync();

        await Page.SetViewportSizeAsync(360, 640);
        await Page.WaitForTimeoutAsync(150);

        var tabs = Page.Locator(".mobile-column-tabs");
        await Expect(tabs).ToBeVisibleAsync();
        await tabs.Locator("button.mobile-column-tab", new() { HasText = "Done" }).ClickAsync();
        await Expect(Page.GetByTestId("kanban-column").Filter(new() { HasText = "Done" }).First)
            .ToBeVisibleAsync();

        var workspaceOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(workspaceOverflow, "Board workspace overflowed at 360px mobile width.");

        // Check Boards Hub at 360px too
        await Page.Locator("a[aria-label='Back to boards']").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards$"));
        await Expect(Page.GetByTestId("board-card").First).ToBeVisibleAsync();
        var hubOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hubOverflow, "Boards hub overflowed at 360px mobile width.");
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

    private async Task MoveCardViaMenuAsync(ILocator card, string targetColumnTitle)
    {
        await card.Locator("button[aria-label^='Options for']").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Move to Column..." })
            .ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = targetColumnTitle })
            .ClickAsync();
    }
}
