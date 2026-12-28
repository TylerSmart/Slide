using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Ordering;
using App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class CardsIntegrationTests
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
    public async Task CardLifecycle_KeysOrderingStageCompletedAtAndActivity_WorkCorrectly()
    {
        var auth = await RegisterAndAuthenticateAsync(_client, "cards1@example.com", "cardsuser1");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Release Tracker", KeyPrefix: "REL", CreateDefaultColumns: true)
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns[0];
        var activeCol = board.Columns[1];
        var doneCol = board.Columns[3];
        var featureLabel = board.Labels.First(l => l.Name == "Feature");

        // Create card 1 at bottom, card 2 at top
        var c1Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: backlogCol.Id,
                Title: "First Card",
                DescriptionMarkdown: "## Details",
                Priority: CardPriority.High,
                StartDate: DateTimeOffset.UtcNow.AddDays(-1),
                DueDate: DateTimeOffset.UtcNow.AddDays(3),
                StoryPoints: 3.5m,
                CoverColor: "#2563eb",
                LabelIds: [featureLabel.Id],
                AssigneeIds: [auth.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, c1Resp.StatusCode);
        var c1 = await c1Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c1);
        Assert.AreEqual("REL-1", c1.CardKey);
        Assert.AreEqual(1, c1.CardNumber);
        Assert.IsNull(c1.CompletedAt);
        Assert.HasCount(1, c1.Assignees);

        var c2Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: backlogCol.Id,
                Title: "Urgent Top Card",
                Priority: CardPriority.Urgent,
                InsertAtTop: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, c2Resp.StatusCode);
        var c2 = await c2Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c2);
        Assert.AreEqual("REL-2", c2.CardKey);
        Assert.IsLessThan(0, string.CompareOrdinal(c2.Position, c1.Position));

        // Fetch by CardKey
        var byKey = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/by-key/rel-1"
        );
        Assert.IsNotNull(byKey);
        Assert.AreEqual(c1.Id, byKey.Id);

        // Move c1 to Done -> CompletedAt set & activity logged
        var moveToDoneResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveToDoneResp.StatusCode);
        var movedDone = await moveToDoneResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(movedDone);
        Assert.IsNotNull(movedDone.CompletedAt);

        // Move c1 back to Active -> CompletedAt cleared
        var moveToActiveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/move",
            new MoveCardRequest(activeCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveToActiveResp.StatusCode);
        var movedActive = await moveToActiveResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(movedActive);
        Assert.IsNull(movedActive.CompletedAt);

        // Verify transitions recorded in CardActivity
        var detail = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c1.Id}"
        );
        Assert.IsNotNull(detail);
        var moveActivities = detail
            .Activities.Where(a => a.EventType == CardActivityType.Moved)
            .ToList();
        Assert.HasCount(2, moveActivities);
        Assert.IsTrue(
            moveActivities.Any(a =>
                a.FromStage == ColumnStage.Backlog && a.ToStage == ColumnStage.Done
            )
        );
        Assert.IsTrue(
            moveActivities.Any(a =>
                a.FromStage == ColumnStage.Done && a.ToStage == ColumnStage.Active
            )
        );
    }

    [TestMethod]
    public async Task WipLimits_StrictBlocksOverLimit_SoftWarnsButAllows()
    {
        await RegisterAndAuthenticateAsync(_client, "wip@example.com", "wipuser");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("WIP Board", CreateDefaultColumns: true)
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var strictCol = board.Columns[2]; // In Progress
        var sourceCol = board.Columns[0]; // Backlog

        // Enable strict WIP limit of 1 on In Progress
        var updateColResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/columns/{strictCol.Id}",
            new UpdateBoardColumnRequest(
                strictCol.Title,
                strictCol.Stage,
                strictCol.Color,
                strictCol.Icon,
                WipLimit: 1,
                EnforceWipLimit: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateColResp.StatusCode);

        // First card succeeds
        var firstResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(strictCol.Id, Title: "Slot 1")
        );
        Assert.AreEqual(HttpStatusCode.Created, firstResp.StatusCode);

        // Second card directly in strict column fails -> 400
        var secondResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(strictCol.Id, Title: "Slot 2 Blocked")
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, secondResp.StatusCode);

        // Moving a card from Backlog into full strict column fails -> 400
        var backlogCardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(sourceCol.Id, Title: "Backlog Card")
        );
        var backlogCard = await backlogCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(backlogCard);

        var blockedMoveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{backlogCard.Id}/move",
            new MoveCardRequest(strictCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, blockedMoveResp.StatusCode);

        // Disable strict enforcement (soft WIP limit = 1) -> move succeeds
        await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/columns/{strictCol.Id}",
            new UpdateBoardColumnRequest(
                strictCol.Title,
                strictCol.Stage,
                strictCol.Color,
                strictCol.Icon,
                WipLimit: 1,
                EnforceWipLimit: false
            )
        );
        var softMoveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{backlogCard.Id}/move",
            new MoveCardRequest(strictCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, softMoveResp.StatusCode);
    }

    [TestMethod]
    public async Task ChecklistsCommentsArchiveAndDelete_WorkEndToEndAndEnforceAccess()
    {
        await RegisterAndAuthenticateAsync(_client, "cards2@example.com", "cardsuser2");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Details Board")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var cardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(board.Columns[0].Id, Title: "Checklist & Comments Card")
        );
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        // Checklists & items
        var checklistResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists",
            new CreateChecklistRequest("Definition of Done")
        );
        Assert.AreEqual(HttpStatusCode.Created, checklistResp.StatusCode);
        var checklist = await checklistResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);

        var itemResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Write integration tests")
        );
        Assert.AreEqual(HttpStatusCode.Created, itemResp.StatusCode);
        var item = await itemResp.Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);

        var toggleItemResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists/{checklist.Id}/items/{item.Id}",
            new UpdateChecklistItemRequest("Write integration tests", IsCompleted: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, toggleItemResp.StatusCode);

        // Comments
        var commentResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/comments",
            new CreateCommentRequest("Looks good!")
        );
        Assert.AreEqual(HttpStatusCode.Created, commentResp.StatusCode);
        var comment = await commentResp.Content.ReadFromJsonAsync<CardCommentDto>();
        Assert.IsNotNull(comment);

        var editCommentResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/comments/{comment.Id}",
            new UpdateCommentRequest("Looks great!")
        );
        Assert.AreEqual(HttpStatusCode.OK, editCommentResp.StatusCode);
        var editedComment = await editCommentResp.Content.ReadFromJsonAsync<CardCommentDto>();
        Assert.IsNotNull(editedComment);
        Assert.IsTrue(editedComment.IsEdited);
        Assert.AreEqual("Looks great!", editedComment.BodyMarkdown);

        // Cross-user cannot read or mutate card -> 403
        using var otherClient = _factory.CreateClient();
        await RegisterAndAuthenticateAsync(otherClient, "intruder@example.com", "intruder");
        Assert.AreEqual(
            HttpStatusCode.Forbidden,
            (await otherClient.GetAsync($"/api/boards/{board.Id}/cards/{card.Id}")).StatusCode
        );

        // Archive, list archived, restore, permanent delete
        var archiveResp = await _client.PostAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/archive",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, archiveResp.StatusCode);

        var archivedList = await _client.GetFromJsonAsync<List<CardSummaryDto>>(
            $"/api/boards/{board.Id}/cards/archived"
        );
        Assert.IsNotNull(archivedList);
        Assert.HasCount(1, archivedList);

        var restoreResp = await _client.PostAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/restore",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, restoreResp.StatusCode);

        var deleteResp = await _client.DeleteAsync($"/api/boards/{board.Id}/cards/{card.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var getAfterDeleteResp = await _client.GetAsync($"/api/boards/{board.Id}/cards/{card.Id}");
        Assert.AreEqual(HttpStatusCode.NotFound, getAfterDeleteResp.StatusCode);
    }

    [TestMethod]
    public async Task CardColumnEnteredAt_PreservedOnReorderAndUpdatedOnColumnChange()
    {
        await RegisterAndAuthenticateAsync(_client, "colage@example.com", "colageuser");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                "Column Aging Board",
                KeyPrefix: "AGE",
                CreateDefaultColumns: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns[0];
        var activeCol = board.Columns[1];

        var firstResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: backlogCol.Id, Title: "First Card")
        );
        Assert.AreEqual(HttpStatusCode.Created, firstResp.StatusCode);
        var first = await firstResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(first);
        Assert.IsNotNull(first.ColumnEnteredAt);

        var secondResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: backlogCol.Id, Title: "Second Card")
        );
        Assert.AreEqual(HttpStatusCode.Created, secondResp.StatusCode);
        var second = await secondResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(second);
        var initialEnteredAt = second.ColumnEnteredAt;
        Assert.IsNotNull(initialEnteredAt);

        await Task.Delay(25);

        // Reorder within same column must preserve ColumnEnteredAt
        var reorderResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{second.Id}/move",
            new MoveCardRequest(TargetColumnId: backlogCol.Id, AfterCardId: first.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, reorderResp.StatusCode);
        var reordered = await reorderResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(reordered);
        Assert.AreEqual(initialEnteredAt.Value, reordered.ColumnEnteredAt);

        await Task.Delay(25);

        // Moving to a different column must advance ColumnEnteredAt
        var moveColResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{second.Id}/move",
            new MoveCardRequest(TargetColumnId: activeCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveColResp.StatusCode);
        var moved = await moveColResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(moved);
        Assert.IsNotNull(moved.ColumnEnteredAt);
        Assert.IsTrue(
            moved.ColumnEnteredAt.Value > initialEnteredAt.Value,
            $"Expected ColumnEnteredAt ({moved.ColumnEnteredAt}) > initial ({initialEnteredAt})."
        );

        var boardDetail = await _client.GetFromJsonAsync<BoardDetailDto>($"/api/boards/{board.Id}");
        Assert.IsNotNull(boardDetail);
        var boardCard = boardDetail.Cards.Single(c => c.Id == second.Id);
        Assert.AreEqual(moved.ColumnEnteredAt, boardCard.ColumnEnteredAt);

        var detailAfterMove = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{second.Id}"
        );
        Assert.IsNotNull(detailAfterMove);
        Assert.AreEqual(moved.ColumnEnteredAt, detailAfterMove.ColumnEnteredAt);
    }

    [TestMethod]
    public async Task UpdateCard_RecordsDetailedFieldChangesInActivity_AndSkipsNoOpSaves()
    {
        var auth = await RegisterAndAuthenticateAsync(
            _client,
            "activity@example.com",
            "activityuser"
        );

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                "Activity Diff Board",
                KeyPrefix: "ACT",
                CreateDefaultColumns: true
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        var labelResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/labels",
            new CreateBoardLabelRequest("Regression", "#ef4444")
        );
        Assert.AreEqual(HttpStatusCode.Created, labelResp.StatusCode);
        var label = await labelResp.Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(label);

        var fieldResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/custom-fields",
            new CreateBoardCustomFieldRequest(
                "Impact",
                CustomFieldType.Dropdown,
                ["Low", "High", "Critical"]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, fieldResp.StatusCode);
        var customField = await fieldResp.Content.ReadFromJsonAsync<BoardCustomFieldDto>();
        Assert.IsNotNull(customField);

        var createCardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(ColumnId: col.Id, Title: "Initial Card")
        );
        Assert.AreEqual(HttpStatusCode.Created, createCardResp.StatusCode);
        var card = await createCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        Assert.HasCount(1, card.Activities);

        var dueMidday = new DateTimeOffset(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);
        var updateResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest(
                Title: "Updated Card",
                DescriptionMarkdown: "Added scope notes",
                Priority: CardPriority.High,
                DueDate: dueMidday,
                StoryPoints: 5m,
                LabelIds: [label.Id],
                AssigneeIds: []
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);
        var afterMultiEdit = await updateResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(afterMultiEdit);
        Assert.HasCount(2, afterMultiEdit.Activities);

        var multiActivity = afterMultiEdit.Activities.First(a =>
            a.EventType == CardActivityType.Updated
        );
        Assert.DoesNotContain(
            "Updated details on",
            multiActivity.Summary,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.Contains("Title: \"Initial Card\" -> \"Updated Card\"", multiActivity.Summary);
        Assert.Contains("Description added", multiActivity.Summary);
        Assert.Contains("Priority: None -> High", multiActivity.Summary);
        Assert.Contains("Due date: set to Jul 20, 2026", multiActivity.Summary);
        Assert.Contains("Story points: set to 5", multiActivity.Summary);
        Assert.Contains("Added label Regression", multiActivity.Summary);

        Assert.IsNotNull(multiActivity.Changes);
        var titleDiff = multiActivity.Changes.Single(c => c.Field == "Title");
        Assert.AreEqual("Initial Card", titleDiff.OldValue);
        Assert.AreEqual("Updated Card", titleDiff.NewValue);
        Assert.AreEqual("field", titleDiff.Kind);

        var descDiff = multiActivity.Changes.Single(c => c.Field == "Description");
        Assert.AreEqual("text", descDiff.Kind);
        Assert.IsNull(descDiff.OldValue);
        Assert.AreEqual("Added scope notes", descDiff.NewValue);

        var prioDiff = multiActivity.Changes.Single(c => c.Field == "Priority");
        Assert.AreEqual("None", prioDiff.OldValue);
        Assert.AreEqual("High", prioDiff.NewValue);

        var dueDiff = multiActivity.Changes.Single(c => c.Field == "Due date");
        Assert.IsNull(dueDiff.OldValue);
        Assert.AreEqual("Jul 20, 2026", dueDiff.NewValue);

        var pointsDiff = multiActivity.Changes.Single(c => c.Field == "Story points");
        Assert.IsNull(pointsDiff.OldValue);
        Assert.AreEqual("5", pointsDiff.NewValue);

        var labelDiff = multiActivity.Changes.Single(c => c.Field == "Labels");
        Assert.AreEqual("list", labelDiff.Kind);
        Assert.IsNotNull(labelDiff.Added);
        CollectionAssert.Contains(labelDiff.Added.ToArray(), "Regression");

        // Saving again with identical effective values (including same UTC calendar date) adds zero activity rows.
        var noOpResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest(
                Title: "  Updated Card  ",
                DescriptionMarkdown: "Added scope notes",
                Priority: CardPriority.High,
                DueDate: new DateTimeOffset(2026, 7, 20, 0, 0, 0, TimeSpan.Zero),
                StoryPoints: 5.0m,
                LabelIds: [label.Id],
                AssigneeIds: []
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, noOpResp.StatusCode);
        var afterNoOp = await noOpResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(afterNoOp);
        Assert.HasCount(2, afterNoOp.Activities);

        // Assignee-only update logs Assigned activity type with username and structured diff.
        var assignResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest(
                Title: "Updated Card",
                DescriptionMarkdown: "Added scope notes",
                Priority: CardPriority.High,
                DueDate: dueMidday,
                StoryPoints: 5m,
                LabelIds: [label.Id],
                AssigneeIds: [auth.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, assignResp.StatusCode);
        var afterAssign = await assignResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(afterAssign);
        Assert.HasCount(3, afterAssign.Activities);
        var assignActivity = afterAssign.Activities.First(a =>
            a.EventType == CardActivityType.Assigned
        );
        Assert.AreEqual("Assigned activityuser", assignActivity.Summary);
        Assert.IsNotNull(assignActivity.Changes);
        var assigneeListDiff = assignActivity.Changes.Single(c => c.Field == "Assignees");
        Assert.AreEqual("list", assigneeListDiff.Kind);
        CollectionAssert.Contains(assigneeListDiff.Added!.ToArray(), "activityuser");

        // Description update records both actual old and new text.
        var descUpdateResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest(
                Title: "Updated Card",
                DescriptionMarkdown: "Revised scope notes",
                Priority: CardPriority.High,
                DueDate: dueMidday,
                StoryPoints: 5m,
                LabelIds: [label.Id],
                AssigneeIds: [auth.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, descUpdateResp.StatusCode);

        // Move card to another column records Status before -> after diff.
        var targetCol = board.Columns[1];
        var moveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/move",
            new MoveCardRequest(TargetColumnId: targetCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        // Custom field updates log specific field diffs and skip no-op saves.
        var cfSetResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/custom-fields",
            new SetCardCustomFieldValuesRequest([
                new SetCardCustomFieldValueItem(customField.Id, TextValue: "High"),
            ])
        );
        Assert.AreEqual(HttpStatusCode.OK, cfSetResp.StatusCode);

        var cfNoOpResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/custom-fields",
            new SetCardCustomFieldValuesRequest([
                new SetCardCustomFieldValueItem(customField.Id, TextValue: "High"),
            ])
        );
        Assert.AreEqual(HttpStatusCode.OK, cfNoOpResp.StatusCode);

        // Bulk label removal logs actual label name and structured removed list.
        var bulkResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                CardIds: [card.Id],
                Action: BulkCardActionType.RemoveLabel,
                LabelId: label.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, bulkResp.StatusCode);

        var finalCard = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(finalCard);
        Assert.HasCount(7, finalCard.Activities);

        var revisedDescAct = finalCard.Activities.First(a =>
            a.EventType == CardActivityType.Updated
            && a.Changes is { Count: 1 }
            && a.Changes[0].Field == "Description"
        );
        Assert.AreEqual("Added scope notes", revisedDescAct.Changes![0].OldValue);
        Assert.AreEqual("Revised scope notes", revisedDescAct.Changes[0].NewValue);

        var movedAct = finalCard.Activities.First(a => a.EventType == CardActivityType.Moved);
        Assert.IsNotNull(movedAct.Changes);
        var statusDiff = movedAct.Changes.Single(c => c.Field == "Status");
        Assert.AreEqual(col.Title, statusDiff.OldValue);
        Assert.AreEqual(targetCol.Title, statusDiff.NewValue);

        var cfAct = finalCard.Activities.Single(a =>
            a.EventType == CardActivityType.CustomFieldUpdated
        );
        Assert.AreEqual("Impact: set to High", cfAct.Summary);
        Assert.IsNotNull(cfAct.Changes);
        Assert.IsNull(cfAct.Changes[0].OldValue);
        Assert.AreEqual("High", cfAct.Changes[0].NewValue);

        var bulkAct = finalCard.Activities.Single(a =>
            a.EventType == CardActivityType.LabelChanged
        );
        Assert.AreEqual($"Bulk removed label Regression from {card.CardKey}", bulkAct.Summary);
        Assert.IsNotNull(bulkAct.Changes);
        CollectionAssert.Contains(bulkAct.Changes[0].Removed!.ToArray(), "Regression");
    }

    [TestMethod]
    public async Task FractionalIndex_DeepSameGapInserts_AutomaticallyRebalanceContainer()
    {
        await RegisterAndAuthenticateAsync(_client, "rebalance@example.com", "rebaluser");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Rebalance Board", KeyPrefix: "REB")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        var bottomCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(col.Id, Title: "Bottom Anchor")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var topCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(col.Id, Title: "Top Anchor", InsertAtTop: true)
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(bottomCard);
        Assert.IsNotNull(topCard);

        // Seed a couple of intermediate cards using valid before->after ordering (beforeId precedes afterId)
        var midCard1 = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(col.Id, Title: "Mid-1")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(midCard1);
        var moveMid1Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{midCard1.Id}/move",
            new MoveCardRequest(
                TargetColumnId: col.Id,
                BeforeCardId: topCard.Id,
                AfterCardId: bottomCard.Id
            )
        );
        moveMid1Resp.EnsureSuccessStatusCode();

        // Simulate a container that has accumulated a 65-character legal fractional index key
        // between topCard and midCard1 so the next insert into that gap crosses RebalanceThreshold (64).
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbTop = await db.Cards.FirstAsync(c => c.Id == topCard.Id);
            var dbMid = await db.Cards.FirstAsync(c => c.Id == midCard1.Id);
            var dbBottom = await db.Cards.FirstAsync(c => c.Id == bottomCard.Id);
            dbTop.Position = "F";
            dbMid.Position = "F" + new string('0', 63) + "1";
            dbBottom.Position = "Z";
            await db.SaveChangesAsync();
        }

        var triggerCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(col.Id, Title: "Trigger Rebalance")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(triggerCard);
        var triggerMoveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{triggerCard.Id}/move",
            new MoveCardRequest(
                TargetColumnId: col.Id,
                BeforeCardId: topCard.Id,
                AfterCardId: midCard1.Id
            )
        );
        triggerMoveResp.EnsureSuccessStatusCode();

        var reloaded = await _client.GetFromJsonAsync<BoardDetailDto>($"/api/boards/{board.Id}");
        Assert.IsNotNull(reloaded);
        var orderedCards = reloaded
            .Cards.Where(c => c.ColumnId == col.Id)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();

        Assert.HasCount(4, orderedCards);
        Assert.AreEqual(topCard.Id, orderedCards[0].Id);
        Assert.AreEqual(triggerCard.Id, orderedCards[1].Id);
        Assert.AreEqual(midCard1.Id, orderedCards[2].Id);
        Assert.AreEqual(bottomCard.Id, orderedCards[3].Id);
        Assert.IsTrue(
            orderedCards.All(c => c.Position.Length <= 4),
            $"Expected rebalanced positions <= 4 chars, max was {orderedCards.Max(c => c.Position.Length)}"
        );
    }

    [TestMethod]
    public async Task CardActivitiesAndArchived_SupportPagination_AndConcurrentCardCreationIsAtomic()
    {
        await RegisterAndAuthenticateAsync(_client, "paging@example.com", "paginguser");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Paging Board", KeyPrefix: "PAG")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        // Concurrent creation allocates unique sequential CardNumbers
        var createTasks = Enumerable
            .Range(0, 6)
            .Select(i =>
                _client.PostAsJsonAsync(
                    $"/api/boards/{board.Id}/cards",
                    new CreateCardRequest(col.Id, Title: $"Parallel {i}")
                )
            )
            .ToArray();
        var responses = await Task.WhenAll(createTasks);
        var createdCards = new List<CardDetailDto>();
        foreach (var r in responses)
        {
            r.EnsureSuccessStatusCode();
            createdCards.Add((await r.Content.ReadFromJsonAsync<CardDetailDto>())!);
        }
        Assert.AreEqual(6, createdCards.Select(c => c.CardNumber).Distinct().Count());
        CollectionAssert.AreEquivalent(
            new[] { 1, 2, 3, 4, 5, 6 },
            createdCards.Select(c => c.CardNumber).ToArray()
        );

        // Archive 4 cards and verify archived pagination headers + slice
        foreach (var card in createdCards.Take(4))
        {
            (
                await _client.PostAsync($"/api/boards/{board.Id}/cards/{card.Id}/archive", null)
            ).EnsureSuccessStatusCode();
        }

        var archivedPageResp = await _client.GetAsync(
            $"/api/boards/{board.Id}/cards/archived?skip=1&take=2"
        );
        Assert.AreEqual(HttpStatusCode.OK, archivedPageResp.StatusCode);
        Assert.AreEqual("4", archivedPageResp.Headers.GetValues("X-Total-Count").Single());
        Assert.AreEqual("true", archivedPageResp.Headers.GetValues("X-Has-More").Single());
        var archivedSlice = await archivedPageResp.Content.ReadFromJsonAsync<CardSummaryDto[]>();
        Assert.IsNotNull(archivedSlice);
        Assert.HasCount(2, archivedSlice);

        // Edit remaining card 4 times and paginate activities
        var target = createdCards[4];
        for (var i = 1; i <= 4; i++)
        {
            (
                await _client.PutAsJsonAsync(
                    $"/api/boards/{board.Id}/cards/{target.Id}",
                    new UpdateCardRequest(
                        Title: $"Updated {i}",
                        Priority: CardPriority.Medium,
                        LabelIds: [],
                        AssigneeIds: []
                    )
                )
            ).EnsureSuccessStatusCode();
        }

        var actPage = await _client.GetFromJsonAsync<CardActivitiesPageDto>(
            $"/api/boards/{board.Id}/cards/{target.Id}/activities?skip=1&take=2"
        );
        Assert.IsNotNull(actPage);
        Assert.AreEqual(5, actPage.TotalCount);
        Assert.IsTrue(actPage.HasMore);
        Assert.HasCount(2, actPage.Items);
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
