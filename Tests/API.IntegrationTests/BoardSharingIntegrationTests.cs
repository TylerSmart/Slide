using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardSharingIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _editorClient = null!;
    private HttpClient _viewerClient = null!;
    private HttpClient _anonClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _editorClient = _factory.CreateClient();
        _viewerClient = _factory.CreateClient();
        _anonClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _editorClient.Dispose();
        _viewerClient.Dispose();
        _anonClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task MemberSharing_RolesLastOwnerInvariantAndMemberRemovalCleanup_WorkEndToEnd()
    {
        var owner = await RegisterAndAuthenticateAsync(_ownerClient, "owner@example.com", "owner1");
        var editor = await RegisterAndAuthenticateAsync(
            _editorClient,
            "editor@example.com",
            "editor1"
        );
        var viewer = await RegisterAndAuthenticateAsync(
            _viewerClient,
            "viewer@example.com",
            "viewer1"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Team Roadmap", KeyPrefix: "TEAM")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlogCol = board.Columns[0];

        // Invite editor by username, viewer by email
        var addEditorResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("editor1", BoardRole.Editor)
        );
        Assert.AreEqual(HttpStatusCode.Created, addEditorResp.StatusCode);

        var addViewerResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("viewer@example.com", BoardRole.Viewer)
        );
        Assert.AreEqual(HttpStatusCode.Created, addViewerResp.StatusCode);

        // Owner sees emails; non-owners get Email = null
        var ownerMembers = await _ownerClient.GetFromJsonAsync<List<BoardMemberDetailDto>>(
            $"/api/boards/{board.Id}/sharing/members"
        );
        Assert.IsNotNull(ownerMembers);
        Assert.HasCount(3, ownerMembers);
        Assert.IsTrue(ownerMembers.All(m => !string.IsNullOrEmpty(m.Email)));

        var editorMembers = await _editorClient.GetFromJsonAsync<List<BoardMemberDetailDto>>(
            $"/api/boards/{board.Id}/sharing/members"
        );
        Assert.IsNotNull(editorMembers);
        Assert.IsTrue(editorMembers.All(m => m.Email is null));

        // SharedWithMe flag & MemberCount
        var editorBoards = await _editorClient.GetFromJsonAsync<List<BoardSummaryDto>>(
            "/api/boards"
        );
        Assert.IsNotNull(editorBoards);
        Assert.HasCount(1, editorBoards);
        Assert.IsTrue(editorBoards[0].IsSharedWithMe);
        Assert.AreEqual(3, editorBoards[0].MemberCount);

        var ownerBoards = await _ownerClient.GetFromJsonAsync<List<BoardSummaryDto>>("/api/boards");
        Assert.IsNotNull(ownerBoards);
        Assert.IsFalse(ownerBoards[0].IsSharedWithMe);
        Assert.AreEqual(3, ownerBoards[0].MemberCount);

        // Viewer cannot create cards or add members
        var viewerCreateCard = await _viewerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Forbidden Card")
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, viewerCreateCard.StatusCode);

        // Editor creates card assigned to self + checklist item assigned to self
        var cardResp = await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Assigned Work", AssigneeIds: [editor.Id])
        );
        Assert.AreEqual(HttpStatusCode.Created, cardResp.StatusCode);
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        var clResp = await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists",
            new CreateChecklistRequest("Deploy")
        );
        var checklist = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);

        await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Run check", AssigneeId: editor.Id)
        );

        // Last-owner invariant: cannot demote or remove last owner
        var demoteOwnerResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members/{owner.Id}",
            new UpdateBoardMemberRoleRequest(BoardRole.Editor)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, demoteOwnerResp.StatusCode);

        var removeLastOwnerResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/sharing/members/{owner.Id}"
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, removeLastOwnerResp.StatusCode);

        // Removing editor cleans up CardAssignee and CardChecklistItem.AssigneeId
        var removeEditorResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/sharing/members/{editor.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, removeEditorResp.StatusCode);

        var updatedCard = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(updatedCard);
        Assert.IsEmpty(updatedCard.Assignees);
        Assert.IsNull(updatedCard.Checklists[0].Items[0].AssigneeId);

        // Viewer self-leave succeeds
        var viewerLeaveResp = await _viewerClient.DeleteAsync(
            $"/api/boards/{board.Id}/sharing/members/{viewer.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, viewerLeaveResp.StatusCode);
    }

    [TestMethod]
    public async Task PublicShareLink_CreateSanitizedReadRotateAndRevoke_WorksSafely()
    {
        var owner = await RegisterAndAuthenticateAsync(
            _ownerClient,
            "shareowner@example.com",
            "shareowner"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Public Roadmap", KeyPrefix: "PUB")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlogCol = board.Columns[0];

        var cardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Launch v1", AssigneeIds: [owner.Id])
        );
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/comments",
            new CreateCommentRequest("Private internal note")
        );

        // Initially no share link exists
        var initialGet = await _ownerClient.GetAsync($"/api/boards/{board.Id}/sharing/link");
        Assert.AreEqual(HttpStatusCode.NoContent, initialGet.StatusCode);

        // Enable public share link
        var upsertResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/link",
            new UpsertBoardShareLinkRequest(IsActive: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, upsertResp.StatusCode);
        var shareLink = await upsertResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(shareLink);
        Assert.IsTrue(shareLink.IsActive);

        // Anonymous GET returns sanitized DTO without private emails/comments/user IDs
        var publicJsonResp = await _anonClient.GetAsync($"/api/share/{shareLink.Token}");
        Assert.AreEqual(HttpStatusCode.OK, publicJsonResp.StatusCode);
        var rawJson = await publicJsonResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain(
            "shareowner@example.com",
            rawJson,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.DoesNotContain("Private internal note", rawJson, StringComparison.Ordinal);
        Assert.DoesNotContain(owner.Id.ToString(), rawJson, StringComparison.OrdinalIgnoreCase);

        var publicBoard = await _anonClient.GetFromJsonAsync<PublicBoardDto>(
            $"/api/share/{shareLink.Token}"
        );
        Assert.IsNotNull(publicBoard);
        Assert.AreEqual("Public Roadmap", publicBoard.Title);
        Assert.HasCount(1, publicBoard.Cards);
        CollectionAssert.Contains(publicBoard.Cards[0].AssigneeUsernames.ToList(), "shareowner");

        // Rotate invalidates old token and activates new token
        var rotateResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/sharing/link/rotate",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, rotateResp.StatusCode);
        var rotated = await rotateResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(rotated);
        Assert.AreNotEqual(shareLink.Token, rotated.Token);

        var oldResp = await _anonClient.GetAsync($"/api/share/{shareLink.Token}");
        Assert.AreEqual(HttpStatusCode.NotFound, oldResp.StatusCode);

        var newResp = await _anonClient.GetAsync($"/api/share/{rotated.Token}");
        Assert.AreEqual(HttpStatusCode.OK, newResp.StatusCode);

        // Revoke disables active link
        var revokeResp = await _ownerClient.DeleteAsync($"/api/boards/{board.Id}/sharing/link");
        Assert.AreEqual(HttpStatusCode.NoContent, revokeResp.StatusCode);

        var revokedGet = await _anonClient.GetAsync($"/api/share/{rotated.Token}");
        Assert.AreEqual(HttpStatusCode.NotFound, revokedGet.StatusCode);
    }

    [TestMethod]
    public async Task GetPublicBoard_ExcludesExpiredDoneCardsWhenDoneRetentionConfigured()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "share-ret@example.com", "shareret");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Retention Share Board", KeyPrefix: "RSB")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        (
            await _ownerClient.PutAsJsonAsync(
                $"/api/boards/{board.Id}",
                new UpdateBoardRequest(
                    board.Title,
                    board.Description,
                    board.KeyPrefix,
                    board.Icon,
                    board.AccentColor,
                    board.BackgroundType,
                    board.BackgroundValue,
                    board.DefaultCardDensity,
                    FeatureSettings: (
                        board.FeatureSettings ?? BoardFeatureSettingsDto.FullDefault
                    ) with
                    {
                        DoneCardRetentionDays = 7,
                    }
                )
            )
        ).EnsureSuccessStatusCode();

        var staleDone = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(doneCol.Id, Title: "Old Completed Card")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var freshDone = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(doneCol.Id, Title: "Fresh Completed Card")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(staleDone);
        Assert.IsNotNull(freshDone);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.Cards.FindAsync(staleDone.Id);
            Assert.IsNotNull(entity);
            entity.CompletedAt = DateTimeOffset.UtcNow.AddDays(-14);
            entity.ColumnEnteredAt = DateTimeOffset.UtcNow.AddDays(-14);
            await db.SaveChangesAsync();
        }

        var shareResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/link",
            new UpsertBoardShareLinkRequest(IsActive: true)
        );
        shareResp.EnsureSuccessStatusCode();
        var link = await shareResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(link);

        var publicBoard = await _anonClient.GetFromJsonAsync<PublicBoardDto>(
            $"/api/share/{link.Token}"
        );
        Assert.IsNotNull(publicBoard);
        Assert.IsFalse(publicBoard.Cards.Any(c => c.Id == staleDone.Id));
        Assert.IsTrue(publicBoard.Cards.Any(c => c.Id == freshDone.Id));
    }

    private static async Task<AuthResponse> RegisterAndAuthenticateAsync(
        HttpClient client,
        string email,
        string username
    )
    {
        var resp = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, "Password123!")
        );
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }
}
