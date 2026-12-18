using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardColumnPaginationIntegrationTests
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
    public async Task GetBoardAndListColumnCards_RespectStageCardLimitAndPagination()
    {
        await RegisterAndAuthorizeAsync(_client, "page-owner@example.com", "pageowner");

        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                Title: "Large Board",
                KeyPrefix: "LRG",
                FeatureSettings: BoardFeatureSettingsDto.FullDefault with
                {
                    InitialColumnCardLimit = 5,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        for (var i = 1; i <= 8; i++)
        {
            var resp = await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(ColumnId: backlogCol.Id, Title: $"Backlog {i}")
            );
            resp.EnsureSuccessStatusCode();
        }

        var activeIds = new List<Guid>();
        for (var i = 1; i <= 7; i++)
        {
            var resp = await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(ColumnId: activeCol.Id, Title: $"Active {i}")
            );
            resp.EnsureSuccessStatusCode();
            var created = await resp.Content.ReadFromJsonAsync<CardDetailDto>();
            Assert.IsNotNull(created);
            activeIds.Add(created.Id);
        }

        for (var i = 1; i <= 9; i++)
        {
            var resp = await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(ColumnId: doneCol.Id, Title: $"Done {i}")
            );
            resp.EnsureSuccessStatusCode();
        }

        // 1. Capped load returns exact ColumnCardCounts, ALL Active cards, and top 5 Backlog/Done
        var cappedBoard = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?applyStageCardLimit=true"
        );
        Assert.IsNotNull(cappedBoard);
        Assert.IsNotNull(cappedBoard.ColumnCardCounts);
        Assert.AreEqual(8, cappedBoard.ColumnCardCounts[backlogCol.Id]);
        Assert.AreEqual(7, cappedBoard.ColumnCardCounts[activeCol.Id]);
        Assert.AreEqual(9, cappedBoard.ColumnCardCounts[doneCol.Id]);

        var cappedBacklog = cappedBoard.Cards.Where(c => c.ColumnId == backlogCol.Id).ToList();
        var cappedActive = cappedBoard.Cards.Where(c => c.ColumnId == activeCol.Id).ToList();
        var cappedDone = cappedBoard.Cards.Where(c => c.ColumnId == doneCol.Id).ToList();
        Assert.HasCount(5, cappedBacklog);
        Assert.HasCount(7, cappedActive);
        Assert.HasCount(5, cappedDone);

        // 2. Uncapped load still returns all 24 cards for full-board consumers / legacy callers
        var fullBoard = await _client.GetFromJsonAsync<BoardDetailDto>($"/api/boards/{board.Id}");
        Assert.IsNotNull(fullBoard);
        Assert.HasCount(24, fullBoard.Cards);

        // 3. Column pagination endpoint fetches remaining 4 Done cards cleanly
        var page = await _client.GetFromJsonAsync<ColumnCardsPageDto>(
            $"/api/boards/{board.Id}/cards?columnIds={doneCol.Id}&skip=5&take=20"
        );
        Assert.IsNotNull(page);
        Assert.AreEqual(9, page.TotalCount);
        Assert.HasCount(4, page.Cards);
        Assert.IsFalse(page.HasMore);

        var combinedDoneIds = cappedDone
            .Select(c => c.Id)
            .Concat(page.Cards.Select(c => c.Id))
            .ToHashSet();
        Assert.HasCount(9, combinedDoneIds);

        // 4. Moving an Active item into Done (without BeforeCardId) places it at the top of Done
        var movedCardId = activeIds[0];
        var moveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{movedCardId}/move",
            new MoveCardRequest(TargetColumnId: doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var afterMoveCapped = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?applyStageCardLimit=true"
        );
        Assert.IsNotNull(afterMoveCapped);
        var doneAfterMove = afterMoveCapped.Cards.Where(c => c.ColumnId == doneCol.Id).ToList();
        Assert.AreEqual(movedCardId, doneAfterMove[0].Id);

        // 5. Setting InitialColumnCardLimit = 0 disables stage capping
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
                    InitialColumnCardLimit = 0,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);

        var unlimitedBoard = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?applyStageCardLimit=true"
        );
        Assert.IsNotNull(unlimitedBoard);
        Assert.HasCount(24, unlimitedBoard.Cards);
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
