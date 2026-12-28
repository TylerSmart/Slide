using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Automations;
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
        Assert.IsNotNull(board.FeatureSettings);
        Assert.AreEqual(BoardFeatureSettingsDto.MinimalChores, board.FeatureSettings);
        Assert.IsTrue(board.FeatureSettings.Dates);
        Assert.IsTrue(board.FeatureSettings.Labels);
        Assert.IsTrue(board.FeatureSettings.Assignees);
        Assert.IsFalse(board.FeatureSettings.PromptForResolutionOnDone);
        Assert.IsTrue(board.FeatureSettings.IncludeUnassignedInFocus);

        Assert.IsGreaterThanOrEqualTo(6, board.Labels.Count);
        Assert.IsTrue(board.Labels.Any(l => l.Name == "Master Bathroom"));
        Assert.IsTrue(board.Labels.Any(l => l.Name == "Kitchen"));

        var automations = await _ownerClient.GetFromJsonAsync<List<BoardAutomationRuleDto>>(
            $"/api/boards/{board.Id}/automations"
        );
        Assert.IsNotNull(automations);
        var autoAssignRule = automations.SingleOrDefault(r =>
            r.ActionType == AutomationActionType.AssignActorIfUnassigned
        );
        Assert.IsNotNull(autoAssignRule);
        Assert.IsTrue(autoAssignRule.IsEnabled);
        Assert.AreEqual(AutomationTriggerType.CardMovedToStage, autoAssignRule.TriggerType);
        Assert.AreEqual(ColumnStage.Done, autoAssignRule.TriggerStage);

        var updatedFeatures = BoardFeatureSettingsDto.MinimalChores with
        {
            Checklists = true,
            Priority = true,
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
    public async Task CardRecurrence_AfterCompletion_RecreatesNewCardKeepingHistory_AndResetsChecklists()
    {
        var ownerAuth = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "requeue-after@example.com",
            "requeueafter"
        );

        var createBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Weekend Chores", "CHORE")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);
        var roomLabel = board.Labels.First(l => l.Name == "Master Bathroom");

        var createCardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Scrub shower tile",
                DescriptionMarkdown: "Use tile cleaner.",
                LabelIds: [roomLabel.Id],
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
        Assert.HasCount(1, created.LabelIds);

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
            new CreateChecklistItemRequest("Rinse tub")
        );
        Assert.AreEqual(HttpStatusCode.Created, itemResp.StatusCode);
        var item = await itemResp.Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);

        var checkResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/checklists/{checklist.Id}/items/{item.Id}",
            new UpdateChecklistItemRequest(item.Title, IsCompleted: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, checkResp.StatusCode);

        // Move card to Done -> schedules NextRequeueAt ~7d out and auto-assigns completer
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
        var requeueRunAt = DateTimeOffset.UtcNow.AddDays(8);
        using (var scope = _factory.Services.CreateScope())
        {
            var cardService = scope.ServiceProvider.GetRequiredService<ICardService>();
            var processed = await cardService.ProcessDueCardRequeuesAsync(requeueRunAt);
            Assert.AreEqual(1, processed);

            // Second run must NOT spawn duplicates from the completed historical card
            var secondProcessed = await cardService.ProcessDueCardRequeuesAsync(
                DateTimeOffset.UtcNow.AddDays(20)
            );
            Assert.AreEqual(0, secondProcessed);
        }

        // Original card stays in Done as history, while a new unassigned card appears in To Do
        var reloadedBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(reloadedBoard);
        Assert.HasCount(2, reloadedBoard.Cards);

        var originalDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{created.Id}"
        );
        Assert.IsNotNull(originalDetail);
        Assert.AreEqual(doneCol.Id, originalDetail.ColumnId);
        Assert.IsNotNull(originalDetail.CompletedAt);
        Assert.IsNull(originalDetail.NextRequeueAt);
        Assert.IsNotNull(originalDetail.LastRequeuedAt);
        Assert.IsTrue(originalDetail.Assignees.Any(a => a.UserId == ownerAuth.Id));
        Assert.IsTrue(originalDetail.Checklists[0].Items[0].IsCompleted);
        Assert.IsTrue(originalDetail.Activities.Any(a => a.EventType == CardActivityType.Requeued));

        var recreatedSummary = reloadedBoard.Cards.Single(c => c.Id != created.Id);
        var recreatedDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{recreatedSummary.Id}"
        );
        Assert.IsNotNull(recreatedDetail);
        Assert.AreNotEqual(created.CardKey, recreatedDetail.CardKey);
        Assert.AreEqual(todoCol.Id, recreatedDetail.ColumnId);
        Assert.IsNull(recreatedDetail.CompletedAt);
        Assert.IsNull(recreatedDetail.NextRequeueAt);
        Assert.IsNotNull(recreatedDetail.LastRequeuedAt);
        Assert.HasCount(0, recreatedDetail.Assignees);
        CollectionAssert.AreEqual(new[] { roomLabel.Id }, recreatedDetail.LabelIds.ToArray());
        Assert.HasCount(1, recreatedDetail.Checklists);
        Assert.IsFalse(recreatedDetail.Checklists[0].Items[0].IsCompleted);
        Assert.AreEqual(CardRecurrenceFrequency.Weekly, recreatedDetail.RecurrenceFrequency);
        Assert.AreEqual(
            CardRecurrenceHelper.CalculateRequeuedDueDate(requeueRunAt),
            recreatedDetail.DueDate
        );
        var recreatedActivity = recreatedDetail.Activities.Single(a =>
            a.EventType == CardActivityType.Requeued
        );
        Assert.Contains("(due ", recreatedActivity.Summary);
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

        // Move card to Done then trigger manual Requeue Now -> creates fresh card in To Do while original stays in Done
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var beforeManualRequeue = DateTimeOffset.UtcNow;
        var requeueResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/requeue",
            new { }
        );
        Assert.AreEqual(HttpStatusCode.OK, requeueResp.StatusCode);
        var afterManualRequeue = DateTimeOffset.UtcNow;
        var requeuedCard = await requeueResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(requeuedCard);
        Assert.AreNotEqual(created.Id, requeuedCard.Id);
        Assert.AreNotEqual(created.CardKey, requeuedCard.CardKey);
        Assert.AreEqual(todoCol.Id, requeuedCard.ColumnId);
        Assert.IsNull(requeuedCard.CompletedAt);
        Assert.IsNotNull(requeuedCard.DueDate);
        Assert.AreEqual(12, requeuedCard.DueDate.Value.Hour);
        Assert.AreEqual(TimeSpan.Zero, requeuedCard.DueDate.Value.Offset);
        var minDue = CardRecurrenceHelper.CalculateRequeuedDueDate(beforeManualRequeue);
        var maxDue = CardRecurrenceHelper.CalculateRequeuedDueDate(afterManualRequeue);
        Assert.IsTrue(requeuedCard.DueDate.Value == minDue || requeuedCard.DueDate.Value == maxDue);
        Assert.IsNotNull(requeuedCard.NextRequeueAt);
        Assert.IsNotNull(requeuedCard.LastRequeuedAt);
        Assert.HasCount(0, requeuedCard.Assignees);
        Assert.IsTrue(requeuedCard.Activities.Any(a => a.EventType == CardActivityType.Requeued));

        var originalAfterRequeue = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{created.Id}"
        );
        Assert.IsNotNull(originalAfterRequeue);
        Assert.AreEqual(doneCol.Id, originalAfterRequeue.ColumnId);
        Assert.IsNotNull(originalAfterRequeue.CompletedAt);
        Assert.IsNull(originalAfterRequeue.NextRequeueAt);
        Assert.IsNotNull(originalAfterRequeue.LastRequeuedAt);

        var finalBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(finalBoard);
        Assert.HasCount(2, finalBoard.Cards);
    }

    [TestMethod]
    public async Task HouseholdChores_AutoAssignCompleterOnDone_AssignsOnlyWhenUnassigned()
    {
        var ownerAuth = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "chores-auto-owner@example.com",
            "choresautoowner"
        );
        using var roommateClient = _factory.CreateClient();
        var roommateAuth = await RegisterAndAuthorizeAsync(
            roommateClient,
            "chores-auto-mate@example.com",
            "choresautomate"
        );

        var createBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Shared House Chores", "SHRC")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var shareResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("choresautomate", BoardRole.Editor)
        );
        Assert.AreEqual(HttpStatusCode.Created, shareResp.StatusCode);

        // Chore 1: Unassigned -> moving to Done should assign roommate
        var unassignedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: todoCol.Id, Title: "Take out trash")
        );
        Assert.AreEqual(HttpStatusCode.Created, unassignedResp.StatusCode);
        var unassignedCard = await unassignedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(unassignedCard);

        // Chore 2: Already assigned to owner -> roommate moving to Done must preserve owner only
        var preAssignedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Clean oven",
                AssigneeIds: [ownerAuth.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, preAssignedResp.StatusCode);
        var preAssignedCard = await preAssignedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(preAssignedCard);

        var move1 = await roommateClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{unassignedCard.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, move1.StatusCode);

        var move2 = await roommateClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{preAssignedCard.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, move2.StatusCode);

        var afterUnassigned = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{unassignedCard.Id}"
        );
        Assert.IsNotNull(afterUnassigned);
        Assert.HasCount(1, afterUnassigned.Assignees);
        Assert.AreEqual(roommateAuth.Id, afterUnassigned.Assignees[0].UserId);

        var afterPreAssigned = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{preAssignedCard.Id}"
        );
        Assert.IsNotNull(afterPreAssigned);
        Assert.HasCount(1, afterPreAssigned.Assignees);
        Assert.AreEqual(ownerAuth.Id, afterPreAssigned.Assignees[0].UserId);

        var rules = await _ownerClient.GetFromJsonAsync<List<BoardAutomationRuleDto>>(
            $"/api/boards/{board.Id}/automations"
        );
        Assert.IsNotNull(rules);
        var autoAssignRule = rules.Single(r =>
            r.ActionType == AutomationActionType.AssignActorIfUnassigned
        );
        Assert.AreEqual(1, autoAssignRule.ExecutionCount);
    }

    [TestMethod]
    public async Task CardRecurrence_ImmediateOnCompletion_CreatesNextCardWithAdvanceDueDate_AndGuardsDuplicates()
    {
        var ownerAuth = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "requeue-immediate@example.com",
            "requeueimmediate"
        );

        var createBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("household-chores", "Immediate Chores", "IMMD")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var board = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);
        var roomLabel = board.Labels.First(l => l.Name == "Kitchen");

        // Card due 10 days out: AfterCompletion + Immediate ignores due date and anchors to completion date
        var futureDueDate = DateTimeOffset.UtcNow.AddDays(10);
        var createCardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Replace water filter",
                DueDate: futureDueDate,
                LabelIds: [roomLabel.Id],
                RecurrenceFrequency: CardRecurrenceFrequency.CustomDays,
                RecurrenceIntervalDays: 10,
                RecurrenceMode: CardRecurrenceMode.AfterCompletion,
                RecurrenceTargetColumnId: todoCol.Id,
                RecurrenceResetChecklists: true,
                RecurrenceRequeueImmediately: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createCardResp.StatusCode);
        var first = await createCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(first);
        Assert.AreEqual(CardRecurrenceMode.AfterCompletion, first.RecurrenceMode);
        Assert.IsTrue(first.RecurrenceRequeueImmediately);
        Assert.IsNull(first.NextRequeueAt);

        var clResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/checklists",
            new CreateChecklistRequest("Steps")
        );
        Assert.AreEqual(HttpStatusCode.Created, clResp.StatusCode);
        var checklist = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);
        var itemResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Flush cartridge")
        );
        Assert.AreEqual(HttpStatusCode.Created, itemResp.StatusCode);
        var item = await itemResp.Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);
        await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/checklists/{checklist.Id}/items/{item.Id}",
            new UpdateChecklistItemRequest(item.Title, IsCompleted: true)
        );

        // Move first to Done -> immediately spawns second card WITHOUT calling ProcessDueCardRequeuesAsync
        var moveBefore = DateTimeOffset.UtcNow;
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);
        var moveAfter = DateTimeOffset.UtcNow;

        var afterFirstDone = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(afterFirstDone);
        Assert.HasCount(2, afterFirstDone.Cards);

        var secondSummary = afterFirstDone.Cards.Single(c => c.Id != first.Id);
        Assert.AreEqual(todoCol.Id, secondSummary.ColumnId);
        Assert.AreEqual(CardRecurrenceMode.AfterCompletion, secondSummary.RecurrenceMode);
        Assert.IsTrue(secondSummary.RecurrenceRequeueImmediately);
        Assert.IsNull(secondSummary.NextRequeueAt);
        Assert.IsNotNull(secondSummary.DueDate);
        var minExpectedDue = CardRecurrenceHelper.CalculateAdvanceDueDate(
            CardRecurrenceFrequency.CustomDays,
            10,
            moveBefore
        );
        var maxExpectedDue = CardRecurrenceHelper.CalculateAdvanceDueDate(
            CardRecurrenceFrequency.CustomDays,
            10,
            moveAfter
        );
        Assert.IsTrue(
            secondSummary.DueDate.Value == minExpectedDue
                || secondSummary.DueDate.Value == maxExpectedDue,
            $"Expected advance due date {minExpectedDue}..{maxExpectedDue}, got {secondSummary.DueDate}."
        );

        var secondDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{secondSummary.Id}"
        );
        Assert.IsNotNull(secondDetail);
        Assert.HasCount(0, secondDetail.Assignees);
        CollectionAssert.AreEqual(new[] { roomLabel.Id }, secondDetail.LabelIds.ToArray());
        Assert.HasCount(1, secondDetail.Checklists);
        Assert.IsFalse(secondDetail.Checklists[0].Items[0].IsCompleted);

        var firstDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{first.Id}"
        );
        Assert.IsNotNull(firstDetail);
        Assert.IsTrue(firstDetail.Assignees.Any(a => a.UserId == ownerAuth.Id));

        // Reopening first card and moving it back to Done must NOT spawn a duplicate
        var reopenResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/move",
            new MoveCardRequest(todoCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, reopenResp.StatusCode);
        var reDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{first.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, reDoneResp.StatusCode);

        var afterReopenBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(afterReopenBoard);
        Assert.HasCount(2, afterReopenBoard.Cards);

        // Moving the newly spawned second card to Done DOES spawn a third card
        var secondDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{secondDetail.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, secondDoneResp.StatusCode);

        var afterSecondDone = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(afterSecondDone);
        Assert.HasCount(3, afterSecondDone.Cards);
        var third = afterSecondDone.Cards.Single(c => c.Id != first.Id && c.Id != secondDetail.Id);
        Assert.AreEqual(todoCol.Id, third.ColumnId);
        Assert.IsNotNull(third.DueDate);
    }

    [TestMethod]
    public async Task CreateCard_ImmediateWithFixedSchedule_PreservesAnchorAndBiweeklyTuesdayParity()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "biweekly-tue@example.com", "biweeklytue");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Curb Schedule", KeyPrefix: "CURB")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        // Tue Dec 22, 2026 — FixedSchedule + Immediate ON preserves Tuesday parity
        var dueTuesday = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var createResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Recycling bin to curb",
                DueDate: dueTuesday,
                RecurrenceFrequency: CardRecurrenceFrequency.Custom,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceIntervalUnit: RecurrenceIntervalUnit.Weeks,
                RecurrenceIntervalValue: 2,
                RecurrenceDaysOfWeek: 4, // Tuesday
                RecurrenceRequeueImmediately: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(created);
        Assert.AreEqual(CardRecurrenceMode.FixedSchedule, created.RecurrenceMode);
        Assert.IsTrue(created.RecurrenceRequeueImmediately);
        Assert.IsNull(created.NextRequeueAt);
        Assert.AreEqual(RecurrenceIntervalUnit.Weeks, created.RecurrenceIntervalUnit);
        Assert.AreEqual(2, created.RecurrenceIntervalValue);
        Assert.AreEqual(4, created.RecurrenceDaysOfWeek);

        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{created.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var afterBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(afterBoard);
        Assert.HasCount(2, afterBoard.Cards);
        var successor = afterBoard.Cards.Single(c => c.Id != created.Id);
        Assert.IsNotNull(successor.DueDate);
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            DateOnly.FromDateTime(successor.DueDate.Value.UtcDateTime)
        );

        // Non-pinned Weekly card due 10 days from now, completed early:
        // FixedSchedule + Immediate ON anchors to DueDate (+17d from today)
        var nonPinnedDue = DateTimeOffset.UtcNow.Date.AddDays(10);
        var nonPinnedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Weekly sync",
                DueDate: new DateTimeOffset(nonPinnedDue, TimeSpan.Zero).AddHours(12),
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, nonPinnedResp.StatusCode);
        var nonPinned = await nonPinnedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(nonPinned);

        var nonPinnedMoveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{nonPinned.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, nonPinnedMoveResp.StatusCode);

        var finalBoard = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(finalBoard);
        var weeklySuccessor = finalBoard.Cards.Single(c =>
            c.Id != created.Id && c.Id != successor.Id && c.Id != nonPinned.Id
        );
        Assert.IsNotNull(weeklySuccessor.DueDate);
        Assert.AreEqual(
            DateOnly.FromDateTime(nonPinnedDue.AddDays(7)),
            DateOnly.FromDateTime(weeklySuccessor.DueDate.Value.UtcDateTime)
        );
    }

    [TestMethod]
    public async Task ReorderLabels_AndDefaultSharedSavedView_PersistProperly()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "ux-owner@example.com", "uxowner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("UX Test Board", KeyPrefix: "UXT")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.IsGreaterThanOrEqualTo(3, board.Labels.Count);

        var reversedIds = board.Labels.Select(l => l.Id).Reverse().ToList();
        var reorderResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/labels/reorder",
            new ReorderBoardLabelsRequest(reversedIds)
        );
        Assert.AreEqual(HttpStatusCode.OK, reorderResp.StatusCode);

        var refreshed = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(refreshed);
        CollectionAssert.AreEqual(reversedIds, refreshed.Labels.Select(l => l.Id).ToList());

        // Non-shared view cannot be default
        var badViewResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest(
                "Personal Default",
                "list",
                "{}",
                IsShared: false,
                IsDefault: true
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badViewResp.StatusCode);

        // Create two shared views; setting the second as default clears the first
        var v1Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest(
                "List Default",
                "list",
                "{}",
                IsShared: true,
                IsDefault: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, v1Resp.StatusCode);
        var v1 = await v1Resp.Content.ReadFromJsonAsync<SavedBoardViewDto>();
        Assert.IsNotNull(v1);
        Assert.IsTrue(v1.IsDefault);

        var v2Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest(
                "Tree Default",
                "tree",
                "{}",
                IsShared: true,
                IsDefault: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, v2Resp.StatusCode);
        var v2 = await v2Resp.Content.ReadFromJsonAsync<SavedBoardViewDto>();
        Assert.IsNotNull(v2);
        Assert.IsTrue(v2.IsDefault);

        var afterViews = await _ownerClient.GetFromJsonAsync<List<SavedBoardViewDto>>(
            $"/api/boards/{board.Id}/views"
        );
        Assert.IsNotNull(afterViews);
        Assert.AreEqual(v2.Id, afterViews.Single(v => v.IsDefault).Id);
        Assert.IsFalse(afterViews.Single(v => v.Id == v1.Id).IsDefault);
    }

    [TestMethod]
    public async Task CardRecurrence_FixedSchedule_UpdatingDueDateRecalculatesNextRequeueAt_WithoutRearmingRequeuedHistory()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "fixed-anchor@example.com", "fixedanchor");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Anchor Schedule", KeyPrefix: "ANCH")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);
        var firstTuesday = today.AddDays(3);
        while (firstTuesday.DayOfWeek != DayOfWeek.Tuesday)
        {
            firstTuesday = firstTuesday.AddDays(1);
        }
        var secondTuesday = firstTuesday.AddDays(7);
        var firstDue = new DateTimeOffset(
            firstTuesday.Year,
            firstTuesday.Month,
            firstTuesday.Day,
            12,
            0,
            0,
            TimeSpan.Zero
        );
        var secondDue = new DateTimeOffset(
            secondTuesday.Year,
            secondTuesday.Month,
            secondTuesday.Day,
            12,
            0,
            0,
            TimeSpan.Zero
        );

        // 1. Calendar-pinned FixedSchedule (every 2 weeks on Tuesday)
        var createPinnedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Recycling pickup",
                DueDate: firstDue,
                RecurrenceFrequency: CardRecurrenceFrequency.Biweekly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceDaysOfWeek: 4
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createPinnedResp.StatusCode);
        var pinned = await createPinnedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(pinned);
        Assert.IsNotNull(pinned.NextRequeueAt);
        var initialPinnedNext = DateOnly.FromDateTime(pinned.NextRequeueAt.Value.UtcDateTime);
        Assert.AreEqual(firstTuesday.AddDays(14), initialPinnedNext);

        // Update only DueDate (+7 days) without changing recurrence fields
        var updatePinnedResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{pinned.Id}",
            new UpdateCardRequest(
                Title: pinned.Title,
                DueDate: secondDue,
                RecurrenceFrequency: pinned.RecurrenceFrequency,
                RecurrenceIntervalDays: pinned.RecurrenceIntervalDays,
                RecurrenceMode: pinned.RecurrenceMode,
                RecurrenceTargetColumnId: pinned.RecurrenceTargetColumnId,
                RecurrenceResetChecklists: pinned.RecurrenceResetChecklists,
                RecurrenceIntervalUnit: pinned.RecurrenceIntervalUnit,
                RecurrenceIntervalValue: pinned.RecurrenceIntervalValue,
                RecurrenceDaysOfWeek: pinned.RecurrenceDaysOfWeek,
                RecurrenceDayOfMonth: pinned.RecurrenceDayOfMonth
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updatePinnedResp.StatusCode);
        var updatedPinned = await updatePinnedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(updatedPinned);
        Assert.IsNotNull(updatedPinned.NextRequeueAt);
        Assert.AreEqual(
            secondTuesday.AddDays(14),
            DateOnly.FromDateTime(updatedPinned.NextRequeueAt.Value.UtcDateTime)
        );
        Assert.AreEqual(
            initialPinnedNext.AddDays(7),
            DateOnly.FromDateTime(updatedPinned.NextRequeueAt.Value.UtcDateTime)
        );

        // 2. Non-pinned FixedSchedule (Biweekly with daysOfWeekMask = 0) with future DueDate
        var createUnpinnedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Filter swap",
                DueDate: firstDue,
                RecurrenceFrequency: CardRecurrenceFrequency.Biweekly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceDaysOfWeek: 0
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createUnpinnedResp.StatusCode);
        var unpinned = await createUnpinnedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(unpinned);
        Assert.IsNotNull(unpinned.NextRequeueAt);
        Assert.AreEqual(
            firstTuesday.AddDays(14),
            DateOnly.FromDateTime(unpinned.NextRequeueAt.Value.UtcDateTime)
        );

        var updateUnpinnedResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{unpinned.Id}",
            new UpdateCardRequest(
                Title: unpinned.Title,
                DueDate: secondDue,
                RecurrenceFrequency: unpinned.RecurrenceFrequency,
                RecurrenceIntervalDays: unpinned.RecurrenceIntervalDays,
                RecurrenceMode: unpinned.RecurrenceMode,
                RecurrenceTargetColumnId: unpinned.RecurrenceTargetColumnId,
                RecurrenceResetChecklists: unpinned.RecurrenceResetChecklists,
                RecurrenceIntervalUnit: unpinned.RecurrenceIntervalUnit,
                RecurrenceIntervalValue: unpinned.RecurrenceIntervalValue,
                RecurrenceDaysOfWeek: unpinned.RecurrenceDaysOfWeek,
                RecurrenceDayOfMonth: unpinned.RecurrenceDayOfMonth
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateUnpinnedResp.StatusCode);
        var updatedUnpinned = await updateUnpinnedResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(updatedUnpinned);
        Assert.IsNotNull(updatedUnpinned.NextRequeueAt);
        Assert.AreEqual(
            secondTuesday.AddDays(14),
            DateOnly.FromDateTime(updatedUnpinned.NextRequeueAt.Value.UtcDateTime)
        );

        // 3. Move to Done, trigger /requeue, then edit historical completed card -> NextRequeueAt stays null
        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{pinned.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var requeueResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{pinned.Id}/requeue",
            new { }
        );
        Assert.AreEqual(HttpStatusCode.OK, requeueResp.StatusCode);

        var editHistoryResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{pinned.Id}",
            new UpdateCardRequest(
                Title: "Recycling pickup (completed note)",
                DueDate: firstDue,
                RecurrenceFrequency: updatedPinned.RecurrenceFrequency,
                RecurrenceIntervalDays: updatedPinned.RecurrenceIntervalDays,
                RecurrenceMode: updatedPinned.RecurrenceMode,
                RecurrenceTargetColumnId: updatedPinned.RecurrenceTargetColumnId,
                RecurrenceResetChecklists: updatedPinned.RecurrenceResetChecklists,
                RecurrenceIntervalUnit: updatedPinned.RecurrenceIntervalUnit,
                RecurrenceIntervalValue: updatedPinned.RecurrenceIntervalValue,
                RecurrenceDaysOfWeek: updatedPinned.RecurrenceDaysOfWeek,
                RecurrenceDayOfMonth: updatedPinned.RecurrenceDayOfMonth
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, editHistoryResp.StatusCode);
        var historyCard = await editHistoryResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(historyCard);
        Assert.AreEqual(doneCol.Id, historyCard.ColumnId);
        Assert.IsNotNull(historyCard.LastRequeuedAt);
        Assert.IsNull(historyCard.NextRequeueAt);
    }

    [TestMethod]
    public async Task BoardTimeZone_SchedulesRequeueAtLocalStartOfDay_AndRecomputesWhenChanged()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "tz-owner@example.com", "tzowner");

        // Reject invalid timezone IDs on create
        var badResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Bad TZ", KeyPrefix: "BTZ", TimeZoneId: "Mars/Olympus_Mons")
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badResp.StatusCode);

        // Create board with explicit America/Denver timezone
        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Denver Chores", KeyPrefix: "DEN", TimeZoneId: "America/Denver")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.AreEqual("America/Denver", board.TimeZoneId);

        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var targetDue = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

        var cardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Take out bins",
                DueDate: targetDue,
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceIntervalDays: 7,
                RecurrenceIntervalUnit: RecurrenceIntervalUnit.Weeks,
                RecurrenceIntervalValue: 1,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: false
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, cardResp.StatusCode);
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card?.NextRequeueAt);

        var denverTz = TimeZoneInfo.FindSystemTimeZoneById("America/Denver");
        var denverLocal = TimeZoneInfo.ConvertTime(card.NextRequeueAt.Value, denverTz);
        Assert.AreEqual(TimeSpan.Zero, denverLocal.TimeOfDay);
        var expectedLocalDate = DateOnly.FromDateTime(denverLocal.DateTime);

        // Switch project timezone to America/New_York -> pending NextRequeueAt shifts to NY 00:00
        var updateBoardResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}",
            new UpdateBoardRequest(
                "Denver Chores",
                KeyPrefix: "DEN",
                TimeZoneId: "America/New_York"
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateBoardResp.StatusCode);
        var updatedBoard = await updateBoardResp.Content.ReadFromJsonAsync<BoardSummaryDto>();
        Assert.IsNotNull(updatedBoard);
        Assert.AreEqual("America/New_York", updatedBoard.TimeZoneId);

        var refreshedCard = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(refreshedCard?.NextRequeueAt);
        var nyTz = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var nyLocal = TimeZoneInfo.ConvertTime(refreshedCard.NextRequeueAt.Value, nyTz);
        Assert.AreEqual(expectedLocalDate, DateOnly.FromDateTime(nyLocal.DateTime));
        Assert.AreEqual(TimeSpan.Zero, nyLocal.TimeOfDay);
    }

    [TestMethod]
    public async Task CardRecurrence_MonthlyOrdinalWeekdayAndLastDayOfMonth_AdvanceCorrectly()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "monthly-pat@example.com", "monthlypat");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Monthly Chores", KeyPrefix: "MTH")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        // 1. 1st Sunday of the month (Jan 3, 2027 -> Feb 7, 2027)
        var janFirstSunday = new DateTimeOffset(2027, 1, 3, 12, 0, 0, TimeSpan.Zero);
        var createFirstSunResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Replace HVAC filter",
                DueDate: janFirstSunday,
                RecurrenceFrequency: CardRecurrenceFrequency.Monthly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: true,
                RecurrenceMonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinal.First,
                RecurrenceMonthlyDayType: RecurrenceMonthlyDayType.Sunday
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createFirstSunResp.StatusCode);
        var firstSunCard = await createFirstSunResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(firstSunCard);
        Assert.AreEqual(
            RecurrenceMonthlyPattern.OrdinalWeekday,
            firstSunCard.RecurrenceMonthlyPattern
        );
        Assert.AreEqual(RecurrenceMonthlyOrdinal.First, firstSunCard.RecurrenceMonthlyOrdinal);
        Assert.AreEqual(RecurrenceMonthlyDayType.Sunday, firstSunCard.RecurrenceMonthlyDayType);

        var moveSunResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{firstSunCard.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveSunResp.StatusCode);

        var boardAfterSun = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterSun);
        var nextSunCard = boardAfterSun.Cards.Single(c => c.Id != firstSunCard.Id);
        Assert.AreEqual(
            new DateOnly(2027, 2, 7),
            DateOnly.FromDateTime(nextSunCard.DueDate!.Value.UtcDateTime)
        );
        Assert.AreEqual(
            RecurrenceMonthlyPattern.OrdinalWeekday,
            nextSunCard.RecurrenceMonthlyPattern
        );
        Assert.AreEqual(RecurrenceMonthlyOrdinal.First, nextSunCard.RecurrenceMonthlyOrdinal);
        Assert.AreEqual(RecurrenceMonthlyDayType.Sunday, nextSunCard.RecurrenceMonthlyDayType);

        // 2. Last day of the month (Jan 31, 2027 -> Feb 28, 2027 -> Mar 31, 2027)
        var janLastDay = new DateTimeOffset(2027, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var createLastDayResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Month-end budget review",
                DueDate: janLastDay,
                RecurrenceFrequency: CardRecurrenceFrequency.Monthly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: true,
                RecurrenceMonthlyPattern: RecurrenceMonthlyPattern.LastDayOfMonth
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createLastDayResp.StatusCode);
        var lastDayCard = await createLastDayResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(lastDayCard);
        Assert.AreEqual(
            RecurrenceMonthlyPattern.LastDayOfMonth,
            lastDayCard.RecurrenceMonthlyPattern
        );

        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{lastDayCard.Id}/move",
                new MoveCardRequest(doneCol.Id)
            )
        ).EnsureSuccessStatusCode();

        var boardAfterFeb = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterFeb);
        var febCard = boardAfterFeb.Cards.Single(c =>
            c.Title == "Month-end budget review" && c.Id != lastDayCard.Id
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 28),
            DateOnly.FromDateTime(febCard.DueDate!.Value.UtcDateTime)
        );

        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{febCard.Id}/move",
                new MoveCardRequest(doneCol.Id)
            )
        ).EnsureSuccessStatusCode();

        var boardAfterMar = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardAfterMar);
        var marCard = boardAfterMar.Cards.Single(c =>
            c.Title == "Month-end budget review" && c.Id != lastDayCard.Id && c.Id != febCard.Id
        );
        Assert.AreEqual(
            new DateOnly(2027, 3, 31),
            DateOnly.FromDateTime(marCard.DueDate!.Value.UtcDateTime)
        );
    }

    [TestMethod]
    public async Task TimelineViewFeatureFlag_PersistsNormalizesDefaultView_AndSavedViewsAcceptTimeline()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "timeline-flag@example.com", "timelineflag");

        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                "No Timeline Board",
                KeyPrefix: "NTL",
                FeatureSettings: BoardFeatureSettingsDto.FullDefault with
                {
                    TimelineView = false,
                    DefaultViewMode = "timeline",
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(created);
        Assert.IsNotNull(created.FeatureSettings);
        Assert.IsFalse(created.FeatureSettings.TimelineView);
        Assert.IsNull(created.FeatureSettings.DefaultViewMode);

        var fetched = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{created.Id}"
        );
        Assert.IsNotNull(fetched);
        Assert.IsFalse(fetched.FeatureSettings!.TimelineView);
        Assert.IsNull(fetched.FeatureSettings.DefaultViewMode);

        var listed = await _ownerClient.GetFromJsonAsync<List<BoardSummaryDto>>("/api/boards");
        Assert.IsNotNull(listed);
        var summary = listed.Single(b => b.Id == created.Id);
        Assert.IsFalse(summary.FeatureSettings!.TimelineView);

        var enableResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{created.Id}",
            new UpdateBoardRequest(
                Title: created.Title,
                Description: created.Description,
                KeyPrefix: created.KeyPrefix,
                Icon: created.Icon,
                AccentColor: created.AccentColor,
                BackgroundType: created.BackgroundType,
                BackgroundValue: created.BackgroundValue,
                DefaultCardDensity: created.DefaultCardDensity,
                FeatureSettings: created.FeatureSettings with
                {
                    TimelineView = true,
                    DefaultViewMode = "timeline",
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, enableResp.StatusCode);
        var updated = await enableResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(updated);
        Assert.IsTrue(updated.FeatureSettings!.TimelineView);
        Assert.AreEqual("timeline", updated.FeatureSettings.DefaultViewMode);

        var savedViewResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{created.Id}/views",
            new CreateSavedBoardViewRequest("Release Timeline", "timeline", "{}", IsShared: true)
        );
        Assert.AreEqual(HttpStatusCode.Created, savedViewResp.StatusCode);
        var savedView = await savedViewResp.Content.ReadFromJsonAsync<SavedBoardViewDto>();
        Assert.IsNotNull(savedView);
        Assert.AreEqual("timeline", savedView.ViewMode);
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
