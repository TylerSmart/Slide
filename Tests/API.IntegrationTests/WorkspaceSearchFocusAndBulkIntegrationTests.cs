using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Workspace;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class WorkspaceSearchFocusAndBulkIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _viewerClient = null!;
    private HttpClient _outsiderClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _viewerClient = _factory.CreateClient();
        _outsiderClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _viewerClient.Dispose();
        _outsiderClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task SavedBoardViews_RoleEnforcementAndVisibility_Work()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "svowner@example.com", "svowner");
        await RegisterAndAuthenticateAsync(_viewerClient, "svviewer@example.com", "svviewer");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Saved Views Board", KeyPrefix: "SV")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/sharing/members",
                new AddBoardMemberRequest("svviewer", BoardRole.Viewer)
            )
        ).EnsureSuccessStatusCode();

        // Viewer can create personal view
        var personalResp = await _viewerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest(
                "My Urgent",
                "list",
                """{"priorities":[4]}""",
                IsShared: false
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, personalResp.StatusCode);

        // Viewer cannot create shared view
        var viewerSharedResp = await _viewerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest("Bad Shared", "board", """{}""", IsShared: true)
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, viewerSharedResp.StatusCode);

        // Owner creates shared view visible to viewer
        var sharedResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest("Team Calendar", "calendar", """{}""", IsShared: true)
        );
        Assert.AreEqual(HttpStatusCode.Created, sharedResp.StatusCode);
        var sharedView = await sharedResp.Content.ReadFromJsonAsync<SavedBoardViewDto>();
        Assert.IsNotNull(sharedView);

        var viewerViews = await _viewerClient.GetFromJsonAsync<List<SavedBoardViewDto>>(
            $"/api/boards/{board.Id}/views"
        );
        Assert.IsNotNull(viewerViews);
        Assert.HasCount(2, viewerViews);

        // Owner only sees shared view (not viewer's private personal view)
        var ownerViews = await _ownerClient.GetFromJsonAsync<List<SavedBoardViewDto>>(
            $"/api/boards/{board.Id}/views"
        );
        Assert.IsNotNull(ownerViews);
        Assert.HasCount(1, ownerViews);

        // Owner deletes shared view
        var delResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/views/{sharedView.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [TestMethod]
    public async Task BulkCardActions_EnforceStrictWipLimitAndCleanlyDeleteDependents()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "bulk@example.com", "bulkowner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Bulk Board", KeyPrefix: "BLK")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlog = board.Columns[0];

        // Create a strict WIP=1 column
        var wipColResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/columns",
            new CreateBoardColumnRequest(
                "Strict Review",
                ColumnStage.Active,
                WipLimit: 1,
                EnforceWipLimit: true
            )
        );
        wipColResp.EnsureSuccessStatusCode();
        var wipCol = await wipColResp.Content.ReadFromJsonAsync<BoardColumnDto>();
        Assert.IsNotNull(wipCol);

        var labelResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/labels",
            new CreateBoardLabelRequest("Release", "#2563eb")
        );
        var label = await labelResp.Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(label);

        var card1 = await CreateCardAsync(board.Id, backlog.Id, "Bulk Card 1");
        var card2 = await CreateCardAsync(board.Id, backlog.Id, "Bulk Card 2");

        // Bulk move 2 cards into strict WIP=1 column -> 400 Bad Request, neither moves
        var wipFailResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [card1.Id, card2.Id],
                BulkCardActionType.MoveToColumn,
                TargetColumnId: wipCol.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, wipFailResp.StatusCode);

        // Bulk set priority + add label succeed
        var prioResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [card1.Id, card2.Id],
                BulkCardActionType.SetPriority,
                Priority: CardPriority.Urgent
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, prioResp.StatusCode);

        var labelBulkResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [card1.Id, card2.Id],
                BulkCardActionType.AddLabel,
                LabelId: label.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, labelBulkResp.StatusCode);

        // Attach manual time entry to card1 to verify bulk delete cleans up Restrict dependents
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{card1.Id}/time-entries/manual",
                new CreateManualTimeEntryRequest(300, Note: "Pre-delete time")
            )
        ).EnsureSuccessStatusCode();

        var afterUpdate = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(afterUpdate);
        Assert.IsTrue(afterUpdate.Cards.All(c => c.Priority == CardPriority.Urgent));
        Assert.IsTrue(afterUpdate.Cards.All(c => c.LabelIds.Contains(label.Id)));

        // Bulk archive then bulk delete
        var archiveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest([card1.Id, card2.Id], BulkCardActionType.Archive)
        );
        Assert.AreEqual(HttpStatusCode.OK, archiveResp.StatusCode);

        var deleteResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest([card1.Id, card2.Id], BulkCardActionType.Delete)
        );
        Assert.AreEqual(HttpStatusCode.OK, deleteResp.StatusCode);

        var afterDelete = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}?includeArchivedCards=true"
        );
        Assert.IsNotNull(afterDelete);
        Assert.HasCount(0, afterDelete.Cards);
    }

    [TestMethod]
    public async Task BulkCardActions_SetDueDate_AssignsClearsEnforcesStartDateAndRecalculatesFixedRecurrence()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "bulkdue@example.com", "bulkdue");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Bulk Due Board", KeyPrefix: "DUE")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlog = board.Columns[0];

        var card1 = await CreateCardAsync(board.Id, backlog.Id, "Bulk Due 1");
        var card2 = await CreateCardAsync(board.Id, backlog.Id, "Bulk Due 2");

        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);
        var firstTuesday = today.AddDays(3);
        while (firstTuesday.DayOfWeek != DayOfWeek.Tuesday)
        {
            firstTuesday = firstTuesday.AddDays(1);
        }
        var firstDue = new DateTimeOffset(
            firstTuesday.Year,
            firstTuesday.Month,
            firstTuesday.Day,
            12,
            0,
            0,
            TimeSpan.Zero
        );

        // 1. Bulk assign due date across both cards
        var setResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [card1.Id, card2.Id],
                BulkCardActionType.SetDueDate,
                DueDate: firstDue
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, setResp.StatusCode);
        var setResult = await setResp.Content.ReadFromJsonAsync<BulkCardActionResultDto>();
        Assert.IsNotNull(setResult);
        Assert.AreEqual(2, setResult.AffectedCount);

        var card1Detail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card1.Id}"
        );
        var card2Detail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card2.Id}"
        );
        Assert.IsNotNull(card1Detail);
        Assert.IsNotNull(card2Detail);
        Assert.AreEqual(firstDue, card1Detail.DueDate);
        Assert.AreEqual(firstDue, card2Detail.DueDate);
        Assert.IsTrue(
            card1Detail.Activities.Any(a =>
                a.Summary.Contains("Bulk set due date", StringComparison.Ordinal)
                && a.Changes is not null
                && a.Changes.Any(ch => ch.Field == "Due date")
            )
        );

        // 2. Atomic StartDate validation rejects entire batch without mutating either card
        var laterStart = firstDue.AddDays(5);
        var laterDue = firstDue.AddDays(7);
        var updateCard2Resp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card2.Id}",
            new UpdateCardRequest(
                Title: card2Detail.Title,
                StartDate: laterStart,
                DueDate: laterDue
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateCard2Resp.StatusCode);

        var invalidBulkResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [card1.Id, card2.Id],
                BulkCardActionType.SetDueDate,
                DueDate: firstDue.AddDays(2)
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidBulkResp.StatusCode);

        var card1AfterFail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card1.Id}"
        );
        var card2AfterFail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card2.Id}"
        );
        Assert.AreEqual(firstDue, card1AfterFail!.DueDate);
        Assert.AreEqual(laterDue, card2AfterFail!.DueDate);

        // 3. Bulk clear due date (DueDate: null)
        var clearResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest([card1.Id], BulkCardActionType.SetDueDate, DueDate: null)
        );
        Assert.AreEqual(HttpStatusCode.OK, clearResp.StatusCode);
        var card1Cleared = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card1.Id}"
        );
        Assert.IsNotNull(card1Cleared);
        Assert.IsNull(card1Cleared.DueDate);
        Assert.IsTrue(
            card1Cleared.Activities.Any(a =>
                a.Summary.Contains("Bulk cleared due date", StringComparison.Ordinal)
            )
        );

        // 4. FixedSchedule biweekly Tuesday card recalculates NextRequeueAt when due date changes
        var recurringResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: backlog.Id,
                Title: "Recycling curb",
                DueDate: firstDue,
                RecurrenceFrequency: CardRecurrenceFrequency.Biweekly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceDaysOfWeek: 4
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, recurringResp.StatusCode);
        var recurringCard = await recurringResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(recurringCard);

        var nextTuesdayDue = firstDue.AddDays(7);
        var shiftResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk",
            new BulkCardActionRequest(
                [recurringCard.Id],
                BulkCardActionType.SetDueDate,
                DueDate: nextTuesdayDue
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, shiftResp.StatusCode);

        var recurringAfter = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{recurringCard.Id}"
        );
        Assert.IsNotNull(recurringAfter);
        Assert.IsNotNull(recurringAfter.NextRequeueAt);
        Assert.AreEqual(
            firstTuesday.AddDays(21),
            DateOnly.FromDateTime(recurringAfter.NextRequeueAt.Value.UtcDateTime)
        );
    }

    [TestMethod]
    public async Task HubSummary_SeparatesDueTodayFromOverdueAndProvidesPreviewCards()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "hubdue@example.com", "hubdue");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Hub Due Board", KeyPrefix: "HDB")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        var todayUtc = DateTimeOffset.UtcNow.UtcDateTime.Date;
        var dueToday = new DateTimeOffset(todayUtc.AddHours(12), TimeSpan.Zero);
        var dueYesterday = new DateTimeOffset(todayUtc.AddDays(-1).AddHours(12), TimeSpan.Zero);

        var todayCard = await CreateCardAsync(board.Id, todoCol.Id, "Due today task", dueToday);
        var overdueCard = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Actually overdue task",
            dueYesterday
        );

        var hub = await _ownerClient.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(hub);
        var summary = hub.Boards.Single(b => b.Id == board.Id);

        Assert.AreEqual(1, summary.OverdueCardCount);
        Assert.AreEqual(1, summary.DueTodayCardCount);
        Assert.IsNotNull(summary.OverdueCards);
        Assert.HasCount(1, summary.OverdueCards);
        Assert.AreEqual(overdueCard.CardKey, summary.OverdueCards[0].CardKey);
        Assert.AreEqual("Actually overdue task", summary.OverdueCards[0].Title);
        Assert.AreEqual(todoCol.Title, summary.OverdueCards[0].ColumnTitle);

        Assert.IsNotNull(summary.DueTodayCards);
        Assert.HasCount(1, summary.DueTodayCards);
        Assert.AreEqual(todayCard.CardKey, summary.DueTodayCards[0].CardKey);
        Assert.AreEqual("Due today task", summary.DueTodayCards[0].Title);

        var focusToday = hub.FocusCards.Single(c => c.CardId == todayCard.Id);
        var focusOverdue = hub.FocusCards.Single(c => c.CardId == overdueCard.Id);
        Assert.IsFalse(focusToday.IsOverdue);
        Assert.IsTrue(focusOverdue.IsOverdue);
    }

    [TestMethod]
    public async Task GlobalSearch_MatchesAcrossContentWithoutLeakingPrivateBoards_AndFocusBucketsWork()
    {
        var owner = await RegisterAndAuthenticateAsync(
            _ownerClient,
            "fowner@example.com",
            "fowner"
        );
        await RegisterAndAuthenticateAsync(_outsiderClient, "foutsider@example.com", "foutsider");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Focus Engineering", KeyPrefix: "ENG")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var cfResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/custom-fields",
            new CreateBoardCustomFieldRequest("Client", CustomFieldType.Text)
        );
        var cf = await cfResp.Content.ReadFromJsonAsync<BoardCustomFieldDto>();
        Assert.IsNotNull(cf);

        var now = DateTimeOffset.UtcNow;
        var overdueCard = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Audit billing pipeline",
            now.AddDays(-2),
            CardPriority.Urgent
        );
        var todayCard = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Deploy release notes",
            new DateTimeOffset(now.Year, now.Month, now.Day, 12, 0, 0, TimeSpan.Zero),
            CardPriority.High
        );
        var upcomingCard = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Upgrade SignalR hub",
            now.AddDays(3),
            CardPriority.Medium
        );
        var doneCard = await CreateCardAsync(
            board.Id,
            doneCol.Id,
            "Done Secret Checklist Card",
            now.AddDays(-5),
            CardPriority.Low
        );

        // Add comment, checklist item, custom field text for deep search coverage
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{todayCard.Id}/comments",
                new CreateCommentRequest("Contains keyword NebulaeToken in discussion")
            )
        ).EnsureSuccessStatusCode();

        (
            await _ownerClient.PutAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{upcomingCard.Id}/custom-fields",
                new SetCardCustomFieldValuesRequest([
                    new SetCardCustomFieldValueItem(cf.Id, TextValue: "GlobexSystems"),
                ])
            )
        ).EnsureSuccessStatusCode();

        // Start timer on overdueCard to verify ActiveTimer shows up in /api/focus
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{overdueCard.Id}/time-entries/start",
                new StartTimerRequest("Focused investigation")
            )
        ).EnsureSuccessStatusCode();

        // Search across comment & custom field
        var commentSearch = await _ownerClient.GetFromJsonAsync<GlobalSearchResultDto>(
            "/api/search?q=NebulaeToken"
        );
        Assert.IsNotNull(commentSearch);
        Assert.HasCount(1, commentSearch.Cards);
        Assert.AreEqual(todayCard.Id, commentSearch.Cards[0].CardId);
        Assert.AreEqual("Comment", commentSearch.Cards[0].MatchReason);

        var cfSearch = await _ownerClient.GetFromJsonAsync<GlobalSearchResultDto>(
            "/api/search?q=GlobexSystems"
        );
        Assert.IsNotNull(cfSearch);
        Assert.HasCount(1, cfSearch.Cards);
        Assert.AreEqual("Custom Field", cfSearch.Cards[0].MatchReason);

        // Outsider must see 0 hits for owner's private board cards
        var outsiderSearch = await _outsiderClient.GetFromJsonAsync<GlobalSearchResultDto>(
            "/api/search?q=NebulaeToken"
        );
        Assert.IsNotNull(outsiderSearch);
        Assert.HasCount(0, outsiderSearch.Cards);

        // My Focus buckets exclude Done cards and classify Overdue / DueToday / Upcoming accurately
        var focus = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(focus);
        Assert.IsNotNull(focus.ActiveTimer);
        Assert.AreEqual(overdueCard.Id, focus.ActiveTimer.CardId);
        Assert.IsTrue(focus.Overdue.Any(c => c.CardId == overdueCard.Id));
        Assert.IsTrue(focus.DueToday.Any(c => c.CardId == todayCard.Id));
        Assert.IsTrue(focus.Upcoming.Any(c => c.CardId == upcomingCard.Id));
        Assert.IsFalse(
            focus
                .Overdue.Concat(focus.DueToday)
                .Concat(focus.Upcoming)
                .Concat(focus.InProgressAndOther)
                .Any(c => c.CardId == doneCard.Id)
        );
        Assert.AreEqual(
            doneCol.Id,
            focus.Overdue.First(c => c.CardId == overdueCard.Id).DoneColumnId
        );
    }

    private async Task<CardDetailDto> CreateCardAsync(
        Guid boardId,
        Guid columnId,
        string title,
        DateTimeOffset? dueDate = null,
        CardPriority priority = CardPriority.None
    )
    {
        var resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{boardId}/cards",
            new CreateCardRequest(columnId, Title: title, DueDate: dueDate, Priority: priority)
        );
        Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        var card = await resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        return card;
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
