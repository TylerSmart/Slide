using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Templates;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class CardResolutionIntegrationTests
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
    public async Task BoardResolutionSettings_PersistAndBugTriageTemplateEnablesPrompt()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "res-settings@example.com", "ressettings");

        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("bug-triage", "Bug Queue", "BUG")
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var board = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.IsNotNull(board.FeatureSettings);
        Assert.IsTrue(board.FeatureSettings.PromptForResolutionOnDone);

        var standardBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Standard Delivery", KeyPrefix: "STD")
        );
        Assert.AreEqual(HttpStatusCode.Created, standardBoardResp.StatusCode);
        var standardBoard = await standardBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(standardBoard);
        Assert.IsTrue(standardBoard.FeatureSettings?.PromptForResolutionOnDone);

        var updatedFeatures = board.FeatureSettings with
        {
            ResolutionOptions = ["  Fixed ", "Duplicate", "fixed", "Declined"],
        };
        var updateResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}",
            new UpdateBoardRequest(
                Title: board.Title,
                Description: board.Description,
                KeyPrefix: board.KeyPrefix,
                Icon: board.Icon,
                AccentColor: board.AccentColor,
                BackgroundType: board.BackgroundType,
                BackgroundValue: board.BackgroundValue,
                DefaultCardDensity: board.DefaultCardDensity,
                FeatureSettings: updatedFeatures
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);

        var fetched = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(fetched);
        Assert.IsTrue(fetched.FeatureSettings?.PromptForResolutionOnDone);
        Assert.IsNotNull(fetched.FeatureSettings?.ResolutionOptions);
        CollectionAssert.AreEqual(
            new[] { "Fixed", "Duplicate", "Declined" },
            fetched.FeatureSettings.ResolutionOptions.ToArray()
        );
    }

    [TestMethod]
    public async Task CardResolution_MoveToDoneWithDuplicateAndComment_ReopenAndPartialUpdateWorkEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "res-move@example.com", "resmove");

        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("bug-triage", "Triage Resolution", "TRI")
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var board = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var incomingCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var card1Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: incomingCol.Id, Title: "Root login crash")
        );
        Assert.AreEqual(HttpStatusCode.Created, card1Resp.StatusCode);
        var card1 = await card1Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card1);

        var card2Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: incomingCol.Id, Title: "Duplicate login issue")
        );
        Assert.AreEqual(HttpStatusCode.Created, card2Resp.StatusCode);
        var card2 = await card2Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card2);

        // Move card2 to Done with Duplicate resolution + closing comment + duplicate link to card1
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card2.Id}/move",
            new MoveCardRequest(
                TargetColumnId: doneCol.Id,
                Resolution: "Duplicate",
                ClosingCommentMarkdown: $"Tracked under {card1.CardKey}.",
                DuplicateOfCardId: card1.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);
        var movedSummary = await moveResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(movedSummary);
        Assert.AreEqual("Duplicate", movedSummary.Resolution);

        var doneDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card2.Id}"
        );
        Assert.IsNotNull(doneDetail);
        Assert.AreEqual("Duplicate", doneDetail.Resolution);
        Assert.IsTrue(
            doneDetail.Comments.Any(c => c.BodyMarkdown == $"Tracked under {card1.CardKey}.")
        );
        Assert.IsTrue(
            doneDetail.Links.Any(l =>
                l.OtherCardId == card1.Id && l.Direction == CardLinkDirection.Duplicates
            )
        );
        Assert.IsTrue(
            doneDetail.Activities.Any(a =>
                a.EventType == CardActivityType.Moved
                && a.Summary.Contains("Resolution: Duplicate", StringComparison.Ordinal)
            )
        );

        var card1Detail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card1.Id}"
        );
        Assert.IsNotNull(card1Detail);
        Assert.IsTrue(
            card1Detail.Links.Any(l =>
                l.OtherCardId == card2.Id && l.Direction == CardLinkDirection.DuplicatedBy
            )
        );

        // Partial update with UpdateResolution=false preserves Resolution
        var partialResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card2.Id}",
            new UpdateCardRequest(
                Title: doneDetail.Title,
                Priority: CardPriority.High,
                UpdateResolution: false,
                Resolution: null
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, partialResp.StatusCode);
        var afterPartial = await partialResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(afterPartial);
        Assert.AreEqual("Duplicate", afterPartial.Resolution);

        // Explicit UpdateResolution=true modifies Resolution while in Done
        var explicitResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card2.Id}",
            new UpdateCardRequest(
                Title: doneDetail.Title,
                Priority: CardPriority.High,
                UpdateResolution: true,
                Resolution: "Won't Do"
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, explicitResp.StatusCode);
        var afterExplicit = await explicitResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(afterExplicit);
        Assert.AreEqual("Won't Do", afterExplicit.Resolution);

        // Reopen card2 back to Incoming -> clears Resolution
        var reopenResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card2.Id}/move",
            new MoveCardRequest(TargetColumnId: incomingCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, reopenResp.StatusCode);
        var reopenedSummary = await reopenResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(reopenedSummary);
        Assert.IsNull(reopenedSummary.Resolution);

        var reopenedDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card2.Id}"
        );
        Assert.IsNotNull(reopenedDetail);
        Assert.IsNull(reopenedDetail.Resolution);
        Assert.IsTrue(
            reopenedDetail.Activities.Any(a =>
                a.EventType == CardActivityType.Moved
                && a.Summary.Contains("cleared resolution: Won't Do", StringComparison.Ordinal)
            )
        );
    }

    [TestMethod]
    public async Task CardResolution_BulkMoveToDoneSetsResolutionAndComment_BulkReopenClears()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "res-bulk@example.com", "resbulk");

        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("bug-triage", "Bulk Triage", "BLK")
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var board = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var incomingCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var c1 = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(ColumnId: incomingCol.Id, Title: "Bulk Bug 1")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var c2 = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(ColumnId: incomingCol.Id, Title: "Bulk Bug 2")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c1);
        Assert.IsNotNull(c2);

        var bulkDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                CardIds: [c1.Id, c2.Id],
                Action: BulkCardActionType.MoveToColumn,
                TargetColumnId: doneCol.Id,
                Resolution: "Completed",
                ClosingCommentMarkdown: "Batch verified."
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, bulkDoneResp.StatusCode);

        var boardAfterDone = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterDone);
        Assert.IsTrue(boardAfterDone.Cards.All(c => c.Resolution == "Completed"));

        var c1Detail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c1.Id}"
        );
        Assert.IsNotNull(c1Detail);
        Assert.IsTrue(c1Detail.Comments.Any(cm => cm.BodyMarkdown == "Batch verified."));

        var bulkReopenResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                CardIds: [c1.Id, c2.Id],
                Action: BulkCardActionType.MoveToColumn,
                TargetColumnId: incomingCol.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, bulkReopenResp.StatusCode);

        var boardAfterReopen = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterReopen);
        Assert.IsTrue(boardAfterReopen.Cards.All(c => c.Resolution is null));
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
