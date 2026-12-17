using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardsIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task HubFoldersAndBoardCrud_DefaultColumnsLabelsPreferencesAndDelete_WorkEndToEnd()
    {
        await RegisterAndAuthenticateAsync(_client, "board1@example.com", "boarduser1");

        var createFolderResp = await _client.PostAsJsonAsync(
            "/api/folders",
            new CreateBoardFolderRequest("Homelab", "#0ea5e9")
        );
        Assert.AreEqual(HttpStatusCode.Created, createFolderResp.StatusCode);
        var folder = await createFolderResp.Content.ReadFromJsonAsync<BoardFolderDto>();
        Assert.IsNotNull(folder);

        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                Title: "Home Server Upgrades",
                Description: "Track TrueNAS & networking work",
                KeyPrefix: null,
                Icon: "dns",
                AccentColor: "#2563eb",
                BackgroundType: BoardBackgroundType.Dots,
                DefaultCardDensity: CardDensity.Detailed,
                FolderId: folder.Id,
                CreateDefaultColumns: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.AreEqual("HOME", board.KeyPrefix);
        Assert.HasCount(4, board.Columns);
        Assert.AreEqual(ColumnStage.Backlog, board.Columns[0].Stage);
        Assert.AreEqual(ColumnStage.Done, board.Columns[3].Stage);
        Assert.HasCount(4, board.Labels);
        Assert.AreEqual(folder.Id, board.FolderId);

        // Favorite preference toggle + update board settings
        var prefResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/preferences",
            new UpdateBoardMembershipPreferencesRequest(IsFavorite: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, prefResp.StatusCode);
        var prefBoard = await prefResp.Content.ReadFromJsonAsync<BoardSummaryDto>();
        Assert.IsNotNull(prefBoard);
        Assert.IsTrue(prefBoard.IsFavorite);

        var updateBoardResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}",
            new UpdateBoardRequest(
                Title: "Homelab Ops",
                Description: "Updated description",
                KeyPrefix: "OPS",
                Icon: "hub",
                AccentColor: "#16a34a",
                BackgroundType: BoardBackgroundType.Grid,
                DefaultCardDensity: CardDensity.Compact
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateBoardResp.StatusCode);
        var updatedBoard = await updateBoardResp.Content.ReadFromJsonAsync<BoardSummaryDto>();
        Assert.IsNotNull(updatedBoard);
        Assert.AreEqual("OPS", updatedBoard.KeyPrefix);
        Assert.AreEqual(CardDensity.Compact, updatedBoard.DefaultCardDensity);

        // Hub returns folder and board
        var hub = await _client.GetFromJsonAsync<BoardHubSummaryDto>("/api/boards/hub");
        Assert.IsNotNull(hub);
        Assert.HasCount(1, hub.Folders);
        Assert.HasCount(1, hub.Boards);
        Assert.IsTrue(hub.Boards[0].IsFavorite);

        // Delete folder clears FolderId on membership without deleting board
        var deleteFolderResp = await _client.DeleteAsync($"/api/folders/{folder.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteFolderResp.StatusCode);

        var afterDeleteFolderHub = await _client.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub"
        );
        Assert.IsNotNull(afterDeleteFolderHub);
        Assert.IsEmpty(afterDeleteFolderHub.Folders);
        Assert.HasCount(1, afterDeleteFolderHub.Boards);
        Assert.IsNull(afterDeleteFolderHub.Boards[0].FolderId);

        // Archive & restore board
        var archiveResp = await _client.PostAsync($"/api/boards/{board.Id}/archive", null);
        Assert.AreEqual(HttpStatusCode.OK, archiveResp.StatusCode);
        var activeBoards = await _client.GetFromJsonAsync<List<BoardSummaryDto>>("/api/boards");
        Assert.IsNotNull(activeBoards);
        Assert.IsEmpty(activeBoards);

        var archivedBoards = await _client.GetFromJsonAsync<List<BoardSummaryDto>>(
            "/api/boards?includeArchived=true"
        );
        Assert.IsNotNull(archivedBoards);
        Assert.HasCount(1, archivedBoards);
        Assert.IsTrue(archivedBoards[0].IsArchived);

        var restoreResp = await _client.PostAsync($"/api/boards/{board.Id}/restore", null);
        Assert.AreEqual(HttpStatusCode.OK, restoreResp.StatusCode);

        // Add card + delete board permanently to verify Restrict FK cleanup
        var createCardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(board.Columns[0].Id, Title: "Cleanup test card")
        );
        Assert.AreEqual(HttpStatusCode.Created, createCardResp.StatusCode);

        var deleteBoardResp = await _client.DeleteAsync($"/api/boards/{board.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteBoardResp.StatusCode);

        var missingBoardResp = await _client.GetAsync($"/api/boards/{board.Id}");
        Assert.AreEqual(HttpStatusCode.NotFound, missingBoardResp.StatusCode);
    }

    [TestMethod]
    public async Task ColumnsSwimlanesAndLabels_CrudMoveArchiveAndValidation_WorkCorrectly()
    {
        await RegisterAndAuthenticateAsync(_client, "board2@example.com", "boarduser2");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Workflow Board", KeyPrefix: "WF", CreateDefaultColumns: true)
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        // Create strict WIP column without WipLimit -> 400
        var badColumnResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/columns",
            new CreateBoardColumnRequest("Broken WIP", EnforceWipLimit: true, WipLimit: null)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badColumnResp.StatusCode);

        // Create valid column and move it to index 0
        var createColResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/columns",
            new CreateBoardColumnRequest(
                "Triage",
                ColumnStage.Backlog,
                "#f59e0b",
                "filter_alt",
                WipLimit: 3,
                EnforceWipLimit: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createColResp.StatusCode);
        var triageCol = await createColResp.Content.ReadFromJsonAsync<BoardColumnDto>();
        Assert.IsNotNull(triageCol);

        var moveColResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/columns/{triageCol.Id}/move",
            new MoveBoardColumnRequest(BeforeColumnId: null, AfterColumnId: board.Columns[0].Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveColResp.StatusCode);

        // Swimlane CRUD & move
        var lane1Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/swimlanes",
            new CreateBoardSwimlaneRequest("Frontend", "#ec4899")
        );
        Assert.AreEqual(HttpStatusCode.Created, lane1Resp.StatusCode);
        var lane1 = await lane1Resp.Content.ReadFromJsonAsync<BoardSwimlaneDto>();
        Assert.IsNotNull(lane1);

        var lane2Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/swimlanes",
            new CreateBoardSwimlaneRequest("Backend", "#14b8a6")
        );
        var lane2 = await lane2Resp.Content.ReadFromJsonAsync<BoardSwimlaneDto>();
        Assert.IsNotNull(lane2);

        var moveLaneResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/swimlanes/{lane2.Id}/move",
            new MoveBoardSwimlaneRequest(BeforeSwimlaneId: null, AfterSwimlaneId: lane1.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveLaneResp.StatusCode);

        // Duplicate label conflict -> 409
        var dupLabelResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/labels",
            new CreateBoardLabelRequest("bug", "#000000")
        );
        Assert.AreEqual(HttpStatusCode.Conflict, dupLabelResp.StatusCode);

        var customLabelResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/labels",
            new CreateBoardLabelRequest("Security", "#b91c1c")
        );
        Assert.AreEqual(HttpStatusCode.Created, customLabelResp.StatusCode);
        var customLabel = await customLabelResp.Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(customLabel);

        // Attach label & lane to card, then delete label & lane cleanly
        var cardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                triageCol.Id,
                SwimlaneId: lane2.Id,
                Title: "Audit TLS",
                LabelIds: [customLabel.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, cardResp.StatusCode);
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        // Non-empty column permanent delete rejected -> 400
        var deleteNonEmptyColResp = await _client.DeleteAsync(
            $"/api/boards/{board.Id}/columns/{triageCol.Id}"
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, deleteNonEmptyColResp.StatusCode);

        var deleteLabelResp = await _client.DeleteAsync(
            $"/api/boards/{board.Id}/labels/{customLabel.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, deleteLabelResp.StatusCode);

        var deleteLaneResp = await _client.DeleteAsync(
            $"/api/boards/{board.Id}/swimlanes/{lane2.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, deleteLaneResp.StatusCode);

        var updatedBoard = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(updatedBoard);
        Assert.AreEqual("Triage", updatedBoard.Columns[0].Title);
        Assert.AreEqual(lane1.Id, updatedBoard.Swimlanes[0].Id);
        Assert.IsNull(updatedBoard.Cards[0].SwimlaneId);
        Assert.IsEmpty(updatedBoard.Cards[0].LabelIds);
    }

    [TestMethod]
    public async Task CrossUserAccess_ToAnotherUsersBoardOrFolder_ReturnsForbidden()
    {
        await RegisterAndAuthenticateAsync(_client, "owner@example.com", "owneruser");
        var folderResp = await _client.PostAsJsonAsync(
            "/api/folders",
            new CreateBoardFolderRequest("Private Folder")
        );
        var folder = await folderResp.Content.ReadFromJsonAsync<BoardFolderDto>();
        Assert.IsNotNull(folder);

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Private Board")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        using var otherClient = _factory.CreateClient();
        await RegisterAndAuthenticateAsync(otherClient, "other@example.com", "otheruser");

        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (await otherClient.GetAsync($"/api/boards/{board.Id}")).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (
                await otherClient.PutAsJsonAsync(
                    $"/api/boards/{board.Id}",
                    new UpdateBoardRequest("Hijacked")
                )
            ).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (await otherClient.DeleteAsync($"/api/boards/{board.Id}")).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (
                await otherClient.PostAsJsonAsync(
                    $"/api/boards/{board.Id}/columns",
                    new CreateBoardColumnRequest("Rogue")
                )
            ).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (await otherClient.DeleteAsync($"/api/folders/{folder.Id}")).StatusCode
        );
    }

    private static async Task<AuthResponse> RegisterAndAuthenticateAsync(
        HttpClient client,
        string email,
        string username
    )
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, "Password123!")
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }
}
