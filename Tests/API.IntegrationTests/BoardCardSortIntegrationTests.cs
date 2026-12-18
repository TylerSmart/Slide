using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardCardSortIntegrationTests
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
    public async Task GetBoardAndListColumnCards_SortByDueDateAndRespectBoardDefaultSort()
    {
        await RegisterAndAuthorizeAsync(_client, "sort-owner@example.com", "sortowner");

        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                Title: "Sorted Board",
                KeyPrefix: "SRT",
                FeatureSettings: BoardFeatureSettingsDto.FullDefault with
                {
                    InitialColumnCardLimit = 2,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var now = DateTimeOffset.UtcNow;
        await CreateCardAsync(board.Id, backlogCol.Id, "Backlog No Due", dueDate: null);
        await CreateCardAsync(board.Id, backlogCol.Id, "Backlog Late", dueDate: now.AddDays(10));
        await CreateCardAsync(board.Id, backlogCol.Id, "Backlog Soonest", dueDate: now.AddDays(1));
        await CreateCardAsync(board.Id, backlogCol.Id, "Backlog Mid", dueDate: now.AddDays(4));

        await CreateCardAsync(board.Id, doneCol.Id, "Done Oldest");
        await Task.Delay(20);
        await CreateCardAsync(board.Id, doneCol.Id, "Done Middle");
        await Task.Delay(20);
        await CreateCardAsync(board.Id, doneCol.Id, "Done Latest");

        // 1. Query sortBy=dueDate&sortDir=asc caps Backlog to the 2 soonest-due cards
        var cappedDueBoard = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?applyStageCardLimit=true&sortBy=dueDate&sortDir=asc"
        );
        Assert.IsNotNull(cappedDueBoard);
        var firstPageBacklog = cappedDueBoard
            .Cards.Where(c => c.ColumnId == backlogCol.Id)
            .Select(c => c.Title)
            .ToArray();
        CollectionAssert.AreEqual(new[] { "Backlog Soonest", "Backlog Mid" }, firstPageBacklog);

        // 2. Column pagination returns remaining sorted cards without duplicates and null due date last
        var page = await _client.GetFromJsonAsync<ColumnCardsPageDto>(
            $"/api/boards/{board.Id}/cards?columnIds={backlogCol.Id}&skip=2&take=2&sortBy=dueDate&sortDir=asc"
        );
        Assert.IsNotNull(page);
        Assert.AreEqual(4, page.TotalCount);
        Assert.IsFalse(page.HasMore);
        CollectionAssert.AreEqual(
            new[] { "Backlog Late", "Backlog No Due" },
            page.Cards.Select(c => c.Title).ToArray()
        );

        // 3. Configure default sort in Project Settings (createdAt desc) and verify omitted sortBy uses it
        var updateResp = await _client.PutAsJsonAsync(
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
                FeatureSettings: BoardFeatureSettingsDto.FullDefault with
                {
                    InitialColumnCardLimit = 2,
                    DefaultCardSortField = BoardCardSort.CreatedAt,
                    DefaultCardSortDirection = BoardCardSort.Desc,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);

        var defaultSortedBoard = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?applyStageCardLimit=true"
        );
        Assert.IsNotNull(defaultSortedBoard);
        Assert.AreEqual(
            BoardCardSort.CreatedAt,
            defaultSortedBoard.FeatureSettings?.DefaultCardSortField
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            defaultSortedBoard.FeatureSettings?.DefaultCardSortDirection
        );

        var topTwoDone = defaultSortedBoard
            .Cards.Where(c => c.ColumnId == doneCol.Id)
            .Select(c => c.Title)
            .ToArray();
        CollectionAssert.AreEqual(new[] { "Done Latest", "Done Middle" }, topTwoDone);
    }

    [TestMethod]
    public async Task ApplyBoardSortOrder_RewritesManualPositionsAcrossSwimlanesAndEnforcesAuth()
    {
        await RegisterAndAuthorizeAsync(_client, "apply-owner@example.com", "applyowner");
        using var viewerClient = _factory.CreateClient();
        await RegisterAndAuthorizeAsync(viewerClient, "apply-viewer@example.com", "applyviewer");

        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Apply Sort Board", KeyPrefix: "APL")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var memberResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("apply-viewer@example.com", BoardRole.Viewer)
        );
        Assert.AreEqual(HttpStatusCode.Created, memberResp.StatusCode);

        var swimlaneResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/swimlanes",
            new CreateBoardSwimlaneRequest("Frontend", "#ec4899")
        );
        Assert.AreEqual(HttpStatusCode.Created, swimlaneResp.StatusCode);
        var swimlane = await swimlaneResp.Content.ReadFromJsonAsync<BoardSwimlaneDto>();
        Assert.IsNotNull(swimlane);

        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        await CreateCardAsync(board.Id, activeCol.Id, "Gamma", swimlaneId: null);
        await CreateCardAsync(board.Id, activeCol.Id, "Alpha", swimlaneId: null);
        await CreateCardAsync(board.Id, activeCol.Id, "Beta", swimlaneId: null);
        await CreateCardAsync(board.Id, activeCol.Id, "Zulu Lane", swimlaneId: swimlane.Id);
        await CreateCardAsync(board.Id, activeCol.Id, "Echo Lane", swimlaneId: swimlane.Id);

        // Manual sort cannot be applied
        var badSortResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/apply-sort",
            new ApplyBoardSortOrderRequest(BoardCardSort.Manual)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badSortResp.StatusCode);

        // Viewer cannot rewrite positions
        var forbiddenResp = await viewerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/apply-sort",
            new ApplyBoardSortOrderRequest(BoardCardSort.Title, BoardCardSort.Asc)
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // Editor/Owner applies alphabetical Title sort into manual fractional positions
        var applyResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/apply-sort",
            new ApplyBoardSortOrderRequest(BoardCardSort.Title, BoardCardSort.Asc)
        );
        Assert.AreEqual(HttpStatusCode.OK, applyResp.StatusCode);
        var applyResult = await applyResp.Content.ReadFromJsonAsync<ApplyBoardSortOrderResultDto>();
        Assert.IsNotNull(applyResult);
        Assert.AreEqual(5, applyResult.UpdatedCardCount);
        Assert.AreEqual(1, applyResult.UpdatedColumnCount);
        Assert.AreEqual(BoardCardSort.Title, applyResult.SortField);
        Assert.AreEqual(BoardCardSort.Asc, applyResult.SortDirection);

        // Subsequent plain GET returns manual Position order matching the applied sort per swimlane
        var manualBoard = await _client.GetFromJsonAsync<BoardDetailDto>($"/api/boards/{board.Id}");
        Assert.IsNotNull(manualBoard);
        var generalTitles = manualBoard
            .Cards.Where(c => c.ColumnId == activeCol.Id && c.SwimlaneId == null)
            .Select(c => c.Title)
            .ToArray();
        CollectionAssert.AreEqual(new[] { "Alpha", "Beta", "Gamma" }, generalTitles);

        var laneTitles = manualBoard
            .Cards.Where(c => c.ColumnId == activeCol.Id && c.SwimlaneId == swimlane.Id)
            .Select(c => c.Title)
            .ToArray();
        CollectionAssert.AreEqual(new[] { "Echo Lane", "Zulu Lane" }, laneTitles);
    }

    private async Task<CardDetailDto> CreateCardAsync(
        Guid boardId,
        Guid columnId,
        string title,
        Guid? swimlaneId = null,
        DateTimeOffset? dueDate = null
    )
    {
        var resp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardId}/cards",
            new CreateCardRequest(
                ColumnId: columnId,
                SwimlaneId: swimlaneId,
                Title: title,
                DueDate: dueDate
            )
        );
        resp.EnsureSuccessStatusCode();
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
