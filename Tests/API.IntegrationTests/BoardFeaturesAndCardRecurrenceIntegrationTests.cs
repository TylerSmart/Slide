using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Templates;
using Microsoft.Extensions.DependencyInjection;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardFeaturesAndCardRecurrenceIntegrationTests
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
    public async Task HouseholdChoresTemplate_InstantiatesMinimalBoard_AndFeatureSettingsPersist()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "chores-owner@example.com", "choresowner");

        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Home Chores", "HOME")
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);

        var board = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.AreEqual("Home Chores", board.Title);
        Assert.AreEqual("HOME", board.KeyPrefix);
        Assert.HasCount(2, board.Columns);
        Assert.AreEqual(ColumnStage.Active, board.Columns[0].Stage);
        Assert.AreEqual("To Do", board.Columns[0].Title);
        Assert.AreEqual(ColumnStage.Done, board.Columns[1].Stage);
        Assert.AreEqual("Done", board.Columns[1].Title);

        Assert.IsNotNull(board.WorkItemTypes);
        Assert.HasCount(1, board.WorkItemTypes);
        Assert.AreEqual("Chore", board.WorkItemTypes[0].Name);
        Assert.AreEqual(BoardFeatureSettingsDto.MinimalChores, board.FeatureSettings);

        var updatedFeatures = BoardFeatureSettingsDto.MinimalChores with
        {
            Checklists = true,
            Dates = true,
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

        var fetchedBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(fetchedBoard);
        Assert.AreEqual(updatedFeatures, fetchedBoard.FeatureSettings);

        var listedBoards = await _ownerClient.GetFromJsonAsync<List<BoardSummaryDto>>(
            "/api/boards"
        );
        Assert.IsNotNull(listedBoards);
        var summary = listedBoards.Single(b => b.Id == board.Id);
        Assert.AreEqual(updatedFeatures, summary.FeatureSettings);
    }

    [TestMethod]
    public async Task CardRecurrence_AfterCompletion_RequeuesSameCardWithoutDuplicates_AndResetsChecklists()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "requeue-after@example.com", "requeueafter");

        var createBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Weekend Chores", "CHORE")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var createCardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Mow the lawn",
                DescriptionMarkdown: "Check mower oil first.",
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceIntervalDays: 7,
                RecurrenceMode: CardRecurrenceMode.AfterCompletion,
                RecurrenceTargetColumnId: todoCol.Id,
                RecurrenceResetChecklists: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createCardResp.StatusCode);
        var created = await createCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(created);
        Assert.AreEqual(CardRecurrenceFrequency.Weekly, created.RecurrenceFrequency);
        Assert.IsNull(created.NextRequeueAt);

        // Add checklist and check off item
        var clResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/checklists",
            new CreateChecklistRequest("Prep")
        );
        Assert.AreEqual(HttpStatusCode.Created, clResp.StatusCode);
        var checklist = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);

        var itemResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Empty grass bag")
        );
        Assert.AreEqual(HttpStatusCode.Created, itemResp.StatusCode);
        var item = await itemResp.Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);

        var checkResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/checklists/{checklist.Id}/items/{item.Id}",
            new UpdateChecklistItemRequest(item.Title, IsCompleted: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, checkResp.StatusCode);

        // Move card to Done -> schedules NextRequeueAt ~7d out
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);
        var moved = await moveResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(moved);
        Assert.AreEqual(doneCol.Id, moved.ColumnId);
        Assert.IsNotNull(moved.CompletedAt);
        Assert.IsNotNull(moved.NextRequeueAt);
        Assert.IsTrue(moved.NextRequeueAt.Value > DateTimeOffset.UtcNow.AddDays(6));

        // Process due requeues 8 days in the future
        using (var scope = _factory.Services.CreateScope())
        {
            var cardService = scope.ServiceProvider.GetRequiredService<ICardService>();
            var processed = await cardService.ProcessDueCardRequeuesAsync(
                DateTimeOffset.UtcNow.AddDays(8)
            );
            Assert.AreEqual(1, processed);
        }

        // Same card returned to To Do without duplicates
        var reloadedBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(reloadedBoard);
        Assert.HasCount(1, reloadedBoard.Cards);

        var reloadedCard = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{created.Id}"
        );
        Assert.IsNotNull(reloadedCard);
        Assert.AreEqual(todoCol.Id, reloadedCard.ColumnId);
        Assert.IsNull(reloadedCard.CompletedAt);
        Assert.IsNull(reloadedCard.NextRequeueAt);
        Assert.IsNotNull(reloadedCard.LastRequeuedAt);
        Assert.HasCount(1, reloadedCard.Checklists);
        Assert.IsFalse(reloadedCard.Checklists[0].Items[0].IsCompleted);
        Assert.IsTrue(reloadedCard.Activities.Any(a => a.EventType == CardActivityType.Requeued));
    }

    [TestMethod]
    public async Task CardRecurrence_FixedSchedule_AndManualRequeueNow_WorkCleanly()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "requeue-fixed@example.com", "requeuefixed");

        var createBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Plant Care", "PLANT")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var createCardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Water ferns",
                RecurrenceFrequency: CardRecurrenceFrequency.CustomDays,
                RecurrenceIntervalDays: 3,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceTargetColumnId: todoCol.Id,
                RecurrenceResetChecklists: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createCardResp.StatusCode);
        var created = await createCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(created);
        Assert.AreEqual(CardRecurrenceMode.FixedSchedule, created.RecurrenceMode);
        Assert.IsNotNull(created.NextRequeueAt);

        // Even while card stays in To Do, due FixedSchedule advances NextRequeueAt without duplicating or counting as requeued
        var simulatedNow = DateTimeOffset.UtcNow.AddDays(4);
        using (var scope = _factory.Services.CreateScope())
        {
            var cardService = scope.ServiceProvider.GetRequiredService<ICardService>();
            var processed = await cardService.ProcessDueCardRequeuesAsync(simulatedNow);
            Assert.AreEqual(0, processed);
        }

        var boardAfterTick = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterTick);
        Assert.HasCount(1, boardAfterTick.Cards);
        var tickedCard = boardAfterTick.Cards.Single();
        Assert.AreEqual(todoCol.Id, tickedCard.ColumnId);
        Assert.IsNotNull(tickedCard.NextRequeueAt);
        Assert.IsTrue(tickedCard.NextRequeueAt.Value > simulatedNow);

        // Move card to Done then trigger manual Requeue Now
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var requeueResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/requeue",
            new { }
        );
        Assert.AreEqual(HttpStatusCode.OK, requeueResp.StatusCode);
        var requeuedCard = await requeueResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(requeuedCard);
        Assert.AreEqual(todoCol.Id, requeuedCard.ColumnId);
        Assert.IsNull(requeuedCard.CompletedAt);
        Assert.IsNotNull(requeuedCard.LastRequeuedAt);
        Assert.IsTrue(requeuedCard.Activities.Any(a => a.EventType == CardActivityType.Requeued));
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
