using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App.Core.Analytics;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Calendar;
using App.Core.Cards;
using App.Core.Portability;
using App.Core.Templates;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class AnalyticsPortabilityAndCalendarIntegrationTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _otherClient = null!;
    private HttpClient _anonClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _otherClient = _factory.CreateClient();
        _anonClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _otherClient.Dispose();
        _anonClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task FlowAnalytics_ComputesMetricsStageDistributionsAndEnforcesAccess()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "an-owner@example.com", "anowner");
        await RegisterAndAuthorizeAsync(_otherClient, "an-other@example.com", "another");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Analytics Lab", KeyPrefix: "ANL")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var activeCol = board.Columns.First(c => c.Title == "In Progress");
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var c1Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Finish API", StoryPoints: 5)
        );
        c1Resp.EnsureSuccessStatusCode();
        var c1 = await c1Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c1);

        var c2Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(activeCol.Id, Title: "Open Blocker", StoryPoints: 3)
        );
        c2Resp.EnsureSuccessStatusCode();

        // Move c1 Backlog -> Active -> Done so lead/cycle time transitions exist
        var m1 = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/move",
            new MoveCardRequest(activeCol.Id)
        );
        m1.EnsureSuccessStatusCode();
        var m2 = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        m2.EnsureSuccessStatusCode();

        // Non-member receives 403
        var forbiddenResp = await _otherClient.GetAsync(
            $"/api/boards/{board.Id}/analytics?days=30"
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        var analytics = await _ownerClient.GetFromJsonAsync<BoardFlowAnalyticsDto>(
            $"/api/boards/{board.Id}/analytics?days=14"
        );
        Assert.IsNotNull(analytics);
        Assert.AreEqual(14, analytics.WindowDays);
        Assert.AreEqual(1, analytics.ActiveCardCount);
        Assert.AreEqual(3m, analytics.ActiveStoryPoints);
        Assert.AreEqual(1, analytics.CompletedInWindowCount);
        Assert.AreEqual(5m, analytics.CompletedInWindowPoints);
        Assert.IsNotNull(analytics.AverageCycleTimeHours);
        Assert.IsNotNull(analytics.AverageLeadTimeHours);
        Assert.HasCount(board.Columns.Count, analytics.ColumnDistribution);
        Assert.HasCount(14, analytics.CumulativeFlow);
        Assert.AreEqual(1, analytics.CumulativeFlow[^1].DoneCards);
        Assert.AreEqual(1, analytics.CumulativeFlow[^1].ActiveCards);
        Assert.IsNotNull(analytics.FlowEfficiencyPercent);
        Assert.IsNotNull(analytics.AgingWip);
    }

    [TestMethod]
    public async Task FlowAnalytics_SupportsFiltersWeekendExclusionWindowCfdAndEpicBurnup()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "an-filt@example.com", "anfilt");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Analytics Filters", KeyPrefix: "ANF")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.IsNotNull(board.WorkItemTypes);

        var activeCol = board.Columns.First(c => c.Title == "In Progress");
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);
        var epicType = board.WorkItemTypes.First(t => t.Name == "Epic");
        var taskType = board.WorkItemTypes.First(t => t.Name == "Task");

        var labelResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/labels",
            new CreateBoardLabelRequest("Backend", "#2563eb")
        );
        labelResp.EnsureSuccessStatusCode();
        var label = await labelResp.Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(label);

        var epicResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                activeCol.Id,
                Title: "Analytics Epic",
                WorkItemTypeId: epicType.Id
            )
        );
        epicResp.EnsureSuccessStatusCode();
        var epic = await epicResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(epic);

        var childDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                doneCol.Id,
                Title: "Filtered Done Child",
                StoryPoints: 4,
                LabelIds: [label.Id],
                WorkItemTypeId: taskType.Id,
                ParentCardId: epic.Id
            )
        );
        childDoneResp.EnsureSuccessStatusCode();

        var childWipResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                activeCol.Id,
                Title: "Unfiltered Active Child",
                WorkItemTypeId: taskType.Id,
                ParentCardId: epic.Id
            )
        );
        childWipResp.EnsureSuccessStatusCode();

        var filtered = await _ownerClient.GetFromJsonAsync<BoardFlowAnalyticsDto>(
            $"/api/boards/{board.Id}/analytics?days=30&workItemTypeId={taskType.Id}&labelId={label.Id}&excludeWeekends=true&windowRelativeCfd=true"
        );
        Assert.IsNotNull(filtered);
        Assert.IsTrue(filtered.ExcludeWeekends);
        Assert.IsTrue(filtered.WindowRelativeCfd);
        Assert.AreEqual(1, filtered.CompletedInWindowCount);
        Assert.AreEqual(4m, filtered.CompletedInWindowPoints);
        Assert.AreEqual(0, filtered.ActiveCardCount);

        var full = await _ownerClient.GetFromJsonAsync<BoardFlowAnalyticsDto>(
            $"/api/boards/{board.Id}/analytics?days=30"
        );
        Assert.IsNotNull(full);
        Assert.IsNotNull(full.EpicBurnup);
        Assert.HasCount(1, full.EpicBurnup);
        Assert.AreEqual(2, full.EpicBurnup[0].TotalChildCards);
        Assert.AreEqual(1, full.EpicBurnup[0].CompletedChildCards);
        Assert.AreEqual(50, full.EpicBurnup[0].CompletionPercent);
        Assert.IsNotNull(full.AgingWip);
        Assert.IsTrue(full.AgingWip.Any(w => w.CardKey == epic.CardKey));
    }

    [TestMethod]
    public async Task Portability_JsonLosslessRoundTripCsvImportAndMarkdown_WorkEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "port-owner@example.com", "portowner");
        await RegisterAndAuthorizeAsync(_otherClient, "port-viewer@example.com", "portview");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Migration Board", KeyPrefix: "MIG")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Title == "To Do");

        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("portview", BoardRole.Viewer)
        );

        // Add custom field, card template, automation rule, cards with checklist & comment
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/custom-fields",
            new CreateBoardCustomFieldRequest("Env", CustomFieldType.Text)
        );
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/card-templates",
            new CreateCardTemplateRequest(
                "Bug Intake",
                "Bug: {{date}}",
                Priority: CardPriority.High
            )
        );
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Urgent Auto",
                true,
                AutomationTriggerType.CardCreated,
                ActionType: AutomationActionType.SetPriority,
                ActionPriority: CardPriority.Urgent
            )
        );

        var card1Resp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(todoCol.Id, Title: "Seed Task", StoryPoints: 2)
        );
        card1Resp.EnsureSuccessStatusCode();
        var card1 = await card1Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card1);

        var clResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card1.Id}/checklists",
            new CreateChecklistRequest("Steps")
        );
        clResp.EnsureSuccessStatusCode();
        var checklist = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card1.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Backup check")
        );

        // 1. Export JSON + Import JSON cleanly as a new board
        var jsonExportResp = await _ownerClient.GetAsync($"/api/boards/{board.Id}/export/json");
        Assert.AreEqual(HttpStatusCode.OK, jsonExportResp.StatusCode);
        var backupJson = await jsonExportResp.Content.ReadAsStringAsync();
        var backup = JsonSerializer.Deserialize<SlideBoardBackupDto>(backupJson, WebJson);
        Assert.IsNotNull(backup);
        Assert.HasCount(1, backup.Cards);
        Assert.HasCount(1, backup.CardTemplates);
        Assert.HasCount(1, backup.AutomationRules);

        var importJsonResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards/import/json",
            new ImportBoardJsonRequest(
                backup,
                TitleOverride: "Restored Migration",
                KeyPrefixOverride: "RMG"
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, importJsonResp.StatusCode);
        var importedBoard = await importJsonResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(importedBoard);
        Assert.AreEqual("Restored Migration", importedBoard.Title);
        Assert.AreEqual("RMG", importedBoard.KeyPrefix);
        Assert.HasCount(1, importedBoard.Cards);
        Assert.AreEqual(1, importedBoard.Cards[0].ChecklistItemCount);

        var importedTemplates = await _ownerClient.GetFromJsonAsync<List<CardTemplateDto>>(
            $"/api/boards/{importedBoard.Id}/card-templates"
        );
        Assert.IsNotNull(importedTemplates);
        Assert.HasCount(1, importedTemplates);

        // 2. CSV & Markdown export
        var csvExportResp = await _ownerClient.GetAsync($"/api/boards/{board.Id}/export/csv");
        Assert.AreEqual(HttpStatusCode.OK, csvExportResp.StatusCode);
        var csvText = await csvExportResp.Content.ReadAsStringAsync();
        Assert.Contains("MIG-1", csvText);
        Assert.Contains("Seed Task", csvText);

        var mdExportResp = await _ownerClient.GetAsync($"/api/boards/{board.Id}/export/markdown");
        Assert.AreEqual(HttpStatusCode.OK, mdExportResp.StatusCode);
        var mdText = await mdExportResp.Content.ReadAsStringAsync();
        Assert.Contains("# Migration Board (`MIG`)", mdText);
        Assert.Contains("- [ ] Backup check", mdText);

        // 3. Viewer cannot import CSV (403); Owner imports CSV with missing column & label creation + blank title warning
        var csvPayload =
            "CardTitle,TargetColumn,Prio,Pts,Tags\n"
            + "Write Docs,QA Review,High,3,\"Docs,Urgent\"\n"
            + ",To Do,Low,1,\n";

        var csvReq = new ImportBoardCsvRequest(
            csvPayload,
            new CsvColumnMapping(
                TitleColumn: "CardTitle",
                ColumnNameColumn: "TargetColumn",
                PriorityColumn: "Prio",
                StoryPointsColumn: "Pts",
                LabelsColumn: "Tags"
            )
        );

        var viewerImportResp = await _otherClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/import/csv",
            csvReq
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, viewerImportResp.StatusCode);

        var csvImportResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/import/csv",
            csvReq
        );
        Assert.AreEqual(HttpStatusCode.OK, csvImportResp.StatusCode);
        var csvResult = await csvImportResp.Content.ReadFromJsonAsync<CsvImportResultDto>();
        Assert.IsNotNull(csvResult);
        Assert.AreEqual(1, csvResult.ImportedCardCount);
        Assert.AreEqual(1, csvResult.CreatedColumnCount);
        Assert.AreEqual(1, csvResult.CreatedLabelCount); // Urgent already existed as default label; Docs created
        Assert.AreEqual(1, csvResult.SkippedRowCount);
        Assert.HasCount(1, csvResult.Warnings);
    }

    [TestMethod]
    public async Task PortabilityV2_SlideZipRoundTripAndSchemaV1BackCompat_WorkEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "zip-owner@example.com", "zipowner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Archive Board", KeyPrefix: "ARC", TimeZoneId: "UTC")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        Assert.IsNotNull(board.WorkItemTypes);

        var todoCol = board.Columns.First(c => c.Title == "To Do");
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);
        var epicType = board.WorkItemTypes.First(t => t.Name == "Epic");
        var taskType = board.WorkItemTypes.First(t => t.Name == "Task");

        // Create Epic parent
        var epicResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                todoCol.Id,
                Title: "Archive Epic",
                WorkItemTypeId: epicType.Id,
                EstimatedMinutes: 240
            )
        );
        epicResp.EnsureSuccessStatusCode();
        var epic = await epicResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(epic);

        // Create Child card with flag, resolution (in Done), estimate, and recurrence
        var childResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                doneCol.Id,
                Title: "Archive Child",
                WorkItemTypeId: taskType.Id,
                ParentCardId: epic.Id,
                EstimatedMinutes: 90,
                Resolution: "Completed",
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceIntervalValue: 2,
                RecurrenceIntervalUnit: RecurrenceIntervalUnit.Weeks,
                RecurrenceResetChecklists: false
            )
        );
        childResp.EnsureSuccessStatusCode();
        var child = await childResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(child);

        var flagResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{child.Id}/flag",
            new SetCardFlagRequest(true, "Verify in archive")
        );
        flagResp.EnsureSuccessStatusCode();

        // Upload a text attachment to child
        var payloadBytes = System.Text.Encoding.UTF8.GetBytes("lossless-archive-payload-123");
        using var uploadForm = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(payloadBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        uploadForm.Add(fileContent, "file", "spec.txt");
        var uploadResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/cards/{child.Id}/attachments",
            uploadForm
        );
        uploadResp.EnsureSuccessStatusCode();

        // Save a shared view
        var viewResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/views",
            new CreateSavedBoardViewRequest(
                "High Prio",
                "list",
                "{\"minPriority\":3}",
                IsShared: true
            )
        );
        viewResp.EnsureSuccessStatusCode();

        // Export v2 JSON and verify schemaVersion & v2 fields
        var jsonResp = await _ownerClient.GetAsync($"/api/boards/{board.Id}/export/json");
        jsonResp.EnsureSuccessStatusCode();
        var v2Backup = await jsonResp.Content.ReadFromJsonAsync<SlideBoardBackupDto>(WebJson);
        Assert.IsNotNull(v2Backup);
        Assert.AreEqual("2.0", v2Backup.SchemaVersion);
        Assert.AreEqual("UTC", v2Backup.TimeZoneId);
        Assert.IsNotNull(v2Backup.WorkItemTypes);
        Assert.IsGreaterThan(0, v2Backup.WorkItemTypes.Count);
        Assert.IsNotNull(v2Backup.ProjectBoards);
        Assert.IsGreaterThan(0, v2Backup.ProjectBoards.Count);
        Assert.IsNotNull(v2Backup.SavedViews);
        Assert.HasCount(1, v2Backup.SavedViews);

        // Export .slide.zip and re-import as a new board
        var zipResp = await _ownerClient.GetAsync($"/api/boards/{board.Id}/export/zip");
        Assert.AreEqual(HttpStatusCode.OK, zipResp.StatusCode);
        var zipBytes = await zipResp.Content.ReadAsByteArrayAsync();
        Assert.IsGreaterThan(0, zipBytes.Length);

        using var importForm = new MultipartFormDataContent();
        var zipContent = new ByteArrayContent(zipBytes);
        zipContent.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        importForm.Add(zipContent, "file", "arc-board.slide.zip");
        importForm.Add(new StringContent("Restored Archive"), "titleOverride");
        importForm.Add(new StringContent("RAR"), "keyPrefixOverride");

        var importZipResp = await _ownerClient.PostAsync("/api/boards/import/zip", importForm);
        Assert.AreEqual(HttpStatusCode.Created, importZipResp.StatusCode);
        var restored = await importZipResp.Content.ReadFromJsonAsync<BoardDetailDto>(WebJson);
        Assert.IsNotNull(restored);
        Assert.AreEqual("Restored Archive", restored.Title);
        Assert.AreEqual("RAR", restored.KeyPrefix);
        Assert.AreEqual("UTC", restored.TimeZoneId);
        Assert.HasCount(2, restored.Cards);
        Assert.HasCount(1, restored.SavedViews);

        var restoredEpic = restored.Cards.Single(c => c.Title == "Archive Epic");
        var restoredChild = restored.Cards.Single(c => c.Title == "Archive Child");
        Assert.AreEqual(restoredEpic.Id, restoredChild.ParentCardId);
        Assert.IsTrue(restoredChild.IsFlagged);
        Assert.AreEqual("Verify in archive", restoredChild.FlagNote);
        Assert.AreEqual("Completed", restoredChild.Resolution);
        Assert.AreEqual(90, restoredChild.EstimatedMinutes);
        Assert.AreEqual(CardRecurrenceFrequency.Weekly, restoredChild.RecurrenceFrequency);
        Assert.AreEqual(1, restoredChild.AttachmentCount);

        var restoredDetail = await _ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{restored.Id}/cards/{restoredChild.Id}"
        );
        Assert.IsNotNull(restoredDetail);
        Assert.HasCount(1, restoredDetail.Attachments);
        var dlResp = await _ownerClient.GetAsync(
            $"/api/boards/{restored.Id}/cards/{restoredChild.Id}/attachments/{restoredDetail.Attachments[0].Id}/download"
        );
        Assert.AreEqual(HttpStatusCode.OK, dlResp.StatusCode);
        var dlBytes = await dlResp.Content.ReadAsByteArrayAsync();
        CollectionAssert.AreEqual(payloadBytes, dlBytes);

        // Backward compatibility: Schema 1.0 JSON import without v2 fields seeds default workflow types/boards
        var v1ColId = Guid.NewGuid();
        var v1Backup = new SlideBoardBackupDto(
            SchemaVersion: "1.0",
            ExportedAt: DateTimeOffset.UtcNow,
            Title: "Legacy V1 Board",
            Description: null,
            KeyPrefix: "LEG",
            NextCardNumber: 2,
            Icon: "view_kanban",
            AccentColor: "#2563eb",
            BackgroundType: BoardBackgroundType.Default,
            BackgroundValue: null,
            DefaultCardDensity: CardDensity.Comfortable,
            Columns:
            [
                new BackupColumnDto(
                    v1ColId,
                    "To Do",
                    "V",
                    null,
                    null,
                    null,
                    false,
                    ColumnStage.Active,
                    false,
                    false
                ),
            ],
            Swimlanes: [],
            Labels: [],
            CustomFields: [],
            Cards:
            [
                new BackupCardDto(
                    Guid.NewGuid(),
                    v1ColId,
                    null,
                    1,
                    "LEG-1",
                    "Legacy Card",
                    null,
                    "V",
                    CardPriority.Medium,
                    null,
                    null,
                    null,
                    null,
                    null,
                    false,
                    null,
                    [],
                    [],
                    [],
                    [],
                    []
                ),
            ],
            Links: [],
            CardTemplates: [],
            RecurringRules: [],
            AutomationRules: []
        );

        var v1Resp = await _ownerClient.PostAsJsonAsync(
            "/api/boards/import/json",
            new ImportBoardJsonRequest(v1Backup)
        );
        Assert.AreEqual(HttpStatusCode.Created, v1Resp.StatusCode);
        var v1Board = await v1Resp.Content.ReadFromJsonAsync<BoardDetailDto>(WebJson);
        Assert.IsNotNull(v1Board);
        Assert.IsNotNull(v1Board.WorkItemTypes);
        Assert.IsGreaterThan(0, v1Board.WorkItemTypes.Count);
        Assert.IsNotNull(v1Board.ProjectBoards);
        Assert.IsGreaterThan(0, v1Board.ProjectBoards.Count);
    }

    [TestMethod]
    public async Task CalendarFeed_MintRotateRevokeAndAnonymousIcsFetch_WorkEndToEnd()
    {
        var owner = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "ics-owner@example.com",
            "icsown"
        );
        await RegisterAndAuthorizeAsync(_otherClient, "ics-other@example.com", "icsoth");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("ICS Schedule", KeyPrefix: "ICS")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        // Due-dated card included; undated card & other user's card excluded
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                col.Id,
                Title: "Ship ICS Feed",
                DueDate: DateTimeOffset.UtcNow.AddDays(2),
                AssigneeIds: [owner.Id]
            )
        );
        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(col.Id, Title: "Undated Backlog Item", AssigneeIds: [owner.Id])
        );

        var otherBoardResp = await _otherClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Private Other Board", KeyPrefix: "OTH")
        );
        otherBoardResp.EnsureSuccessStatusCode();
        var otherBoard = await otherBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(otherBoard);
        await _otherClient.PostAsJsonAsync(
            $"/api/boards/{otherBoard.Id}/cards",
            new CreateCardRequest(
                otherBoard.Columns[0].Id,
                Title: "Secret Other Task",
                DueDate: DateTimeOffset.UtcNow.AddDays(1)
            )
        );

        var mint1Resp = await _ownerClient.PostAsync("/api/calendar/feed/token", null);
        Assert.AreEqual(HttpStatusCode.OK, mint1Resp.StatusCode);
        var token1 = await mint1Resp.Content.ReadFromJsonAsync<CalendarFeedTokenDto>();
        Assert.IsNotNull(token1);
        Assert.IsTrue(token1.HasToken);
        Assert.IsTrue(token1.IsActive);
        Assert.IsNotNull(token1.FeedPath);

        var icsResp = await _anonClient.GetAsync(token1.FeedPath);
        Assert.AreEqual(HttpStatusCode.OK, icsResp.StatusCode);
        Assert.AreEqual("text/calendar", icsResp.Content.Headers.ContentType?.MediaType);
        var icsText = await icsResp.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VCALENDAR", icsText);
        Assert.Contains("BEGIN:VEVENT", icsText);
        Assert.Contains("BEGIN:VTODO", icsText);
        Assert.Contains("Ship ICS Feed", icsText);
        Assert.DoesNotContain("Undated Backlog Item", icsText);
        Assert.DoesNotContain("Secret Other Task", icsText);

        // Rotate token -> old URL 404, new URL 200
        var rotateResp = await _ownerClient.PostAsync("/api/calendar/feed/token", null);
        Assert.AreEqual(HttpStatusCode.OK, rotateResp.StatusCode);
        var token2 = await rotateResp.Content.ReadFromJsonAsync<CalendarFeedTokenDto>();
        Assert.IsNotNull(token2);
        Assert.AreNotEqual(token1.Token, token2.Token);

        var staleResp = await _anonClient.GetAsync(token1.FeedPath);
        Assert.AreEqual(HttpStatusCode.NotFound, staleResp.StatusCode);

        var freshResp = await _anonClient.GetAsync(token2.FeedPath);
        Assert.AreEqual(HttpStatusCode.OK, freshResp.StatusCode);

        // Revoke -> 404
        var revokeResp = await _ownerClient.DeleteAsync("/api/calendar/feed/token");
        Assert.AreEqual(HttpStatusCode.NoContent, revokeResp.StatusCode);

        var revokedResp = await _anonClient.GetAsync(token2.FeedPath);
        Assert.AreEqual(HttpStatusCode.NotFound, revokedResp.StatusCode);
    }

    [TestMethod]
    public async Task CalendarFeed_IncludeUnassignedInFocus_IncludesUnassignedDueCardsOnSharedBoards()
    {
        var owner = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "ics-shared-owner@example.com",
            "icsshown"
        );
        var collab = await RegisterAndAuthorizeAsync(
            _otherClient,
            "ics-shared-collab@example.com",
            "icsshcol"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Shared Chores ICS", KeyPrefix: "SCI")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/sharing/members",
                new AddBoardMemberRequest(collab.Username, BoardRole.Editor)
            )
        ).EnsureSuccessStatusCode();

        var dueDate = DateTimeOffset.UtcNow.AddDays(2);
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(col.Id, Title: "Mow lawn", DueDate: dueDate)
            )
        ).EnsureSuccessStatusCode();
        (
            await _ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    col.Id,
                    Title: "Owner task",
                    DueDate: dueDate,
                    AssigneeIds: [owner.Id]
                )
            )
        ).EnsureSuccessStatusCode();

        var tokenResp = await _otherClient.PostAsync("/api/calendar/feed/token", null);
        tokenResp.EnsureSuccessStatusCode();
        var feedToken = await tokenResp.Content.ReadFromJsonAsync<CalendarFeedTokenDto>();
        Assert.IsNotNull(feedToken?.FeedPath);

        var beforeIcs = await _anonClient.GetStringAsync(feedToken.FeedPath);
        Assert.DoesNotContain("Mow lawn", beforeIcs, StringComparison.Ordinal);
        Assert.DoesNotContain("Owner task", beforeIcs, StringComparison.Ordinal);

        (
            await _ownerClient.PutAsJsonAsync(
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
                    FeatureSettings: (
                        board.FeatureSettings ?? BoardFeatureSettingsDto.FullDefault
                    ) with
                    {
                        IncludeUnassignedInFocus = true,
                    }
                )
            )
        ).EnsureSuccessStatusCode();

        var afterIcs = await _anonClient.GetStringAsync(feedToken.FeedPath);
        Assert.Contains("Mow lawn", afterIcs, StringComparison.Ordinal);
        Assert.DoesNotContain("Owner task", afterIcs, StringComparison.Ordinal);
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
