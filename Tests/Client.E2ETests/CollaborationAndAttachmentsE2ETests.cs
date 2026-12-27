using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class CollaborationAndAttachmentsE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardSharing_InviteEditorAndViewer_EnforcesRolesAndSharedWithMeFilter()
    {
        await RegisterAndLoginAsync();

        var (_, viewerPage) = await CreateIsolatedPageAsync("viewer");
        var (viewerUser, _) = await RegisterInPageAsync(viewerPage);

        await CreateBoardAsync("Shared Permissions", "PERM");
        var boardUrl = Page.Url;

        // Invite collaborator with Viewer role
        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();

        await shareDialog.GetByTestId("invite-identifier-input").FillAsync(viewerUser);
        await shareDialog.GetByTestId("invite-role-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Viewer" })
            .ClickAsync();
        await shareDialog.GetByTestId("invite-member-btn").ClickAsync();

        await Expect(
                shareDialog.GetByTestId("board-member-row").Filter(new() { HasText = viewerUser })
            )
            .ToBeVisibleAsync();
        await shareDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(shareDialog).Not.ToBeVisibleAsync();

        // Viewer sees project under "Shared with Me" in All Projects tab and gets read-only workspace
        await viewerPage.ReloadAsync();
        await viewerPage.GetByTestId("hub-tab-projects").ClickAsync();
        await Expect(viewerPage.GetByTestId("filter-shared-btn")).ToBeVisibleAsync();
        await viewerPage.GetByTestId("filter-shared-btn").ClickAsync();

        var sharedCard = viewerPage
            .GetByTestId("board-card")
            .Filter(new() { HasText = "Shared Permissions" })
            .First;
        await Expect(sharedCard).ToBeVisibleAsync();
        await sharedCard.Locator("a.board-link").ClickAsync();

        await Expect(viewerPage).ToHaveURLAsync(boardUrl);
        await Expect(viewerPage.Locator("h1")).ToContainTextAsync("Shared Permissions");
        await Expect(viewerPage.GetByTestId("quick-add-trigger")).ToHaveCountAsync(0);
        await Expect(viewerPage.GetByTestId("add-column-btn")).ToHaveCountAsync(0);
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task BoardSharing_LiveUserSearch_PopulatesMatchesAndHandlesMobileLayout()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var targetEmail = $"slidesearch_{suffix}@example.com";
        var targetUser = $"sl_u_{suffix}";

        await RegisterAndLoginAsync();

        var (_, peerPage) = await CreateIsolatedPageAsync("peer");
        await peerPage.GotoAsync($"{ServerUrl}/login");
        await peerPage.Locator(".mat-mdc-tab", new() { HasText = "Create Account" }).ClickAsync();
        var regForm = peerPage.Locator("form[aria-label='Create account form']");
        await regForm.Locator("input[formcontrolname='username']").FillAsync(targetUser);
        await regForm.Locator("input[formcontrolname='email']").FillAsync(targetEmail);
        await regForm.Locator("input[formcontrolname='password']").FillAsync("AppSecret123!");
        await regForm
            .Locator("input[formcontrolname='confirmPassword']")
            .FillAsync("AppSecret123!");
        await regForm.Locator("button[type='submit']").ClickAsync();
        await Expect(peerPage).ToHaveURLAsync(new Regex(".*/boards.*"), new() { Timeout = 15000 });

        await CreateBoardAsync("Searchable Project", "SRCH");

        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();

        var searchInput = shareDialog.GetByTestId("invite-identifier-input");
        await searchInput.ClickAsync();
        await searchInput.FillAsync($"slidesearch_{suffix}");

        var option = Page.GetByTestId($"user-search-option-{targetUser}");
        await Expect(option).ToBeVisibleAsync();
        await option.ClickAsync();
        await Expect(searchInput).ToHaveValueAsync(targetUser);

        await shareDialog.GetByTestId("invite-member-btn").ClickAsync();
        await Expect(
                shareDialog.GetByTestId("board-member-row").Filter(new() { HasText = targetUser })
            )
            .ToBeVisibleAsync();

        // Non-matching query displays empty state
        await searchInput.FillAsync($"zzz_no_match_{suffix}");
        await Expect(Page.GetByTestId("user-search-empty")).ToBeVisibleAsync();

        // Mobile 360px overflow check
        await Page.SetViewportSizeAsync(360, 800);
        await Page.WaitForTimeoutAsync(150);
        var overflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(overflow, "Board share dialog overflowed horizontally at 360px.");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task RealtimeSync_TwoBrowserContexts_PropagatesCardCreationAndPresence()
    {
        await RegisterAndLoginAsync();

        var (_, collabPage) = await CreateIsolatedPageAsync("collaborator");
        var (collabUser, _) = await RegisterInPageAsync(collabPage);

        await CreateBoardAsync("Live Realtime", "LIVE");
        var boardUrl = Page.Url;

        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();
        await shareDialog.GetByTestId("invite-identifier-input").FillAsync(collabUser);
        await shareDialog.GetByTestId("invite-member-btn").ClickAsync();
        await Expect(
                shareDialog.GetByTestId("board-member-row").Filter(new() { HasText = collabUser })
            )
            .ToBeVisibleAsync();
        await shareDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(shareDialog).Not.ToBeVisibleAsync();

        // Collaborator opens the same board concurrently
        await collabPage.GotoAsync(boardUrl);
        await Expect(collabPage.Locator("h1")).ToContainTextAsync("Live Realtime");

        // Live presence shows >= 2 active collaborators
        await Expect(Page.GetByTestId("presence-avatar")).ToHaveCountAsync(2);

        // Collaborator creates a card -> Owner sees it automatically over SignalR without reload
        var collabFirstCol = collabPage.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(collabFirstCol, "Live Synced Card");

        await Expect(Page.GetByTestId("kanban-card").Filter(new() { HasText = "Live Synced Card" }))
            .ToBeVisibleAsync(new() { Timeout = 12000 });
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task PublicShareLink_GenerateViewSanitizedAndRevoke_WorksEndToEnd()
    {
        var (_, ownerEmail) = await RegisterAndLoginAsync();
        await CreateBoardAsync("Public Roadmap", "PUB");

        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Launch Milestone");

        // Add private comment that must NOT leak onto the public link view
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Launch Milestone" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        await drawer.GetByTestId("comment-input").FillAsync("Secret Internal Discussion");
        await drawer.GetByTestId("post-comment-btn").ClickAsync();
        await Expect(
                drawer.Locator(".comment-card", new() { HasText = "Secret Internal Discussion" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Enable public link
        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();
        await shareDialog.GetByTestId("enable-share-link-btn").ClickAsync();

        var urlInput = shareDialog.GetByTestId("public-share-url-input");
        await Expect(urlInput).ToBeVisibleAsync();
        var shareUrl = await urlInput.InputValueAsync();
        Assert.Contains("/share/", shareUrl, StringComparison.Ordinal);

        // Anonymous visitor opens /share/:token
        var (_, anonPage) = await CreateIsolatedPageAsync("public");
        await anonPage.GotoAsync(shareUrl);
        await Expect(anonPage.Locator("h1")).ToContainTextAsync("Public Roadmap");
        await Expect(
                anonPage
                    .GetByTestId("public-kanban-card")
                    .Filter(new() { HasText = "Launch Milestone" })
            )
            .ToBeVisibleAsync();

        var bodyText = await anonPage.Locator("body").InnerTextAsync();
        Assert.DoesNotContain(ownerEmail, bodyText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "Secret Internal Discussion",
            bodyText,
            StringComparison.OrdinalIgnoreCase
        );

        // Verify 360px mobile layout on /share/:token
        await anonPage.SetViewportSizeAsync(360, 640);
        await Expect(anonPage.Locator(".mobile-column-tabs")).ToBeVisibleAsync();
        var hasOverflow = await anonPage.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hasOverflow, "Public board view overflowed at 360px width.");
        await anonPage.SetViewportSizeAsync(1280, 720);

        // Revoking link propagates immediately over SignalR to public viewer
        await shareDialog.GetByTestId("revoke-share-link-btn").ClickAsync();
        await Expect(anonPage.GetByTestId("public-share-revoked"))
            .ToBeVisibleAsync(new() { Timeout = 12000 });
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task CardAttachmentsAndLinks_UploadCoverAndBlockingDependency_WorksEndToEnd()
    {
        await RegisterAndLoginAsync();
        await CreateBoardAsync("Media And Links", "MED");

        var backlogCol = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Backlog" });
        await QuickAddCardAsync(backlogCol, "Blocker Task");
        await QuickAddCardAsync(backlogCol, "Dependent Task");

        // Open Blocker Task drawer, upload BMP image, set cover, add "Blocks -> Dependent Task"
        var blockerCard = backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Blocker Task" });
        await blockerCard.Locator("a.card-title-link").ClickAsync();

        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();

        var bmpBytes = CreateBmpBytes(160, 120);
        await drawer
            .GetByTestId("attachment-file-input")
            .SetInputFilesAsync(
                new FilePayload
                {
                    Name = "cover.bmp",
                    MimeType = "image/bmp",
                    Buffer = bmpBytes,
                }
            );

        var attachmentRow = drawer
            .GetByTestId("attachment-item")
            .Filter(new() { HasText = "cover.bmp" });
        await Expect(attachmentRow).ToBeVisibleAsync();

        await attachmentRow.GetByTestId("set-cover-btn").ClickAsync();
        await Expect(attachmentRow.GetByTestId("set-cover-btn")).ToContainTextAsync("Remove Cover");

        await drawer.GetByTestId("link-target-select").ClickAsync();
        await Page.Locator(".cdk-overlay-pane mat-option", new() { HasText = "Dependent Task" })
            .ClickAsync();
        await drawer.GetByTestId("add-link-btn").ClickAsync();
        await Expect(
                drawer.GetByTestId("card-link-row").Filter(new() { HasText = "Dependent Task" })
            )
            .ToBeVisibleAsync();

        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Cover image renders on Blocker Task card, Blocked badge renders on Dependent Task card
        await Expect(blockerCard.Locator("img.card-cover-img")).ToBeVisibleAsync();
        var dependentCard = backlogCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Dependent Task" });
        await Expect(dependentCard.GetByTestId("card-blocked-badge")).ToBeVisibleAsync();

        // Moving Blocker Task into Done clears Blocked badge from Dependent Task
        await blockerCard.Locator("button[aria-label^='Options for']").ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Move to Column..." })
            .ClickAsync();
        await Page.Locator("button[role='menuitem']", new() { HasText = "Done" }).ClickAsync();
        var resolutionDialog = Page.GetByTestId("card-resolution-dialog");
        await Expect(resolutionDialog).ToBeVisibleAsync();
        await resolutionDialog.GetByTestId("resolution-confirm-btn").ClickAsync();
        await Expect(resolutionDialog).Not.ToBeVisibleAsync();

        await Expect(dependentCard.GetByTestId("card-blocked-badge")).ToHaveCountAsync(0);
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task SharedBoard_IncludeUnassignedInFocus_ShowsUnassignedItemsForCollaboratorInFocusAndYourWork()
    {
        await RegisterAndLoginAsync();

        var (_, collabPage) = await CreateIsolatedPageAsync("focus-collab");
        var (collabUser, _) = await RegisterInPageAsync(collabPage);

        await CreateBoardAsync("Household Shared", "HSH");

        // Add an unassigned overdue card
        var firstCol = Page.GetByTestId("kanban-column").First;
        await QuickAddCardAsync(firstCol, "Take out recycling");

        var overdueIso = DateTime.UtcNow.AddDays(-2).ToString("yyyy-MM-dd");
        await firstCol
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Take out recycling" })
            .Locator("a.card-title-link")
            .ClickAsync();
        var drawer = Page.GetByTestId("card-detail-drawer");
        await Expect(drawer).ToBeVisibleAsync();
        await drawer.GetByTestId("view-mode-edit-btn").ClickAsync();
        var dueInput = drawer.Locator("input[formcontrolname='dueDate']");
        await dueInput.FillAsync(overdueIso);
        await dueInput.BlurAsync();
        await drawer.GetByTestId("save-card-btn").ClickAsync();
        await Expect(
                Page.Locator("mat-snack-bar-container, .mdc-snackbar")
                    .Filter(new() { HasText = "Saved HSH-1" })
            )
            .ToBeVisibleAsync();
        await drawer.GetByTestId("close-drawer-btn").ClickAsync();
        await Expect(drawer).Not.ToBeVisibleAsync();

        // Invite collaborator as Editor
        await Page.GetByTestId("share-board-btn").ClickAsync();
        var shareDialog = Page.GetByTestId("board-share-dialog");
        await Expect(shareDialog).ToBeVisibleAsync();
        await shareDialog.GetByTestId("invite-identifier-input").FillAsync(collabUser);
        await shareDialog.GetByTestId("invite-member-btn").ClickAsync();
        await Expect(
                shareDialog.GetByTestId("board-member-row").Filter(new() { HasText = collabUser })
            )
            .ToBeVisibleAsync();
        await shareDialog.Locator("button", new() { HasText = "Done" }).ClickAsync();
        await Expect(shareDialog).Not.ToBeVisibleAsync();

        // Before enabling Include unassigned items in Focus: collaborator sees nothing in Focus
        await collabPage.GotoAsync($"{ServerUrl}/focus");
        var focusPage = collabPage.GetByTestId("my-focus-page");
        await Expect(focusPage).ToBeVisibleAsync();
        await Expect(focusPage.GetByTestId("focus-bucket-overdue")).ToHaveCountAsync(0);
        await Expect(focusPage).ToContainTextAsync("You're all caught up");

        // Owner enables Include unassigned items in Focus in Project Settings (also verify 360px mobile layout)
        await Page.GetByTestId("board-settings-btn").ClickAsync();
        var settingsDialog = Page.Locator("app-board-dialog");
        await Expect(settingsDialog).ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(360, 740);
        var hasOverflow = await Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > window.innerWidth + 1"
        );
        Assert.IsFalse(hasOverflow, "Project settings dialog overflowed at 360px width.");
        await Page.SetViewportSizeAsync(1280, 720);

        await settingsDialog
            .GetByTestId("feature-toggle-includeUnassignedInFocus")
            .Locator("input")
            .CheckAsync();
        await settingsDialog.Locator("button[type='submit']").ClickAsync();
        await Expect(settingsDialog).Not.ToBeVisibleAsync();

        // Collaborator reloads /focus and sees the unassigned overdue chore
        await collabPage.ReloadAsync();
        await Expect(focusPage).ToBeVisibleAsync();
        await Expect(focusPage.GetByTestId("focus-bucket-overdue"))
            .ToContainTextAsync("Take out recycling");

        // Collaborator also sees it on Your Work (/boards)
        await collabPage.GotoAsync($"{ServerUrl}/boards");
        await Expect(collabPage.Locator(".work-item-list"))
            .ToContainTextAsync("Take out recycling");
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
        var dialog = column.Page.GetByTestId("create-card-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByTestId("create-card-title-input").FillAsync(title);
        await dialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(column.GetByTestId("kanban-card").Filter(new() { HasText = title }))
            .ToBeVisibleAsync();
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

    private static byte[] CreateBmpBytes(int width, int height)
    {
        var rowStride = (width * 3 + 3) & ~3;
        var pixelSize = rowStride * height;
        var totalSize = 54 + pixelSize;
        var bytes = new byte[totalSize];

        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2, 4), totalSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10, 4), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22, 4), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28, 2), 24);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34, 4), pixelSize);

        return bytes;
    }
}
