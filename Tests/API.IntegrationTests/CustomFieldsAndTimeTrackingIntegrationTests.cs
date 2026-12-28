using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class CustomFieldsAndTimeTrackingIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _editorClient = null!;
    private HttpClient _viewerClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _editorClient = _factory.CreateClient();
        _viewerClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _editorClient.Dispose();
        _viewerClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task CustomFields_OwnerManagesFields_EditorSetsTypedValuesAndValidates()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "cfowner@example.com", "cfowner");
        await RegisterAndAuthenticateAsync(_editorClient, "cfeditor@example.com", "cfeditor");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Custom Field Board", KeyPrefix: "CF")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var shareResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("cfeditor", BoardRole.Editor)
        );
        shareResp.EnsureSuccessStatusCode();

        // Editor cannot create custom field definitions (403 Forbidden)
        var editorCreateResp = await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/custom-fields",
            new CreateBoardCustomFieldRequest("BlockedAttempt", CustomFieldType.Text)
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, editorCreateResp.StatusCode);

        // Owner creates all 6 typed custom fields
        var textField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest(
                "Customer",
                CustomFieldType.Text,
                ShowOnCardFace: true
            )
        );
        var numberField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest("Budget", CustomFieldType.Number)
        );
        var dropdownField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest(
                "Environment",
                CustomFieldType.Dropdown,
                ["Prod", "Staging", "Dev"],
                ShowOnCardFace: true
            )
        );
        var dateField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest("Target Launch", CustomFieldType.Date)
        );
        var boolField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest("Approved", CustomFieldType.Checkbox)
        );
        var urlField = await CreateFieldAsync(
            board.Id,
            new CreateBoardCustomFieldRequest("Spec Link", CustomFieldType.Url)
        );

        // Create a card
        var cardResp = await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(board.Columns[0].Id, Title: "Configure Tenant")
        );
        cardResp.EnsureSuccessStatusCode();
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        // Reject invalid dropdown option
        var invalidDropdownResp = await _editorClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/custom-fields",
            new SetCardCustomFieldValuesRequest([
                new SetCardCustomFieldValueItem(dropdownField.Id, TextValue: "UnknownEnv"),
            ])
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidDropdownResp.StatusCode);

        // Reject unsafe non-http(s) URL
        var invalidUrlResp = await _editorClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/custom-fields",
            new SetCardCustomFieldValuesRequest([
                new SetCardCustomFieldValueItem(urlField.Id, TextValue: "javascript:alert(1)"),
            ])
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidUrlResp.StatusCode);

        // Set all valid typed values
        var targetDate = new DateTimeOffset(2027, 2, 14, 12, 0, 0, TimeSpan.Zero);
        var setResp = await _editorClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/custom-fields",
            new SetCardCustomFieldValuesRequest([
                new SetCardCustomFieldValueItem(textField.Id, TextValue: "Acme Corp"),
                new SetCardCustomFieldValueItem(numberField.Id, NumberValue: 12500.50m),
                new SetCardCustomFieldValueItem(dropdownField.Id, TextValue: "prod"),
                new SetCardCustomFieldValueItem(dateField.Id, DateValue: targetDate),
                new SetCardCustomFieldValueItem(boolField.Id, BoolValue: true),
                new SetCardCustomFieldValueItem(urlField.Id, TextValue: "https://example.com/spec"),
            ])
        );
        Assert.AreEqual(HttpStatusCode.OK, setResp.StatusCode);
        var savedValues = await setResp.Content.ReadFromJsonAsync<List<CardCustomFieldValueDto>>();
        Assert.IsNotNull(savedValues);
        Assert.HasCount(6, savedValues);
        Assert.AreEqual(
            "Prod",
            savedValues.Single(v => v.CustomFieldId == dropdownField.Id).TextValue
        );

        // Board & Card GET include the custom fields and values
        var reloadedBoard = await _editorClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(reloadedBoard);
        Assert.HasCount(6, reloadedBoard.CustomFields);
        Assert.HasCount(6, reloadedBoard.Cards.Single(c => c.Id == card.Id).CustomFieldValues);

        // Deleting a field removes its stored card values cleanly
        var deleteResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/custom-fields/{urlField.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var reloadedCard = await _editorClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(reloadedCard);
        Assert.HasCount(5, reloadedCard.CustomFieldValues);
    }

    [TestMethod]
    public async Task TimeTracking_SingleActiveTimerPerUserAcrossBoards_AndManualEntries_Work()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "ttowner@example.com", "ttowner");
        await RegisterAndAuthenticateAsync(_viewerClient, "ttviewer@example.com", "ttviewer");

        var board1Resp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Alpha Project", KeyPrefix: "ALP")
        );
        var board1 = await board1Resp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board1);

        var board2Resp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Beta Project", KeyPrefix: "BET")
        );
        var board2 = await board2Resp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board2);

        // Share board1 with viewer
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board1.Id}/sharing/members",
                new AddBoardMemberRequest("ttviewer", BoardRole.Viewer)
            )
        ).EnsureSuccessStatusCode();

        var cardAResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board1.Id}/cards",
            new CreateCardRequest(board1.Columns[0].Id, Title: "Build API")
        );
        var cardA = await cardAResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(cardA);

        var cardBResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board2.Id}/cards",
            new CreateCardRequest(board2.Columns[0].Id, Title: "Build UI")
        );
        var cardB = await cardBResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(cardB);

        // Viewer cannot start a timer or log manual time
        var viewerStart = await _viewerClient.PostAsJsonAsync(
            $"/api/boards/{board1.Id}/cards/{cardA.Id}/time-entries/start",
            new StartTimerRequest("Should fail")
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, viewerStart.StatusCode);

        // Initially no active timer -> 204 NoContent
        var noActive = await _ownerClient.GetAsync("/api/time-entries/active");
        Assert.AreEqual(HttpStatusCode.NoContent, noActive.StatusCode);

        // Start timer on Card A
        var startAResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board1.Id}/cards/{cardA.Id}/time-entries/start",
            new StartTimerRequest("Implementing endpoint")
        );
        Assert.AreEqual(HttpStatusCode.Created, startAResp.StatusCode);
        var entryA = await startAResp.Content.ReadFromJsonAsync<CardTimeEntryDto>();
        Assert.IsNotNull(entryA);
        Assert.IsNull(entryA.EndedAt);

        var activeOnA = await _ownerClient.GetFromJsonAsync<ActiveTimerDto>(
            "/api/time-entries/active"
        );
        Assert.IsNotNull(activeOnA);
        Assert.AreEqual(cardA.Id, activeOnA.CardId);

        // Start timer on Card B on a DIFFERENT board -> must auto-stop Card A's timer!
        var startBResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board2.Id}/cards/{cardB.Id}/time-entries/start",
            new StartTimerRequest("Designing UI")
        );
        Assert.AreEqual(HttpStatusCode.Created, startBResp.StatusCode);
        var entryB = await startBResp.Content.ReadFromJsonAsync<CardTimeEntryDto>();
        Assert.IsNotNull(entryB);

        var activeOnB = await _ownerClient.GetFromJsonAsync<ActiveTimerDto>(
            "/api/time-entries/active"
        );
        Assert.IsNotNull(activeOnB);
        Assert.AreEqual(cardB.Id, activeOnB.CardId);
        Assert.AreEqual(entryB.Id, activeOnB.EntryId);

        // Card A timer was stopped with EndedAt != null and DurationSeconds >= 1
        var cardADetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board1.Id}/cards/{cardA.Id}"
        );
        Assert.IsNotNull(cardADetail);
        var stoppedA = cardADetail.TimeEntries.Single(t => t.Id == entryA.Id);
        Assert.IsNotNull(stoppedA.EndedAt);
        Assert.IsGreaterThanOrEqualTo(1, stoppedA.DurationSeconds);

        // Stop Card B timer explicitly
        var stopBResp = await _ownerClient.PostAsync(
            $"/api/boards/{board2.Id}/cards/{cardB.Id}/time-entries/{entryB.Id}/stop",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, stopBResp.StatusCode);

        var afterStop = await _ownerClient.GetAsync("/api/time-entries/active");
        Assert.AreEqual(HttpStatusCode.NoContent, afterStop.StatusCode);

        // Log manual time entry (1800 seconds = 30m)
        var manualResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board1.Id}/cards/{cardA.Id}/time-entries/manual",
            new CreateManualTimeEntryRequest(1800, Note: "Code review pairing")
        );
        Assert.AreEqual(HttpStatusCode.Created, manualResp.StatusCode);
        var manualEntry = await manualResp.Content.ReadFromJsonAsync<CardTimeEntryDto>();
        Assert.IsNotNull(manualEntry);
        Assert.IsTrue(manualEntry.IsManual);
        Assert.AreEqual(1800, manualEntry.DurationSeconds);

        // Delete manual entry succeeds for author/owner
        var delResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board1.Id}/cards/{cardA.Id}/time-entries/{manualEntry.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [TestMethod]
    public async Task TimeTracking_UpdateEntry_EstimatedMinutes_Summary_And_AutoStopOnDone_Work()
    {
        await RegisterAndAuthenticateAsync(_ownerClient, "ttv2@example.com", "ttv2owner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Time Loop Project", KeyPrefix: "TLP")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var cardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(todoCol.Id, Title: "Estimated Work", EstimatedMinutes: 90)
        );
        cardResp.EnsureSuccessStatusCode();
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        Assert.AreEqual(90, card.EstimatedMinutes);

        // Log manual entry and update its duration + note via PUT
        var manualResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/time-entries/manual",
            new CreateManualTimeEntryRequest(1800, Note: "Initial pass")
        );
        Assert.AreEqual(HttpStatusCode.Created, manualResp.StatusCode);
        var entry = await manualResp.Content.ReadFromJsonAsync<CardTimeEntryDto>();
        Assert.IsNotNull(entry);

        var putResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/time-entries/{entry.Id}",
            new UpdateTimeEntryRequest(
                DurationSeconds: 2700,
                Note: "Refined note",
                UpdateNote: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, putResp.StatusCode);
        var updatedEntry = await putResp.Content.ReadFromJsonAsync<CardTimeEntryDto>();
        Assert.IsNotNull(updatedEntry);
        Assert.AreEqual(2700, updatedEntry.DurationSeconds);
        Assert.AreEqual("Refined note", updatedEntry.Note);

        // Update EstimatedMinutes on card
        var updateCardResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest(
                Title: card.Title,
                DescriptionMarkdown: card.DescriptionMarkdown,
                Priority: card.Priority,
                StartDate: card.StartDate,
                DueDate: card.DueDate,
                StoryPoints: card.StoryPoints,
                CoverColor: card.CoverColor,
                LabelIds: card.LabelIds,
                AssigneeIds: card.Assignees.Select(a => a.UserId).ToArray(),
                EstimatedMinutes: 120,
                UpdateEstimatedMinutes: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateCardResp.StatusCode);
        var updatedCard = await updateCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(updatedCard);
        Assert.AreEqual(120, updatedCard.EstimatedMinutes);

        // Board time summary aggregates users, cards, and estimated minutes
        var summary = await _ownerClient.GetFromJsonAsync<BoardTimeSummaryDto>(
            $"/api/boards/{board.Id}/time-entries/summary"
        );
        Assert.IsNotNull(summary);
        Assert.IsGreaterThanOrEqualTo(2700, summary.TotalTrackedSeconds);
        Assert.AreEqual(120, summary.TotalEstimatedMinutes);
        Assert.IsTrue(summary.ByUser.Any(u => u.Username == "ttv2owner" && u.TotalSeconds == 2700));
        Assert.IsTrue(summary.TopCards.Any(c => c.CardId == card.Id && c.EstimatedMinutes == 120));

        // Start a timer, then move card to Done -> timer auto-stops when AutoStopTimersOnDone = true
        var startResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/time-entries/start",
            new StartTimerRequest("Finalizing")
        );
        Assert.AreEqual(HttpStatusCode.Created, startResp.StatusCode);

        var activeBeforeDone = await _ownerClient.GetFromJsonAsync<ActiveTimerDto>(
            "/api/time-entries/active"
        );
        Assert.IsNotNull(activeBeforeDone);
        Assert.AreEqual(card.Id, activeBeforeDone.CardId);

        var moveDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveDoneResp.StatusCode);

        var activeAfterDone = await _ownerClient.GetAsync("/api/time-entries/active");
        Assert.AreEqual(HttpStatusCode.NoContent, activeAfterDone.StatusCode);
    }

    private async Task<BoardCustomFieldDto> CreateFieldAsync(
        Guid boardId,
        CreateBoardCustomFieldRequest request
    )
    {
        var resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{boardId}/custom-fields",
            request
        );
        Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        var dto = await resp.Content.ReadFromJsonAsync<BoardCustomFieldDto>();
        Assert.IsNotNull(dto);
        return dto;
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
