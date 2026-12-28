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

        // Attach two labels out of position order to verify Position sorting in /api/focus
        var urgentLabel = board.Labels.First(l => l.Name == "Urgent");
        var featureLabel = board.Labels.First(l => l.Name == "Feature");
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/bulk",
                new BulkCardActionRequest(
                    [overdueCard.Id],
                    BulkCardActionType.AddLabel,
                    LabelId: urgentLabel.Id
                )
            )
        ).EnsureSuccessStatusCode();
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/bulk",
                new BulkCardActionRequest(
                    [overdueCard.Id],
                    BulkCardActionType.AddLabel,
                    LabelId: featureLabel.Id
                )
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
        var focusOverdue = focus.Overdue.First(c => c.CardId == overdueCard.Id);
        Assert.AreEqual(doneCol.Id, focusOverdue.DoneColumnId);
        Assert.IsNotNull(focusOverdue.Labels);
        Assert.HasCount(2, focusOverdue.Labels);
        CollectionAssert.AreEqual(
            new[] { featureLabel.Name, urgentLabel.Name },
            focusOverdue.Labels.Select(l => l.Name).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { featureLabel.Color, urgentLabel.Color },
            focusOverdue.Labels.Select(l => l.Color).ToArray()
        );

        // Disabling the Labels board feature omits labels in /api/focus for that board
        var disableLabelsResp = await _ownerClient.PutAsJsonAsync(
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
                FeatureSettings: (board.FeatureSettings ?? BoardFeatureSettingsDto.FullDefault) with
                {
                    Labels = false,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, disableLabelsResp.StatusCode);

        var focusWithoutLabels = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(focusWithoutLabels);
        var disabledOverdue = focusWithoutLabels.Overdue.First(c => c.CardId == overdueCard.Id);
        Assert.IsNotNull(disabledOverdue.Labels);
        Assert.HasCount(0, disabledOverdue.Labels);
    }

    [TestMethod]
    public async Task SharedBoard_IncludeUnassignedInFocus_ControlsFocusHubAndExcludesOthersAssignments()
    {
        var owner = await RegisterAndAuthenticateAsync(
            _ownerClient,
            "sfowner@example.com",
            "sfowner"
        );
        var collab = await RegisterAndAuthenticateAsync(
            _viewerClient,
            "sfcollab@example.com",
            "sfcollab"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Household Shared", KeyPrefix: "HSH")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/sharing/members",
                new AddBoardMemberRequest(collab.Username, BoardRole.Editor)
            )
        ).EnsureSuccessStatusCode();

        var now = DateTimeOffset.UtcNow;
        var overdueDue = new DateTimeOffset(
            now.UtcDateTime.Date.AddDays(-1).AddHours(12),
            TimeSpan.Zero
        );
        var todayDue = new DateTimeOffset(now.UtcDateTime.Date.AddHours(12), TimeSpan.Zero);

        var unassignedCard = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Take out recycling",
            overdueDue
        );
        var ownerCard = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Owner chore",
                    DueDate: todayDue,
                    AssigneeIds: [owner.Id]
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(ownerCard);

        var collabCard = await (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Collab chore",
                    DueDate: todayDue,
                    AssigneeIds: [collab.Id]
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(collabCard);

        var doneUnassignedCard = await CreateCardAsync(
            board.Id,
            doneCol.Id,
            "Completed unassigned chore",
            overdueDue
        );

        // Default (IncludeUnassignedInFocus = false): unassigned card hidden from both users
        var ownerFocusBefore = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        var collabFocusBefore = await _viewerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        var ownerHubBefore = await _ownerClient.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub?tzOffsetMinutes=0"
        );
        var collabHubBefore = await _viewerClient.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(ownerFocusBefore);
        Assert.IsNotNull(collabFocusBefore);
        Assert.IsNotNull(ownerHubBefore);
        Assert.IsNotNull(collabHubBefore);

        var ownerIdsBefore = ownerFocusBefore
            .Overdue.Concat(ownerFocusBefore.DueToday)
            .Concat(ownerFocusBefore.Upcoming)
            .Concat(ownerFocusBefore.InProgressAndOther)
            .Select(c => c.CardId)
            .ToList();
        var collabIdsBefore = collabFocusBefore
            .Overdue.Concat(collabFocusBefore.DueToday)
            .Concat(collabFocusBefore.Upcoming)
            .Concat(collabFocusBefore.InProgressAndOther)
            .Select(c => c.CardId)
            .ToList();

        CollectionAssert.AreEquivalent(new[] { ownerCard.Id }, ownerIdsBefore);
        CollectionAssert.AreEquivalent(new[] { collabCard.Id }, collabIdsBefore);
        Assert.IsFalse(ownerHubBefore.FocusCards.Any(c => c.CardId == unassignedCard.Id));
        Assert.IsFalse(collabHubBefore.FocusCards.Any(c => c.CardId == unassignedCard.Id));

        // Enable IncludeUnassignedInFocus on the shared board
        var enableResp = await _ownerClient.PutAsJsonAsync(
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
                FeatureSettings: (board.FeatureSettings ?? BoardFeatureSettingsDto.FullDefault) with
                {
                    IncludeUnassignedInFocus = true,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, enableResp.StatusCode);

        var ownerFocusAfter = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        var collabFocusAfter = await _viewerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        var ownerHubAfter = await _ownerClient.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub?tzOffsetMinutes=0"
        );
        var collabHubAfter = await _viewerClient.GetFromJsonAsync<BoardHubSummaryDto>(
            "/api/boards/hub?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(ownerFocusAfter);
        Assert.IsNotNull(collabFocusAfter);
        Assert.IsNotNull(ownerHubAfter);
        Assert.IsNotNull(collabHubAfter);

        var ownerIdsAfter = ownerFocusAfter
            .Overdue.Concat(ownerFocusAfter.DueToday)
            .Concat(ownerFocusAfter.Upcoming)
            .Concat(ownerFocusAfter.InProgressAndOther)
            .Select(c => c.CardId)
            .ToList();
        var collabIdsAfter = collabFocusAfter
            .Overdue.Concat(collabFocusAfter.DueToday)
            .Concat(collabFocusAfter.Upcoming)
            .Concat(collabFocusAfter.InProgressAndOther)
            .Select(c => c.CardId)
            .ToList();

        CollectionAssert.AreEquivalent(new[] { unassignedCard.Id, ownerCard.Id }, ownerIdsAfter);
        CollectionAssert.AreEquivalent(new[] { unassignedCard.Id, collabCard.Id }, collabIdsAfter);
        Assert.DoesNotContain(doneUnassignedCard.Id, ownerIdsAfter);
        Assert.DoesNotContain(doneUnassignedCard.Id, collabIdsAfter);
        Assert.IsTrue(ownerHubAfter.FocusCards.Any(c => c.CardId == unassignedCard.Id));
        Assert.IsTrue(collabHubAfter.FocusCards.Any(c => c.CardId == unassignedCard.Id));
        Assert.IsFalse(ownerHubAfter.FocusCards.Any(c => c.CardId == collabCard.Id));
        Assert.IsFalse(collabHubAfter.FocusCards.Any(c => c.CardId == ownerCard.Id));
    }

    [TestMethod]
    public async Task BulkEditCards_UpdatesMultipleFieldsAtomically_PreservesUntouchedMixedFields_AndValidatesInvariants()
    {
        var owner = await RegisterAndAuthenticateAsync(
            _ownerClient,
            "bulkedit@example.com",
            "bulkedituser"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Bulk Edit Board", KeyPrefix: "BEDT")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlog = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var inProgress = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var lbl1 = board.Labels[0];
        var lbl2 = board.Labels[1];

        var cfResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/custom-fields",
            new CreateBoardCustomFieldRequest(
                "Environment",
                CustomFieldType.Dropdown,
                ["Dev", "Prod"]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, cfResp.StatusCode);
        var envField = await cfResp.Content.ReadFromJsonAsync<BoardCustomFieldDto>();
        Assert.IsNotNull(envField);

        var start1 = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var start2 = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        var targetDue = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        var c1Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                backlog.Id,
                Title: "Card One",
                Priority: CardPriority.Low,
                StartDate: start1,
                DueDate: new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero),
                StoryPoints: 3m,
                LabelIds: [lbl1.Id]
            )
        );
        var c1 = await c1Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c1);

        var c2Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                backlog.Id,
                Title: "Card Two",
                Priority: CardPriority.High,
                StartDate: start2,
                DueDate: new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
                StoryPoints: 8m,
                LabelIds: []
            )
        );
        var c2 = await c2Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c2);

        // Empty changes rejected
        var emptyResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk-edit",
            new BulkEditCardsRequest([c1.Id, c2.Id])
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, emptyResp.StatusCode);

        // Invalid date range rejected atomically (before c1.StartDate Dec 10)
        var badDateResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk-edit",
            new BulkEditCardsRequest(
                [c1.Id, c2.Id],
                UpdatePriority: true,
                Priority: CardPriority.Urgent,
                UpdateDueDate: true,
                DueDate: new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero)
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badDateResp.StatusCode);

        var c1AfterFail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c1.Id}"
        );
        Assert.AreEqual(CardPriority.Low, c1AfterFail!.Priority);

        // Simultaneous multi-field edit preserving untouched StoryPoints and StartDate
        var editResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk-edit",
            new BulkEditCardsRequest(
                [c1.Id, c2.Id],
                UpdateColumn: true,
                TargetColumnId: inProgress.Id,
                UpdatePriority: true,
                Priority: CardPriority.Urgent,
                UpdateDueDate: true,
                DueDate: targetDue,
                AddLabelIds: [lbl2.Id],
                RemoveLabelIds: [lbl1.Id],
                AddAssigneeIds: [owner.Id],
                UpdateRecurrence: true,
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: true,
                CustomFieldUpdates:
                [
                    new SetCardCustomFieldValueItem(envField.Id, TextValue: "Prod"),
                ]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, editResp.StatusCode);
        var result = await editResp.Content.ReadFromJsonAsync<BulkCardActionResultDto>();
        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.AffectedCount);

        var c1After = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c1.Id}"
        );
        var c2After = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c2.Id}"
        );
        Assert.IsNotNull(c1After);
        Assert.IsNotNull(c2After);

        foreach (var card in new[] { c1After, c2After })
        {
            Assert.AreEqual(inProgress.Id, card.ColumnId);
            Assert.AreEqual(CardPriority.Urgent, card.Priority);
            Assert.AreEqual(targetDue, card.DueDate);
            Assert.IsFalse(card.LabelIds.Contains(lbl1.Id));
            Assert.IsTrue(card.LabelIds.Contains(lbl2.Id));
            Assert.IsTrue(card.Assignees.Any(a => a.UserId == owner.Id));
            Assert.AreEqual(CardRecurrenceFrequency.Weekly, card.RecurrenceFrequency);
            Assert.AreEqual(CardRecurrenceMode.FixedSchedule, card.RecurrenceMode);
            Assert.IsTrue(card.RecurrenceRequeueImmediately);
            Assert.IsNull(card.NextRequeueAt);
            Assert.AreEqual(
                "Prod",
                card.CustomFieldValues.Single(v => v.CustomFieldId == envField.Id).TextValue
            );
            Assert.IsTrue(
                card.Activities.Any(a =>
                    a.Summary.Contains("Bulk edited", StringComparison.Ordinal)
                )
            );
        }

        // Untouched mixed fields remained intact
        Assert.AreEqual(3m, c1After.StoryPoints);
        Assert.AreEqual(8m, c2After.StoryPoints);
        Assert.AreEqual(start1, c1After.StartDate);
        Assert.AreEqual(start2, c2After.StartDate);
    }

    [TestMethod]
    public async Task MyFocus_ReportsTimeTrackingEnabledPerBoard_AndBulkEditPersistsMonthlyPatterns()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "focustime@example.com", "focustime");

        var timedBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                "Timed Project",
                KeyPrefix: "TIM",
                FeatureSettings: BoardFeatureSettingsDto.FullDefault with
                {
                    TimeTracking = true,
                }
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, timedBoardResp.StatusCode);
        var timedBoard = await timedBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(timedBoard);

        var untimedBoardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(
                "Chores Project",
                KeyPrefix: "CHR",
                FeatureSettings: BoardFeatureSettingsDto.MinimalChores
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, untimedBoardResp.StatusCode);
        var untimedBoard = await untimedBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(untimedBoard);

        var timedCard = await CreateCardAsync(
            timedBoard.Id,
            timedBoard.Columns[0].Id,
            "Timed Task"
        );
        var untimedCard = await CreateCardAsync(
            untimedBoard.Id,
            untimedBoard.Columns[0].Id,
            "Untimed Chore"
        );

        var focus = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(focus);
        var allFocusItems = focus
            .Overdue.Concat(focus.DueToday)
            .Concat(focus.Upcoming)
            .Concat(focus.InProgressAndOther)
            .ToList();

        Assert.IsTrue(allFocusItems.Single(c => c.CardId == timedCard.Id).TimeTrackingEnabled);
        Assert.IsFalse(allFocusItems.Single(c => c.CardId == untimedCard.Id).TimeTrackingEnabled);

        // Bulk edit persists monthly OrdinalWeekday recurrence pattern
        var bulkResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{untimedBoard.Id}/cards/bulk-edit",
            new BulkEditCardsRequest(
                [untimedCard.Id],
                UpdateRecurrence: true,
                RecurrenceFrequency: CardRecurrenceFrequency.Monthly,
                RecurrenceIntervalUnit: RecurrenceIntervalUnit.Months,
                RecurrenceIntervalValue: 1,
                RecurrenceMode: CardRecurrenceMode.FixedSchedule,
                RecurrenceRequeueImmediately: true,
                RecurrenceMonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinal.First,
                RecurrenceMonthlyDayType: RecurrenceMonthlyDayType.Sunday
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, bulkResp.StatusCode);

        var reloadedCard = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{untimedBoard.Id}/cards/{untimedCard.Id}"
        );
        Assert.IsNotNull(reloadedCard);
        Assert.AreEqual(
            RecurrenceMonthlyPattern.OrdinalWeekday,
            reloadedCard.RecurrenceMonthlyPattern
        );
        Assert.AreEqual(RecurrenceMonthlyOrdinal.First, reloadedCard.RecurrenceMonthlyOrdinal);
        Assert.AreEqual(RecurrenceMonthlyDayType.Sunday, reloadedCard.RecurrenceMonthlyDayType);
    }

    [TestMethod]
    public async Task MyFocus_TodayPlanPinsReorderUnpinAndSeparateBuckets_Work()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "focusplan@example.com", "focusplan");
        await RegisterAndAuthenticateAsync(
            _viewerClient,
            "focusstranger@example.com",
            "focusstranger"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Focus Plan Board", KeyPrefix: "FPL")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        var backlogCard = await CreateCardAsync(
            board.Id,
            backlogCol.Id,
            "Unscheduled Backlog Item"
        );
        var activeCard = await CreateCardAsync(board.Id, activeCol.Id, "Active Execution Item");

        // Initial /focus splits InProgress vs Backlog
        var initialFocus = await _ownerClient.GetFromJsonAsync<MyFocusResponseDto>(
            "/api/focus?tzOffsetMinutes=0"
        );
        Assert.IsNotNull(initialFocus);
        Assert.IsNotNull(initialFocus.TodayPlan);
        Assert.IsEmpty(initialFocus.TodayPlan);
        Assert.IsTrue(initialFocus.InProgress!.Any(c => c.CardId == activeCard.Id));
        Assert.IsFalse(initialFocus.InProgress!.Any(c => c.CardId == backlogCard.Id));
        Assert.IsTrue(initialFocus.Backlog!.Any(c => c.CardId == backlogCard.Id));
        Assert.IsFalse(initialFocus.Backlog!.Any(c => c.CardId == activeCard.Id));

        // Non-member cannot pin a private board card
        var strangerResp = await _viewerClient.PostAsJsonAsync(
            "/api/focus/pins",
            new PinFocusCardRequest(activeCard.Id, TzOffsetMinutes: 0)
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, strangerResp.StatusCode);

        // Owner pins two cards and re-pin is idempotent
        var pin1Resp = await _ownerClient.PostAsJsonAsync(
            "/api/focus/pins",
            new PinFocusCardRequest(backlogCard.Id, TzOffsetMinutes: 0)
        );
        Assert.AreEqual(HttpStatusCode.OK, pin1Resp.StatusCode);
        var pinDupResp = await _ownerClient.PostAsJsonAsync(
            "/api/focus/pins",
            new PinFocusCardRequest(backlogCard.Id, TzOffsetMinutes: 0)
        );
        Assert.AreEqual(HttpStatusCode.OK, pinDupResp.StatusCode);
        var pin2Resp = await _ownerClient.PostAsJsonAsync(
            "/api/focus/pins",
            new PinFocusCardRequest(activeCard.Id, TzOffsetMinutes: 0)
        );
        Assert.AreEqual(HttpStatusCode.OK, pin2Resp.StatusCode);
        var afterPins = await pin2Resp.Content.ReadFromJsonAsync<MyFocusResponseDto>();
        Assert.IsNotNull(afterPins?.TodayPlan);
        Assert.HasCount(2, afterPins.TodayPlan);
        Assert.AreEqual(backlogCard.Id, afterPins.TodayPlan[0].CardId);
        Assert.AreEqual(activeCard.Id, afterPins.TodayPlan[1].CardId);
        Assert.IsTrue(afterPins.TodayPlan.All(c => c.IsPinnedForToday));

        // Reorder reverses the Today's Plan sequence
        var reorderResp = await _ownerClient.PutAsJsonAsync(
            "/api/focus/pins/reorder",
            new ReorderFocusPinsRequest([activeCard.Id, backlogCard.Id], TzOffsetMinutes: 0)
        );
        Assert.AreEqual(HttpStatusCode.OK, reorderResp.StatusCode);
        var reordered = await reorderResp.Content.ReadFromJsonAsync<MyFocusResponseDto>();
        Assert.IsNotNull(reordered?.TodayPlan);
        Assert.AreEqual(activeCard.Id, reordered.TodayPlan[0].CardId);
        Assert.AreEqual(backlogCard.Id, reordered.TodayPlan[1].CardId);

        // Unpin removes one item from TodayPlan cleanly
        var unpinResp = await _ownerClient.DeleteAsync(
            $"/api/focus/pins/{backlogCard.Id}?tzOffsetMinutes=0"
        );
        Assert.AreEqual(HttpStatusCode.OK, unpinResp.StatusCode);
        var afterUnpin = await unpinResp.Content.ReadFromJsonAsync<MyFocusResponseDto>();
        Assert.IsNotNull(afterUnpin?.TodayPlan);
        Assert.HasCount(1, afterUnpin.TodayPlan);
        Assert.AreEqual(activeCard.Id, afterUnpin.TodayPlan[0].CardId);
        Assert.IsFalse(
            afterUnpin.Backlog!.Single(c => c.CardId == backlogCard.Id).IsPinnedForToday
        );
    }

    [TestMethod]
    public async Task Search_WithFacetsAndPagination_UsesSqlLikeAndReturnsCounts()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "search-facet@example.com", "searchfacet");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Facet Search Board", KeyPrefix: "FSB")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        var c1 = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Urgent gateway timeout one",
            priority: CardPriority.Urgent
        );
        var c2 = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Urgent gateway timeout two",
            priority: CardPriority.Urgent
        );
        var c3 = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Urgent gateway timeout three",
            priority: CardPriority.Urgent
        );
        _ = await CreateCardAsync(
            board.Id,
            todoCol.Id,
            "Low gateway timeout ignored",
            priority: CardPriority.Low
        );

        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c2.Id}/flag",
            new SetCardFlagRequest(true, "Blocker")
        );

        var page1 = await _ownerClient.GetFromJsonAsync<GlobalSearchResultDto>(
            $"/api/search?q=gateway&boardId={board.Id}&priority=4&skip=0&limit=2"
        );
        Assert.IsNotNull(page1);
        Assert.AreEqual(3, page1.TotalCardCount);
        Assert.IsTrue(page1.HasMore);
        Assert.HasCount(2, page1.Cards);

        var page2 = await _ownerClient.GetFromJsonAsync<GlobalSearchResultDto>(
            $"/api/search?q=gateway&boardId={board.Id}&priority=4&skip=2&limit=2"
        );
        Assert.IsNotNull(page2);
        Assert.AreEqual(3, page2.TotalCardCount);
        Assert.IsFalse(page2.HasMore);
        Assert.HasCount(1, page2.Cards);

        var flaggedOnly = await _ownerClient.GetFromJsonAsync<GlobalSearchResultDto>(
            $"/api/search?boardId={board.Id}&isFlagged=true"
        );
        Assert.IsNotNull(flaggedOnly);
        Assert.AreEqual(1, flaggedOnly.TotalCardCount);
        Assert.AreEqual(c2.Id, flaggedOnly.Cards.Single().CardId);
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
