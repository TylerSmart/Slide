using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class CardFlagIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task FlagAndUnflagCard_WithOptionalNotes_UpdatesStateRecordsActivitiesAndAddsComments()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "flag-notes@example.com", "flagnotes");

        var board = await CreateBoardAsync(_ownerClient, "Flag Notes Board", "FLG");
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var card = await CreateCardAsync(_ownerClient, board.Id, todoCol.Id, "Blocked API rollout");

        // Flag card with note
        const string addNote = "Waiting on vendor API key approval.";
        var flagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: true, NoteMarkdown: $"  {addNote}  ")
        );
        Assert.AreEqual(HttpStatusCode.OK, flagResp.StatusCode);
        var flagged = await flagResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(flagged);
        Assert.IsTrue(flagged.IsFlagged);
        Assert.AreEqual(addNote, flagged.FlagNote);
        Assert.IsNotNull(flagged.FlaggedAt);
        Assert.IsTrue(
            flagged.Comments.Any(c =>
                c.BodyMarkdown.Contains("Flag added:", StringComparison.Ordinal)
                && c.BodyMarkdown.Contains(addNote, StringComparison.Ordinal)
            )
        );
        var flagActivity = flagged.Activities.FirstOrDefault(a =>
            a.EventType == CardActivityType.Flagged
        );
        Assert.IsNotNull(flagActivity);
        Assert.IsNotNull(flagActivity.Changes);
        Assert.IsTrue(
            flagActivity.Changes.Any(ch =>
                ch.Field == "Flag" && ch.OldValue == "Not flagged" && ch.NewValue == "Flagged"
            )
        );

        // Verify board summary exposes flag state & note
        var boardAfterFlag = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterFlag);
        var summary = boardAfterFlag.Cards.Single(c => c.Id == card.Id);
        Assert.IsTrue(summary.IsFlagged);
        Assert.AreEqual(addNote, summary.FlagNote);
        Assert.IsNotNull(summary.FlaggedAt);

        // Unflag card with removal note
        const string removeNote = "Vendor API key arrived and verified.";
        var unflagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: false, NoteMarkdown: removeNote)
        );
        Assert.AreEqual(HttpStatusCode.OK, unflagResp.StatusCode);
        var unflagged = await unflagResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(unflagged);
        Assert.IsFalse(unflagged.IsFlagged);
        Assert.IsNull(unflagged.FlagNote);
        Assert.IsNull(unflagged.FlaggedAt);
        Assert.IsTrue(
            unflagged.Comments.Any(c =>
                c.BodyMarkdown.Contains("Flag removed:", StringComparison.Ordinal)
                && c.BodyMarkdown.Contains(removeNote, StringComparison.Ordinal)
            )
        );
        var unflagActivity = unflagged.Activities.FirstOrDefault(a =>
            a.EventType == CardActivityType.Unflagged
        );
        Assert.IsNotNull(unflagActivity);
        Assert.IsNotNull(unflagActivity.Changes);
        Assert.IsTrue(
            unflagActivity.Changes.Any(ch =>
                ch.Field == "Flag" && ch.OldValue == "Flagged" && ch.NewValue == "Not flagged"
            )
        );
    }

    [TestMethod]
    public async Task FlagAndUnflagCard_WithoutNotes_UpdatesStateWithoutAddingComments()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "flag-empty@example.com", "flagempty");

        var board = await CreateBoardAsync(_ownerClient, "Flag Empty Board", "FLE");
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var card = await CreateCardAsync(_ownerClient, board.Id, todoCol.Id, "Quick flag check");

        var flagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: true, NoteMarkdown: null)
        );
        Assert.AreEqual(HttpStatusCode.OK, flagResp.StatusCode);
        var flagged = await flagResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(flagged);
        Assert.IsTrue(flagged.IsFlagged);
        Assert.IsNull(flagged.FlagNote);
        Assert.IsNotNull(flagged.FlaggedAt);
        Assert.IsEmpty(flagged.Comments);
        Assert.IsTrue(flagged.Activities.Any(a => a.EventType == CardActivityType.Flagged));

        var unflagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: false, NoteMarkdown: "   ")
        );
        Assert.AreEqual(HttpStatusCode.OK, unflagResp.StatusCode);
        var unflagged = await unflagResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(unflagged);
        Assert.IsFalse(unflagged.IsFlagged);
        Assert.IsNull(unflagged.FlagNote);
        Assert.IsNull(unflagged.FlaggedAt);
        Assert.IsEmpty(unflagged.Comments);
        Assert.IsTrue(unflagged.Activities.Any(a => a.EventType == CardActivityType.Unflagged));
    }

    [TestMethod]
    public async Task FlagCard_ViewerForbidden_AndArchivedCardRejected()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "flag-owner@example.com", "flagowner");
        var board = await CreateBoardAsync(_ownerClient, "Flag Auth Board", "FLA");
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var card = await CreateCardAsync(_ownerClient, board.Id, todoCol.Id, "Guarded ticket");

        using var viewerClient = _factory.CreateClient();
        var viewerAuth = await RegisterAndAuthorizeAsync(
            viewerClient,
            "flag-viewer@example.com",
            "flagviewer"
        );

        var addMemberResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest(viewerAuth.Email, BoardRole.Viewer)
        );
        Assert.AreEqual(HttpStatusCode.Created, addMemberResp.StatusCode);

        var viewerFlagResp = await viewerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: true, NoteMarkdown: "Should fail")
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, viewerFlagResp.StatusCode);

        var archiveResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/archive",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, archiveResp.StatusCode);

        var archivedFlagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/flag",
            new SetCardFlagRequest(IsFlagged: true, NoteMarkdown: "Archived flag attempt")
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, archivedFlagResp.StatusCode);
    }

    private static async Task<BoardDetailDto> CreateBoardAsync(
        HttpClient client,
        string title,
        string keyPrefix
    )
    {
        var resp = await client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(title, KeyPrefix: keyPrefix)
        );
        Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        var board = await resp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        return board;
    }

    private static async Task<CardDetailDto> CreateCardAsync(
        HttpClient client,
        Guid boardId,
        Guid columnId,
        string title
    )
    {
        var resp = await client.PostAsJsonAsync(
            $"/api/boards/{boardId}/cards",
            new CreateCardRequest(ColumnId: columnId, Title: title)
        );
        Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        var card = await resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        return card;
    }

    private static async Task<AuthResponse> RegisterAndAuthorizeAsync(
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
