using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Templates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class TemplatesAndRecurrenceIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _otherClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _otherClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _otherClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task BoardTemplates_BuiltInAndCustomLifecycle_WorksEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "tpl-owner@example.com", "tplowner");
        await RegisterAndAuthorizeAsync(_otherClient, "tpl-other@example.com", "tplother");

        // 1. Built-in templates returned by default
        var builtIns = await _ownerClient.GetFromJsonAsync<List<BoardTemplateDto>>(
            "/api/templates/boards"
        );
        Assert.IsNotNull(builtIns);
        Assert.HasCount(5, builtIns);
        Assert.IsTrue(builtIns.All(t => t.IsBuiltIn));
        Assert.IsTrue(builtIns.Any(t => t.TemplateKey == "personal-sprint"));
        Assert.IsTrue(builtIns.Any(t => t.TemplateKey == "household-chores"));

        // 2. Create board from built-in template
        var createResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest("personal-sprint", "Q1 Focus Sprint", "SPRINT")
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var sprintBoard = await createResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(sprintBoard);
        Assert.AreEqual("Q1 Focus Sprint", sprintBoard.Title);
        Assert.AreEqual("SPRINT", sprintBoard.KeyPrefix);
        Assert.HasCount(4, sprintBoard.Columns);
        Assert.HasCount(4, sprintBoard.Labels);
        Assert.HasCount(1, sprintBoard.CustomFields);
        Assert.AreEqual(3, sprintBoard.Columns[2].WipLimit);

        // 3. Save existing board as custom template
        var saveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/templates/boards/from-board/{sprintBoard.Id}",
            new SaveBoardAsTemplateRequest("Team Sprint Clone", "Reusable sprint layout")
        );
        Assert.AreEqual(HttpStatusCode.Created, saveResp.StatusCode);
        var customTemplate = await saveResp.Content.ReadFromJsonAsync<BoardTemplateDto>();
        Assert.IsNotNull(customTemplate);
        Assert.IsFalse(customTemplate.IsBuiltIn);
        Assert.IsNotNull(customTemplate.Id);
        Assert.IsTrue(customTemplate.TemplateKey.StartsWith("custom:", StringComparison.Ordinal));

        // 4. Create second board from custom template
        var cloneResp = await _ownerClient.PostAsJsonAsync(
            "/api/templates/boards/instantiate",
            new CreateBoardFromTemplateRequest(customTemplate.TemplateKey, "Q2 Sprint", "Q2SP")
        );
        Assert.AreEqual(HttpStatusCode.Created, cloneResp.StatusCode);
        var cloneBoard = await cloneResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(cloneBoard);
        Assert.HasCount(4, cloneBoard.Columns);
        Assert.HasCount(4, cloneBoard.Labels);
        Assert.HasCount(1, cloneBoard.CustomFields);

        // 5. Other user cannot delete owner's custom template; owner can
        var forbiddenDelete = await _otherClient.DeleteAsync(
            $"/api/templates/boards/{customTemplate.Id}"
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        var deleteResp = await _ownerClient.DeleteAsync(
            $"/api/templates/boards/{customTemplate.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, deleteResp.StatusCode);
    }

    [TestMethod]
    public async Task CardTemplates_CrudInstantiateTokenExpansionAndCleanup_WorkEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "ct-owner@example.com", "ctowner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Engineering Hub", KeyPrefix: "ENG")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];
        var bugLabel = board.Labels[0];

        // 1. Create card template with title tokens, label, and checklist
        var createCtResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/card-templates",
            new CreateCardTemplateRequest(
                Name: "Daily Release Check",
                TitlePattern: "Release {{date}} ({{weekday}})",
                DescriptionMarkdown: "Run smoke suite before deploy.",
                Priority: CardPriority.High,
                StoryPoints: 3,
                CoverColor: "#2563eb",
                LabelIds: [bugLabel.Id],
                Checklists: [new CardTemplateChecklistDef("Checklist", ["Build", "Verify"])]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createCtResp.StatusCode);
        var cardTemplate = await createCtResp.Content.ReadFromJsonAsync<CardTemplateDto>();
        Assert.IsNotNull(cardTemplate);
        Assert.AreEqual("Daily Release Check", cardTemplate.Name);
        Assert.HasCount(1, cardTemplate.Checklists);

        // 2. Update template
        var updateResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/card-templates/{cardTemplate.Id}",
            new UpdateCardTemplateRequest(
                Name: "Daily Release Check v2",
                TitlePattern: "Release {{date}}",
                DescriptionMarkdown: "Updated runbook.",
                Priority: CardPriority.Urgent,
                StoryPoints: 5,
                CoverColor: "#dc2626",
                LabelIds: [bugLabel.Id],
                Checklists: [new CardTemplateChecklistDef("Gate", ["Lint", "Tests"])]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);

        // 3. Instantiate card from template
        var instantiateResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/card-templates/{cardTemplate.Id}/instantiate",
            new InstantiateCardTemplateRequest(col.Id)
        );
        Assert.AreEqual(HttpStatusCode.Created, instantiateResp.StatusCode);
        var card = await instantiateResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        Assert.IsTrue(card.Title.Contains(today, StringComparison.Ordinal));
        Assert.AreEqual(CardPriority.Urgent, card.Priority);
        Assert.AreEqual(5m, card.StoryPoints);
        Assert.HasCount(1, card.LabelIds);
        Assert.AreEqual(bugLabel.Id, card.LabelIds[0]);
        Assert.HasCount(1, card.Checklists);
        Assert.HasCount(2, card.Checklists[0].Items);

        // 4. Delete template
        var delResp = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/card-templates/{cardTemplate.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [TestMethod]
    public async Task RecurringCardRules_RunNowDueProcessingOnMoveToDoneAndSafeDeletes_WorkEndToEnd()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "rec-owner@example.com", "recowner");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Ops Cadence", KeyPrefix: "OPS")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var templateResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/card-templates",
            new CreateCardTemplateRequest(
                "Triage Steps",
                "Standup {{date}}",
                Checklists: [new CardTemplateChecklistDef("Notes", ["Metrics", "Blockers"])]
            )
        );
        templateResp.EnsureSuccessStatusCode();
        var template = await templateResp.Content.ReadFromJsonAsync<CardTemplateDto>();
        Assert.IsNotNull(template);

        var sourceCardResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Sprint Review Prep")
        );
        sourceCardResp.EnsureSuccessStatusCode();
        var sourceCard = await sourceCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(sourceCard);

        // 1. Weekly rule + Run Now
        var weeklyResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "Weekly Ops Sync",
                TitlePattern: "Ops Sync {{date}}",
                DescriptionMarkdown: null,
                Priority: CardPriority.Medium,
                TargetColumnId: activeCol.Id,
                CardTemplateId: template.Id,
                Frequency: RecurrenceFrequency.Weekly,
                IntervalDays: 7,
                NextRunAt: DateTimeOffset.UtcNow.AddMinutes(-5)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, weeklyResp.StatusCode);
        var weeklyRule = await weeklyResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(weeklyRule);

        var runNowResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/recurring-rules/{weeklyRule.Id}/run-now",
            null
        );
        Assert.AreEqual(HttpStatusCode.Created, runNowResp.StatusCode);
        var spawnedByRunNow = await runNowResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(spawnedByRunNow);
        Assert.HasCount(1, spawnedByRunNow.Checklists);
        Assert.IsTrue(
            spawnedByRunNow.Activities.Any(a => a.EventType == CardActivityType.RecurringCreated)
        );

        // Verify schedule advanced past now
        var rulesAfterRun = await _ownerClient.GetFromJsonAsync<List<RecurringCardRuleDto>>(
            $"/api/boards/{board.Id}/recurring-rules"
        );
        Assert.IsNotNull(rulesAfterRun);
        Assert.IsTrue(rulesAfterRun[0].NextRunAt > DateTimeOffset.UtcNow.AddDays(5));

        // 2. Due rule picked up by ProcessDueRulesAsync
        var customResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "Custom 5-Day Audit",
                TitlePattern: "Security Check {{date}}",
                DescriptionMarkdown: "Review tokens.",
                Priority: CardPriority.High,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.CustomDays,
                IntervalDays: 5,
                NextRunAt: DateTimeOffset.UtcNow.AddMinutes(-15)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, customResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var recurringService =
                scope.ServiceProvider.GetRequiredService<IRecurringCardService>();
            var processed = await recurringService.ProcessDueRulesAsync();
            Assert.AreEqual(1, processed);
        }

        // 3. OnMoveToDone triggers fresh card when linked source card moves to Done
        var onDoneResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "Next Sprint Review",
                TitlePattern: "Sprint Review Follow-Up",
                DescriptionMarkdown: null,
                Priority: CardPriority.Low,
                TargetColumnId: backlogCol.Id,
                SourceCardId: sourceCard.Id,
                Frequency: RecurrenceFrequency.OnMoveToDone
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, onDoneResp.StatusCode);

        var moveResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{sourceCard.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        var boardDetail = await _ownerClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{board.Id}"
        );
        Assert.IsNotNull(boardDetail);
        Assert.IsTrue(
            boardDetail.Cards.Any(c =>
                c.Title == "Sprint Review Follow-Up" && c.ColumnId == backlogCol.Id
            )
        );

        // 4. Clean deletions with recurring rules and templates attached
        var delSourceCard = await _ownerClient.DeleteAsync(
            $"/api/boards/{board.Id}/cards/{sourceCard.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delSourceCard.StatusCode);

        var delBoard = await _ownerClient.DeleteAsync($"/api/boards/{board.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, delBoard.StatusCode);
    }

    [TestMethod]
    public async Task RecurringCardRules_MonthlyOrdinalWeekdayAndLastDayOfMonth_PersistAndSchedule()
    {
        await RegisterAndAuthorizeAsync(_ownerClient, "rec-monthly@example.com", "recmonthly");

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Monthly Rules Board", KeyPrefix: "MRB")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // Create rule for 1st Sunday of each month
        var createResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "First Sunday Maintenance",
                TitlePattern: "House Check {{date}}",
                DescriptionMarkdown: "Check smoke detectors.",
                Priority: CardPriority.Medium,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.Monthly,
                IntervalDays: 30,
                MonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
                MonthlyOrdinal: RecurrenceMonthlyOrdinal.First,
                MonthlyDayType: RecurrenceMonthlyDayType.Sunday
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(created);
        Assert.AreEqual(RecurrenceMonthlyPattern.OrdinalWeekday, created.MonthlyPattern);
        Assert.AreEqual(RecurrenceMonthlyOrdinal.First, created.MonthlyOrdinal);
        Assert.AreEqual(RecurrenceMonthlyDayType.Sunday, created.MonthlyDayType);
        Assert.AreEqual(DayOfWeek.Sunday, created.NextRunAt.UtcDateTime.DayOfWeek);
        Assert.IsLessThanOrEqualTo(7, created.NextRunAt.UtcDateTime.Day);

        // Update rule to Last day of month and confirm NextRunAt recalculates
        var updateResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules/{created.Id}",
            new UpdateRecurringCardRuleRequest(
                Name: "Month-End Audit",
                TitlePattern: "Month-End {{date}}",
                DescriptionMarkdown: "Close books.",
                Priority: CardPriority.High,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.Monthly,
                IntervalDays: 30,
                MonthlyPattern: RecurrenceMonthlyPattern.LastDayOfMonth
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(updated);
        Assert.AreEqual(RecurrenceMonthlyPattern.LastDayOfMonth, updated.MonthlyPattern);
        Assert.IsNull(updated.MonthlyOrdinal);
        Assert.IsNull(updated.MonthlyDayType);
        var expectedLastDay = DateTime.DaysInMonth(
            updated.NextRunAt.UtcDateTime.Year,
            updated.NextRunAt.UtcDateTime.Month
        );
        Assert.AreEqual(expectedLastDay, updated.NextRunAt.UtcDateTime.Day);

        // Run now creates card and preserves rule schedule
        var runNowResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/recurring-rules/{updated.Id}/run-now",
            null
        );
        Assert.AreEqual(HttpStatusCode.Created, runNowResp.StatusCode);
        var spawned = await runNowResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(spawned);
        Assert.Contains("Month-End ", spawned.Title);
    }

    [TestMethod]
    public async Task RecurringCardRules_WeeklyWeekdaysAndCustomSchedules_PersistComputeNextRunAndSpawn()
    {
        var auth = await RegisterAndAuthorizeAsync(
            _ownerClient,
            "rec-custom@example.com",
            "reccustom"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Custom Rules Board", KeyPrefix: "CRB")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var activeCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // 1. Weekly with Every weekday (Mon-Fri = 62)
        var weekdayResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "Weekday Standup",
                TitlePattern: "Standup {{date}}",
                DescriptionMarkdown: null,
                Priority: CardPriority.Medium,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.Weekly,
                IntervalDays: 7,
                IntervalUnit: RecurrenceIntervalUnit.Weeks,
                IntervalValue: 1,
                DaysOfWeek: 62
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, weekdayResp.StatusCode);
        var weekdayRule = await weekdayResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(weekdayRule);
        Assert.AreEqual(RecurrenceFrequency.Weekly, weekdayRule.Frequency);
        Assert.AreEqual(RecurrenceIntervalUnit.Weeks, weekdayRule.IntervalUnit);
        Assert.AreEqual(1, weekdayRule.IntervalValue);
        Assert.AreEqual(62, weekdayRule.DaysOfWeek);
        Assert.AreNotEqual(DayOfWeek.Saturday, weekdayRule.NextRunAt.UtcDateTime.DayOfWeek);
        Assert.AreNotEqual(DayOfWeek.Sunday, weekdayRule.NextRunAt.UtcDateTime.DayOfWeek);

        // 2. Update to Custom: every 2 weeks on Tue (4) + Thu (16) = 20
        var biweeklyUpdateResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules/{weekdayRule.Id}",
            new UpdateRecurringCardRuleRequest(
                Name: "Biweekly Sync",
                TitlePattern: "Sync {{date}}",
                DescriptionMarkdown: null,
                Priority: CardPriority.High,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.Custom,
                IntervalDays: 14,
                IntervalUnit: RecurrenceIntervalUnit.Weeks,
                IntervalValue: 2,
                DaysOfWeek: 20
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, biweeklyUpdateResp.StatusCode);
        var biweeklyRule =
            await biweeklyUpdateResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(biweeklyRule);
        Assert.AreEqual(RecurrenceFrequency.Custom, biweeklyRule.Frequency);
        Assert.AreEqual(RecurrenceIntervalUnit.Weeks, biweeklyRule.IntervalUnit);
        Assert.AreEqual(2, biweeklyRule.IntervalValue);
        Assert.AreEqual(20, biweeklyRule.DaysOfWeek);
        Assert.IsTrue(
            biweeklyRule.NextRunAt.UtcDateTime.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday
        );

        // 3. Create Custom every 3 months on 2nd Friday and run now
        var quarterlyResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/recurring-rules",
            new CreateRecurringCardRuleRequest(
                Name: "Quarterly Security Audit",
                TitlePattern: "Quarterly Audit {{date}}",
                DescriptionMarkdown: "Check access logs.",
                Priority: CardPriority.Urgent,
                TargetColumnId: activeCol.Id,
                Frequency: RecurrenceFrequency.Custom,
                IntervalDays: 90,
                MonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
                MonthlyOrdinal: RecurrenceMonthlyOrdinal.Second,
                MonthlyDayType: RecurrenceMonthlyDayType.Friday,
                IntervalUnit: RecurrenceIntervalUnit.Months,
                IntervalValue: 3
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, quarterlyResp.StatusCode);
        var quarterlyRule = await quarterlyResp.Content.ReadFromJsonAsync<RecurringCardRuleDto>();
        Assert.IsNotNull(quarterlyRule);
        Assert.AreEqual(RecurrenceFrequency.Custom, quarterlyRule.Frequency);
        Assert.AreEqual(RecurrenceIntervalUnit.Months, quarterlyRule.IntervalUnit);
        Assert.AreEqual(3, quarterlyRule.IntervalValue);
        Assert.AreEqual(RecurrenceMonthlyPattern.OrdinalWeekday, quarterlyRule.MonthlyPattern);
        Assert.AreEqual(RecurrenceMonthlyOrdinal.Second, quarterlyRule.MonthlyOrdinal);
        Assert.AreEqual(RecurrenceMonthlyDayType.Friday, quarterlyRule.MonthlyDayType);
        Assert.AreEqual(DayOfWeek.Friday, quarterlyRule.NextRunAt.UtcDateTime.DayOfWeek);
        Assert.IsTrue(quarterlyRule.NextRunAt.UtcDateTime.Day is >= 8 and <= 14);

        var runNowResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/recurring-rules/{quarterlyRule.Id}/run-now",
            null
        );
        Assert.AreEqual(HttpStatusCode.Created, runNowResp.StatusCode);
        var spawned = await runNowResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(spawned);
        Assert.Contains("Quarterly Audit ", spawned.Title);
        Assert.IsNotNull(spawned.WorkItemTypeId);

        // Card-level requeue preserves assignees and checklist item assignees
        var cardWithAssigneeResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                activeCol.Id,
                Title: "Assigned Weekly Chore",
                AssigneeIds: [auth.Id],
                RecurrenceFrequency: CardRecurrenceFrequency.Weekly,
                RecurrenceTargetColumnId: activeCol.Id
            )
        );
        cardWithAssigneeResp.EnsureSuccessStatusCode();
        var recurringCard = await cardWithAssigneeResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(recurringCard);

        var clResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{recurringCard.Id}/checklists",
            new CreateChecklistRequest("Routine")
        );
        clResp.EnsureSuccessStatusCode();
        var cl = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(cl);

        var clItemResp = await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{recurringCard.Id}/checklists/{cl.Id}/items",
            new CreateChecklistItemRequest("Sweep floor", AssigneeId: auth.Id)
        );
        clItemResp.EnsureSuccessStatusCode();

        var requeueResp = await _ownerClient.PostAsync(
            $"/api/boards/{board.Id}/cards/{recurringCard.Id}/requeue",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, requeueResp.StatusCode);
        var requeuedCard = await requeueResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(requeuedCard);
        Assert.IsTrue(requeuedCard.Assignees.Any(a => a.UserId == auth.Id));
        Assert.AreEqual(auth.Id, requeuedCard.Checklists[0].Items[0].AssigneeId);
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
