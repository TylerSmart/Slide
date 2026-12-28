using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Email;
using App.Core.Notifications;
using App.Core.Push;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class AutomationsNotificationsAndWebhooksIntegrationTests
{
    private sealed class RecordingEmailSender : IEmailSender
    {
        public bool IsConfigured => true;

        public ConcurrentQueue<(
            string ToEmail,
            string Subject,
            string HtmlBody,
            string TextBody
        )> Sent { get; } = new();

        public Task<bool> SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string textBody,
            CancellationToken cancellationToken = default
        )
        {
            Sent.Enqueue((toEmail, subject, htmlBody, textBody));
            return Task.FromResult(true);
        }
    }

    private sealed class RecordingWebhookSender : IWebhookSender
    {
        public ConcurrentQueue<(
            string Url,
            WebhookFormat Format,
            string? Secret,
            WebhookDispatchPayload Payload
        )> Deliveries { get; } = new();

        public Task<WebhookSendResult> SendAsync(
            string url,
            WebhookFormat format,
            string? secret,
            WebhookDispatchPayload payload,
            CancellationToken cancellationToken = default
        )
        {
            Deliveries.Enqueue((url, format, secret, payload));
            return Task.FromResult(new WebhookSendResult(true, 200, null));
        }
    }

    private sealed class RecordingPushNotificationService : IPushNotificationService
    {
        public ConcurrentQueue<(Guid UserId, PushNotificationMessage Message)> Sent { get; } =
            new();

        public Task<PushConfigDto> GetConfigAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new PushConfigDto(true, "test-public-key"));

        public Task<IReadOnlyList<PushSubscriptionDto>> GetUserSubscriptionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<PushSubscriptionDto>>([]);

        public Task<PushSubscriptionDto> SubscribeAsync(
            Guid userId,
            RegisterPushSubscriptionRequest request,
            CancellationToken cancellationToken = default
        ) => throw new NotImplementedException();

        public Task<PushSubscriptionDto?> UpdateSubscriptionAsync(
            Guid userId,
            Guid subscriptionId,
            UpdatePushSubscriptionRequest request,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<PushSubscriptionDto?>(null);

        public Task<bool> UnsubscribeByEndpointAsync(
            Guid userId,
            string endpoint,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);

        public Task<bool> DeleteSubscriptionAsync(
            Guid userId,
            Guid subscriptionId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);

        public Task<PushDispatchResultDto> SendTestToUserAsync(
            Guid userId,
            Guid? subscriptionId = null,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new PushDispatchResultDto(1, 1, 0, 0, []));

        public Task<PushDispatchResultDto> SendToUserAsync(
            Guid userId,
            PushNotificationMessage message,
            CancellationToken cancellationToken = default
        )
        {
            Sent.Enqueue((userId, message));
            return Task.FromResult(new PushDispatchResultDto(1, 1, 0, 0, []));
        }

        public Task<PushDispatchResultDto> SendToUsersAsync(
            IEnumerable<Guid> userIds,
            PushNotificationMessage message,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new PushDispatchResultDto(0, 0, 0, 0, []));

        public Task<PushDispatchResultDto> SendToAllSubscribedUsersAsync(
            PushNotificationMessage message,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new PushDispatchResultDto(0, 0, 0, 0, []));
    }

    [TestMethod]
    public async Task AutomationRules_TriggersActionsStopTimersAndCyclePrevention_WorkEndToEnd()
    {
        using var factory = new AppWebApplicationFactory();
        using var ownerClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(ownerClient, "auto-owner@example.com", "autoown");

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Automation Lab", KeyPrefix: "AUTO")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var todoCol = board.Columns.First(c => c.Title == "To Do");
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);
        var bugLabel = board.Labels[0];

        // Rule 1: CardCreated -> SetPriority(Urgent)
        var r1Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Urgent New Cards",
                IsEnabled: true,
                TriggerType: AutomationTriggerType.CardCreated,
                ActionType: AutomationActionType.SetPriority,
                ActionPriority: CardPriority.Urgent
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, r1Resp.StatusCode);

        // Rule 2: CardMovedToColumn(To Do) -> AddLabel
        var r2Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Tag On ToDo",
                IsEnabled: true,
                TriggerType: AutomationTriggerType.CardMovedToColumn,
                TriggerColumnId: todoCol.Id,
                ActionType: AutomationActionType.AddLabel,
                ActionLabelId: bugLabel.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, r2Resp.StatusCode);

        // Rule 3: CardMovedToStage(Done) -> StopActiveTimers
        var r3Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Stop Timers On Done",
                IsEnabled: true,
                TriggerType: AutomationTriggerType.CardMovedToStage,
                TriggerStage: ColumnStage.Done,
                ActionType: AutomationActionType.StopActiveTimers
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, r3Resp.StatusCode);

        // Rule 4: ChecklistCompleted -> MoveToColumn(Done)
        var r4Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Advance Completed Checklist",
                IsEnabled: true,
                TriggerType: AutomationTriggerType.ChecklistCompleted,
                ActionType: AutomationActionType.MoveToColumn,
                ActionColumnId: doneCol.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, r4Resp.StatusCode);

        // Create card -> triggers Rule 1 (Urgent)
        var cardResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Fix Gateway Timeout")
        );
        cardResp.EnsureSuccessStatusCode();
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);
        Assert.AreEqual(CardPriority.Urgent, card.Priority);
        Assert.IsTrue(card.Activities.Any(a => a.EventType == CardActivityType.AutomationApplied));

        // Move card to To Do -> triggers Rule 2 (AddLabel)
        var moveTodoResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/move",
            new MoveCardRequest(todoCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveTodoResp.StatusCode);
        var movedCard = await moveTodoResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(movedCard);
        Assert.IsTrue(movedCard.LabelIds.Contains(bugLabel.Id));

        // Start timer, add checklist item, complete it -> Rule 4 moves to Done -> Rule 3 stops timer!
        var timerResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/time-entries/start",
            new { }
        );
        Assert.AreEqual(HttpStatusCode.Created, timerResp.StatusCode);

        var clResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists",
            new CreateChecklistRequest("QA")
        );
        clResp.EnsureSuccessStatusCode();
        var checklist = await clResp.Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(checklist);

        var itemResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists/{checklist.Id}/items",
            new CreateChecklistItemRequest("Run smoke check")
        );
        itemResp.EnsureSuccessStatusCode();
        var item = await itemResp.Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);

        var toggleResp = await ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/checklists/{checklist.Id}/items/{item.Id}",
            new UpdateChecklistItemRequest("Run smoke check", IsCompleted: true)
        );
        Assert.AreEqual(HttpStatusCode.OK, toggleResp.StatusCode);

        var cardAfterChecklist = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(cardAfterChecklist);
        Assert.AreEqual(doneCol.Id, cardAfterChecklist.ColumnId);
        Assert.HasCount(1, cardAfterChecklist.TimeEntries);
        Assert.IsNotNull(cardAfterChecklist.TimeEntries[0].EndedAt);

        // Cycle prevention test: Col ToDo -> InProgress and InProgress -> ToDo must terminate after 1 cycle!
        var cycleBoardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Cycle Guard Board", KeyPrefix: "CYC")
        );
        cycleBoardResp.EnsureSuccessStatusCode();
        var cycleBoard = await cycleBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(cycleBoard);
        var c0 = cycleBoard.Columns[0];
        var c1 = cycleBoard.Columns[1];
        var c2 = cycleBoard.Columns[2];

        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{cycleBoard.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Ping",
                true,
                AutomationTriggerType.CardMovedToColumn,
                TriggerColumnId: c1.Id,
                ActionType: AutomationActionType.MoveToColumn,
                ActionColumnId: c2.Id
            )
        );
        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{cycleBoard.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Pong",
                true,
                AutomationTriggerType.CardMovedToColumn,
                TriggerColumnId: c2.Id,
                ActionType: AutomationActionType.MoveToColumn,
                ActionColumnId: c1.Id
            )
        );

        var cycCardResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{cycleBoard.Id}/cards",
            new CreateCardRequest(c0.Id, Title: "Loop Card")
        );
        cycCardResp.EnsureSuccessStatusCode();
        var cycCard = await cycCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(cycCard);

        var cycMoveResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{cycleBoard.Id}/cards/{cycCard.Id}/move",
            new MoveCardRequest(c1.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, cycMoveResp.StatusCode);

        var cycleRules = await ownerClient.GetFromJsonAsync<List<BoardAutomationRuleDto>>(
            $"/api/boards/{cycleBoard.Id}/automations"
        );
        Assert.IsNotNull(cycleRules);
        Assert.HasCount(2, cycleRules);
        Assert.IsTrue(cycleRules.All(r => r.ExecutionCount == 1));
    }

    [TestMethod]
    public async Task Notifications_MentionsSharesDueScanQuietHoursAndPreferences_WorkEndToEnd()
    {
        var pushRecorder = new RecordingPushNotificationService();
        using var baseFactory = new AppWebApplicationFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(pushRecorder);
            });
        });

        using var aliceClient = factory.CreateClient();
        using var bobClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(aliceClient, "alice-n@example.com", "alice");
        var bob = await RegisterAndAuthorizeAsync(bobClient, "bob-n@example.com", "bob");

        var boardResp = await aliceClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Notify Board", KeyPrefix: "NTF")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        // 1. Share board with bob -> BoardShared notification + push bridge
        var shareResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("bob", BoardRole.Editor)
        );
        Assert.AreEqual(HttpStatusCode.Created, shareResp.StatusCode);

        // 2. Assign bob to card due tomorrow -> CardAssigned notification
        var tomorrowUtc = new DateTimeOffset(
            DateTimeOffset.UtcNow.UtcDateTime.Date.AddDays(1),
            TimeSpan.Zero
        ).AddHours(12);
        var cardResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                col.Id,
                Title: "Verify Alerting",
                DueDate: tomorrowUtc,
                AssigneeIds: [bob.Id]
            )
        );
        cardResp.EnsureSuccessStatusCode();
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        // 3. Mention @bob in comment -> Mentioned notification (single notification, not duplicated as CommentAdded)
        var commentResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/comments",
            new CreateCommentRequest("Hey @bob please check logs!")
        );
        Assert.AreEqual(HttpStatusCode.Created, commentResp.StatusCode);

        // 4. Due-date scan creates DueSoon (day before) once at/after reminder time and deduplicates on rerun
        var scanTime = new DateTimeOffset(
            DateTimeOffset.UtcNow.UtcDateTime.Date,
            TimeSpan.Zero
        ).AddHours(9);
        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var firstScan = await notifSvc.ScanDueNotificationsAsync(scanTime);
            var secondScan = await notifSvc.ScanDueNotificationsAsync(scanTime);
            Assert.AreEqual(1, firstScan);
            Assert.AreEqual(0, secondScan);
        }

        var bobFeed = await bobClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(bobFeed);
        Assert.AreEqual(4, bobFeed.UnreadCount);
        Assert.HasCount(4, bobFeed.Items);
        Assert.IsTrue(bobFeed.Items.Any(i => i.Type == NotificationType.BoardShared));
        Assert.IsTrue(bobFeed.Items.Any(i => i.Type == NotificationType.CardAssigned));
        Assert.IsTrue(bobFeed.Items.Any(i => i.Type == NotificationType.Mentioned));
        Assert.IsTrue(bobFeed.Items.Any(i => i.Type == NotificationType.DueSoon));
        Assert.IsGreaterThanOrEqualTo(4, pushRecorder.Sent.Count);

        // 5. Mark single read & mark all read
        var markOne = await bobClient.PostAsync(
            $"/api/notifications/{bobFeed.Items[0].Id}/read",
            null
        );
        Assert.AreEqual(HttpStatusCode.NoContent, markOne.StatusCode);

        var unreadObj = await bobClient.GetFromJsonAsync<UnreadCountPayload>(
            "/api/notifications/unread-count"
        );
        Assert.IsNotNull(unreadObj);
        Assert.AreEqual(3, unreadObj.UnreadCount);

        var markAll = await bobClient.PostAsync("/api/notifications/read-all", null);
        Assert.AreEqual(HttpStatusCode.NoContent, markAll.StatusCode);

        var unreadAfterAll = await bobClient.GetFromJsonAsync<UnreadCountPayload>(
            "/api/notifications/unread-count"
        );
        Assert.IsNotNull(unreadAfterAll);
        Assert.AreEqual(0, unreadAfterAll.UnreadCount);

        // 6. Quiet hours suppress Web Push bridge, and opting out of mentions suppresses Mentioned feed items
        var currentHour = DateTimeOffset.UtcNow.UtcDateTime.Hour;
        var nextHour = (currentHour + 1) % 24;
        var prefResp = await bobClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnMention: false,
                NotifyOnAssignment: true,
                EnableWebPush: true,
                QuietHoursStartUtc: currentHour,
                QuietHoursEndUtc: nextHour
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, prefResp.StatusCode);

        var pushCountBeforeQuiet = pushRecorder.Sent.Count;

        // Mention suppressed by NotifyOnMention = false
        await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/comments",
            new CreateCommentRequest("Pinging @bob again")
        );

        // Assignment created in feed, but Web Push suppressed by quiet hours!
        var quietCardResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(col.Id, Title: "Quiet Hour Card", AssigneeIds: [bob.Id])
        );
        quietCardResp.EnsureSuccessStatusCode();

        var bobFeedAfterPrefs = await bobClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(bobFeedAfterPrefs);
        Assert.HasCount(1, bobFeedAfterPrefs.Items);
        Assert.AreEqual(NotificationType.CardAssigned, bobFeedAfterPrefs.Items[0].Type);
        Assert.HasCount(pushCountBeforeQuiet, pushRecorder.Sent);
    }

    [TestMethod]
    public async Task Webhooks_OwnerSecuritySecretMaskingDelivery_AndDigestNoOp_WorkEndToEnd()
    {
        var webhookRecorder = new RecordingWebhookSender();
        using var baseFactory = new AppWebApplicationFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IWebhookSender>();
                services.AddSingleton<IWebhookSender>(webhookRecorder);
            });
        });

        using var ownerClient = factory.CreateClient();
        using var editorClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(ownerClient, "wh-owner@example.com", "whowner");
        await RegisterAndAuthorizeAsync(editorClient, "wh-editor@example.com", "wheditor");

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Webhook Board", KeyPrefix: "WHK")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("wheditor", BoardRole.Editor)
        );

        // Editor forbidden from webhook management
        var editorListResp = await editorClient.GetAsync($"/api/boards/{board.Id}/webhooks");
        Assert.AreEqual(HttpStatusCode.Forbidden, editorListResp.StatusCode);

        // Invalid URL rejected
        var badUrlResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/webhooks",
            new CreateBoardWebhookRequest("Bad Hook", "ftp://invalid.example.com/hook")
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badUrlResp.StatusCode);

        // Create Discord webhook with secret (must never expose secret in response)
        var createResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/webhooks",
            new CreateBoardWebhookRequest(
                Name: "Discord Alerts",
                Url: "https://hooks.example.com/discord",
                Format: WebhookFormat.Discord,
                IsEnabled: true,
                Secret: "top-secret-key",
                Events: ["WebhookTest", "CardCreated"]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createResp.StatusCode);
        var hook = await createResp.Content.ReadFromJsonAsync<BoardWebhookDto>();
        Assert.IsNotNull(hook);
        Assert.IsTrue(hook.HasSecret);
        var rawJson = await createResp.Content.ReadAsStringAsync();
        Assert.IsFalse(rawJson.Contains("top-secret-key", StringComparison.Ordinal));

        // Send test delivery
        var testResp = await ownerClient.PostAsync(
            $"/api/boards/{board.Id}/webhooks/{hook.Id}/test",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, testResp.StatusCode);
        var testResult = await testResp.Content.ReadFromJsonAsync<WebhookSendResult>();
        Assert.IsNotNull(testResult);
        Assert.IsTrue(testResult.Success);
        Assert.AreEqual(200, testResult.StatusCode);

        // Create a card triggers CardCreated webhook
        var cardResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(col.Id, Title: "Webhook Trigger Card")
        );
        cardResp.EnsureSuccessStatusCode();

        var deliveries = webhookRecorder.Deliveries.ToArray();
        Assert.HasCount(2, deliveries);
        Assert.AreEqual("top-secret-key", deliveries[0].Secret);
        Assert.AreEqual("WebhookTest", deliveries[0].Payload.EventType);
        Assert.AreEqual(WebhookFormat.Discord, deliveries[1].Format);
        Assert.AreEqual("CardCreated", deliveries[1].Payload.EventType);

        // ClearSecret removes secret
        var clearResp = await ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/webhooks/{hook.Id}",
            new UpdateBoardWebhookRequest(
                Name: "Discord Alerts",
                Url: "https://hooks.example.com/discord",
                Format: WebhookFormat.Discord,
                IsEnabled: true,
                ClearSecret: true,
                Events: ["*"]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, clearResp.StatusCode);
        var clearedHook = await clearResp.Content.ReadFromJsonAsync<BoardWebhookDto>();
        Assert.IsNotNull(clearedHook);
        Assert.IsFalse(clearedHook.HasSecret);
        Assert.AreEqual(200, clearedHook.LastStatusCode);

        // Unconfigured SMTP returns 0 digests cleanly
        using (var scope = factory.Services.CreateScope())
        {
            var digestSvc = scope.ServiceProvider.GetRequiredService<IDigestService>();
            var sentCount = await digestSvc.SendDueDigestsAsync();
            Assert.AreEqual(0, sentCount);
        }
    }

    [TestMethod]
    public async Task ScanDueTodayNotifications_RespectsLocalTimeZoneReminderTimeAndDeduplicates()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var ownerClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(ownerClient, "duetoday@example.com", "duetoday");

        // Configure 09:00 reminder in UTC (deterministic across OSes)
        var prefResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueToday: true,
                DueTodayReminderTime: "09:00",
                TimeZoneId: "UTC",
                EnableWebPush: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, prefResp.StatusCode);

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Daily Chores", KeyPrefix: "DAY")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // Unassigned card due Dec 20, 2026 (owner receives reminder)
        var cardResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Take out trash",
                DueDate: new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, cardResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();

            // Before 09:00 UTC -> 0 notifications
            var earlyCount = await notifSvc.ScanDueTodayNotificationsAsync(
                new DateTimeOffset(2026, 12, 20, 8, 59, 0, TimeSpan.Zero)
            );
            Assert.AreEqual(0, earlyCount);

            // At 09:05 UTC -> 1 notification + 1 Web Push
            var onTimeCount = await notifSvc.ScanDueTodayNotificationsAsync(
                new DateTimeOffset(2026, 12, 20, 9, 5, 0, TimeSpan.Zero)
            );
            Assert.AreEqual(1, onTimeCount);

            // Repeated scan same day -> deduplicated -> 0
            var repeatCount = await notifSvc.ScanDueTodayNotificationsAsync(
                new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero)
            );
            Assert.AreEqual(0, repeatCount);
        }

        Assert.HasCount(1, recordingPush.Sent);
        var pushMsg = recordingPush.Sent.First().Message;
        StringAssert.Contains(pushMsg.Title, "Due today:");
        StringAssert.Contains(pushMsg.Title, "Take out trash");
    }

    [TestMethod]
    public async Task ScanDueTodayNotifications_SupportsMultipleReminderTimesPerDayAndSkipsWhenCompleted()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var ownerClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(ownerClient, "multitime@example.com", "multitime");

        // Save unsorted + duplicate reminder times
        var prefResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueToday: true,
                DueTodayReminderTimes: ["20:00", "08:00", "08:00"],
                TimeZoneId: "UTC",
                EnableWebPush: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, prefResp.StatusCode);
        var updatedPrefs =
            await prefResp.Content.ReadFromJsonAsync<UserNotificationPreferenceDto>();
        Assert.IsNotNull(updatedPrefs);
        Assert.AreEqual("08:00", updatedPrefs.DueTodayReminderTime);
        Assert.IsNotNull(updatedPrefs.DueTodayReminderTimes);
        CollectionAssert.AreEqual(
            new[] { "08:00", "20:00" },
            updatedPrefs.DueTodayReminderTimes.ToArray()
        );

        var fetchedPrefs = await ownerClient.GetFromJsonAsync<UserNotificationPreferenceDto>(
            "/api/notifications/preferences"
        );
        Assert.IsNotNull(fetchedPrefs);
        Assert.AreEqual("08:00", fetchedPrefs.DueTodayReminderTime);
        Assert.IsNotNull(fetchedPrefs.DueTodayReminderTimes);
        CollectionAssert.AreEqual(
            new[] { "08:00", "20:00" },
            fetchedPrefs.DueTodayReminderTimes.ToArray()
        );

        // Validation errors: empty when enabled, malformed, >12 distinct times
        var emptyResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueToday: true,
                DueTodayReminderTimes: [],
                TimeZoneId: "UTC"
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, emptyResp.StatusCode);

        var malformedResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueToday: true,
                DueTodayReminderTimes: ["25:00"],
                TimeZoneId: "UTC"
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, malformedResp.StatusCode);

        var tooManyResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueToday: true,
                DueTodayReminderTimes: Enumerable.Range(0, 13).Select(h => $"{h:D2}:00").ToList(),
                TimeZoneId: "UTC"
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, tooManyResp.StatusCode);

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Twice Daily Chores", KeyPrefix: "TDC")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        // Day 1 card due Dec 20, 2026
        var day1Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Feed pets",
                DueDate: new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, day1Resp.StatusCode);

        // Day 2 card due Dec 21, 2026 (will be completed before 20:00)
        var day2Resp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Run dishwasher",
                DueDate: new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, day2Resp.StatusCode);
        var day2Card = await day2Resp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(day2Card);

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();

            Assert.AreEqual(
                0,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 20, 7, 59, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 20, 8, 5, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 20, 20, 2, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 20, 21, 30, 0, TimeSpan.Zero)
                )
            );

            // Day 2 morning fires once
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 8, 5, 0, TimeSpan.Zero)
                )
            );
        }

        // Complete day 2 card before evening reminder -> 20:05 scan sends 0
        var moveResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{day2Card.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 20, 5, 0, TimeSpan.Zero)
                )
            );
        }

        var sentList = recordingPush.Sent.ToArray();
        Assert.HasCount(3, sentList);
        Assert.IsTrue(sentList[0].Message.Tag!.EndsWith(":08:00", StringComparison.Ordinal));
        Assert.IsTrue(sentList[1].Message.Tag!.EndsWith(":20:00", StringComparison.Ordinal));
        Assert.IsTrue(sentList[2].Message.Tag!.EndsWith(":08:00", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ScanDueNotifications_AndDueToday_UseUsersLocalTimezoneForDayBeforeOnDayAndDailyOverdueWithNoUtc()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var ownerClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(ownerClient, "denver@example.com", "denveruser");

        // Configure America/Denver (UTC-7 in Dec, Mountain Standard Time) with 08:00 reminder
        var prefResp = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueSoon: true,
                NotifyOnDueToday: true,
                DueTodayReminderTime: "08:00",
                TimeZoneId: "America/Denver",
                EnableWebPush: true
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, prefResp.StatusCode);

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Mountain Board", KeyPrefix: "MTN")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardResp.StatusCode);
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // Card due Dec 22, 2026 (saved at 12:00 UTC)
        var cardResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Submit quarterly report",
                DueDate: new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero)
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, cardResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();

            // Dec 20 18:00 Denver (Dec 21 01:00 UTC) -> still Dec 20 local -> 0 notifications
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 1, 0, 0, TimeSpan.Zero)
                )
            );

            // Dec 21 07:30 Denver (14:30 UTC) -> before 08:00 reminder slot -> 0 DueSoon yet
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 14, 30, 0, TimeSpan.Zero)
                )
            );

            // Dec 21 09:00 Denver (16:00 UTC) -> day before Dec 22 in Denver -> 1 DueSoon
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 16, 0, 0, TimeSpan.Zero)
                )
            );
            // Same evening Dec 21 20:00 Denver (Dec 22 03:00 UTC — already Dec 22 in UTC!)
            // Denver local date is STILL Dec 21, so NO DueToday and NO second DueSoon!
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 22, 3, 0, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 22, 3, 0, 0, TimeSpan.Zero)
                )
            );

            // Dec 22 09:00 Denver (16:00 UTC) -> on the due date -> DueToday fires, ScanDueNotifications sends 0
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueTodayNotificationsAsync(
                    new DateTimeOffset(2026, 12, 22, 16, 0, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 22, 16, 0, 0, TimeSpan.Zero)
                )
            );

            // Dec 23 09:00 Denver -> day after -> Overdue fires (#1)
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 23, 16, 0, 0, TimeSpan.Zero)
                )
            );
            // Dec 23 later same day -> deduped (0)
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 23, 22, 0, 0, TimeSpan.Zero)
                )
            );

            // Dec 24 09:00 Denver -> next day after -> Overdue fires again (#2 daily!)
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 24, 16, 0, 0, TimeSpan.Zero)
                )
            );
        }

        var feed = await ownerClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(feed);
        Assert.AreEqual(4, feed.UnreadCount);
        Assert.HasCount(4, feed.Items);
        Assert.IsTrue(feed.Items.Any(i => i.Type == NotificationType.DueSoon));
        Assert.IsTrue(feed.Items.Any(i => i.Type == NotificationType.DueToday));
        Assert.AreEqual(2, feed.Items.Count(i => i.Type == NotificationType.Overdue));

        foreach (var item in feed.Items)
        {
            Assert.IsFalse(
                item.Body.Contains("UTC", StringComparison.OrdinalIgnoreCase),
                $"Notification body should not contain UTC timestamp: {item.Body}"
            );
            Assert.IsFalse(
                item.Title.Contains("UTC", StringComparison.OrdinalIgnoreCase),
                $"Notification title should not contain UTC timestamp: {item.Title}"
            );
        }
    }

    [TestMethod]
    public async Task ScanDueNotifications_ControlsDueSoonAndOverdueIndependently()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var ownerClient = factory.CreateClient();
        await RegisterAndAuthorizeAsync(ownerClient, "splitdue@example.com", "splitdue");

        var initialPrefs = await ownerClient.GetFromJsonAsync<UserNotificationPreferenceDto>(
            "/api/notifications/preferences"
        );
        Assert.IsNotNull(initialPrefs);
        Assert.IsTrue(initialPrefs.NotifyOnDueSoon);
        Assert.IsTrue(initialPrefs.NotifyOnOverdue);

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Split Due Board", KeyPrefix: "SPL")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // Card due Dec 22, 2026
        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Task Alpha",
                DueDate: new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero)
            )
        );

        // 1. DueSoon = false, Overdue = true -> day-before sends 0, day-after sends 1 Overdue
        var p1 = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueSoon: false,
                NotifyOnOverdue: true,
                NotifyOnDueToday: false,
                DueTodayReminderTime: "08:00",
                TimeZoneId: "UTC"
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, p1.StatusCode);
        var p1Dto = await p1.Content.ReadFromJsonAsync<UserNotificationPreferenceDto>();
        Assert.IsNotNull(p1Dto);
        Assert.IsFalse(p1Dto.NotifyOnDueSoon);
        Assert.IsTrue(p1Dto.NotifyOnOverdue);

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero)
                )
            );
        }

        // 2. DueSoon = true, Overdue = false -> day-before sends 1 DueSoon, day-after sends 0 Overdue
        var p2 = await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueSoon: true,
                NotifyOnOverdue: false,
                NotifyOnDueToday: false,
                DueTodayReminderTime: "08:00",
                TimeZoneId: "UTC"
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, p2.StatusCode);

        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                ColumnId: todoCol.Id,
                Title: "Task Beta",
                DueDate: new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)
            )
        );

        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            Assert.AreEqual(
                1,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero)
                )
            );
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.Zero)
                )
            );
        }

        // 3. Both false -> sends 0
        await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueSoon: false,
                NotifyOnOverdue: false,
                NotifyOnDueToday: false,
                DueTodayReminderTime: "08:00",
                TimeZoneId: "UTC"
            )
        );
        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            Assert.AreEqual(
                0,
                await notifSvc.ScanDueNotificationsAsync(
                    new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero)
                )
            );
        }
    }

    [TestMethod]
    public async Task ScanDueNotifications_GroupsMultipleDueSoonAndOverdueCardsPerUserIntoSingleNotifications()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var ownerClient = factory.CreateClient();
        await RegisterAndAuthorizeAsync(ownerClient, "groupdue@example.com", "groupdue");

        await ownerClient.PutAsJsonAsync(
            "/api/notifications/preferences",
            new UpdateNotificationPreferencesRequest(
                NotifyOnDueSoon: true,
                NotifyOnOverdue: true,
                NotifyOnDueToday: false,
                DueTodayReminderTime: "08:00",
                TimeZoneId: "UTC",
                EnableWebPush: true
            )
        );

        var choresResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Chores", KeyPrefix: "CHR")
        );
        var choresBoard = await choresResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(choresBoard);
        var todoCol = choresBoard.Columns.First(c => c.Stage == ColumnStage.Active);

        var dueTomorrow = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        var overdueDate = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

        for (var i = 1; i <= 5; i++)
        {
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/boards/{choresBoard.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: $"Tomorrow chore {i}",
                    DueDate: dueTomorrow
                )
            );
            Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        }

        for (var i = 1; i <= 4; i++)
        {
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/boards/{choresBoard.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: $"Overdue chore {i}", DueDate: overdueDate)
            );
            Assert.AreEqual(HttpStatusCode.Created, resp.StatusCode);
        }

        var scanTime = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            Assert.AreEqual(2, await notifSvc.ScanDueNotificationsAsync(scanTime));
            Assert.AreEqual(0, await notifSvc.ScanDueNotificationsAsync(scanTime));
        }

        var feed = await ownerClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(feed);
        Assert.AreEqual(2, feed.UnreadCount);
        Assert.HasCount(2, feed.Items);

        var dueSoonItem = feed.Items.Single(i => i.Type == NotificationType.DueSoon);
        Assert.AreEqual(5, dueSoonItem.GroupCount);
        Assert.AreEqual($"/boards/{choresBoard.Id}", dueSoonItem.ActionUrl);
        Assert.AreEqual(choresBoard.Id, dueSoonItem.BoardId);
        Assert.IsNull(dueSoonItem.CardId);
        StringAssert.Contains(dueSoonItem.Title, "5 items due tomorrow");
        StringAssert.Contains(dueSoonItem.Body, "+2 more");

        var overdueItem = feed.Items.Single(i => i.Type == NotificationType.Overdue);
        Assert.AreEqual(4, overdueItem.GroupCount);
        Assert.AreEqual($"/boards/{choresBoard.Id}", overdueItem.ActionUrl);
        StringAssert.Contains(overdueItem.Title, "4 overdue items");
        StringAssert.Contains(overdueItem.Body, "+1 more");

        Assert.HasCount(2, recordingPush.Sent);

        // Second board with due-soon card on next day -> multi-project summary links to /focus
        var workResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Work", KeyPrefix: "WRK")
        );
        var workBoard = await workResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(workBoard);
        var workTodo = workBoard.Columns.First(c => c.Stage == ColumnStage.Active);

        var dueDec27 = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{choresBoard.Id}/cards",
            new CreateCardRequest(todoCol.Id, Title: "Chore Dec 27", DueDate: dueDec27)
        );
        await ownerClient.PostAsJsonAsync(
            $"/api/boards/{workBoard.Id}/cards",
            new CreateCardRequest(workTodo.Id, Title: "Work Dec 27", DueDate: dueDec27)
        );

        var nextDayScan = new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);
        using (var scope = factory.Services.CreateScope())
        {
            var notifSvc = scope.ServiceProvider.GetRequiredService<INotificationService>();
            // 1 grouped DueSoon (2 projects) + 1 grouped Overdue (same-day deduped for Dec 26)
            var count = await notifSvc.ScanDueNotificationsAsync(nextDayScan);
            Assert.AreEqual(2, count);
        }

        var feed2 = await ownerClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(feed2);
        var multiBoardDueSoon = feed2.Items.First(i => i.Type == NotificationType.DueSoon);
        Assert.AreEqual(2, multiBoardDueSoon.GroupCount);
        Assert.AreEqual("/focus", multiBoardDueSoon.ActionUrl);
        Assert.IsNull(multiBoardDueSoon.BoardId);
        StringAssert.Contains(multiBoardDueSoon.Body, "2 projects");
    }

    [TestMethod]
    public async Task Notifications_GroupBulkAssignmentsAutomationsRapidCommentsAndMentions()
    {
        var recordingPush = new RecordingPushNotificationService();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPushNotificationService>();
                services.AddSingleton<IPushNotificationService>(recordingPush);
            });
        });
        using var aliceClient = factory.CreateClient();
        using var bobClient = factory.CreateClient();

        await RegisterAndAuthorizeAsync(aliceClient, "alice-grp@example.com", "alicegrp");
        var bob = await RegisterAndAuthorizeAsync(bobClient, "bob-grp@example.com", "bobgrp");

        var boardResp = await aliceClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Grouped Ops", KeyPrefix: "GOP")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("bobgrp", BoardRole.Editor)
        );
        var pushesBefore = recordingPush.Sent.Count;

        // 1. Bulk-edit 5 cards assigning Bob -> 1 grouped CardAssigned (GroupCount=5) + 1 push
        var cardIds = new List<Guid>();
        var dueSoon = DateTimeOffset.UtcNow.AddHours(12);
        for (var i = 1; i <= 5; i++)
        {
            var r = await aliceClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: $"Bulk chore {i}", DueDate: dueSoon)
            );
            var c = await r.Content.ReadFromJsonAsync<CardDetailDto>();
            Assert.IsNotNull(c);
            cardIds.Add(c.Id);
        }

        var bulkEditResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/bulk-edit",
            new BulkEditCardsRequest(cardIds, AddAssigneeIds: [bob.Id])
        );
        Assert.AreEqual(HttpStatusCode.OK, bulkEditResp.StatusCode);

        var feed1 = await bobClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(feed1);
        var assignItem = feed1.Items.Single(i => i.Type == NotificationType.CardAssigned);
        Assert.AreEqual(5, assignItem.GroupCount);
        Assert.AreEqual("Assigned to 5 items", assignItem.Title);
        Assert.HasCount(pushesBefore + 1, recordingPush.Sent);

        // 2. Assign 2 more cards individually while unread -> coalesces to GroupCount=7, no extra push
        for (var i = 6; i <= 7; i++)
        {
            var r = await aliceClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: $"Extra chore {i}", AssigneeIds: [bob.Id])
            );
            Assert.AreEqual(HttpStatusCode.Created, r.StatusCode);
        }

        var feed2 = await bobClient.GetFromJsonAsync<NotificationFeedDto>("/api/notifications");
        Assert.IsNotNull(feed2);
        var assignItems2 = feed2.Items.Where(i => i.Type == NotificationType.CardAssigned).ToList();
        Assert.HasCount(1, assignItems2);
        Assert.AreEqual(7, assignItems2[0].GroupCount);
        Assert.AreEqual("Assigned to 7 items", assignItems2[0].Title);
        Assert.HasCount(pushesBefore + 1, recordingPush.Sent);

        // 3. Mark all read -> assign 1 more card -> fresh notification (GroupCount=1) + fresh push
        await bobClient.PostAsync("/api/notifications/read-all", null);
        await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(todoCol.Id, Title: "Fresh chore 8", AssigneeIds: [bob.Id])
        );

        var feed3 = await bobClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(feed3);
        Assert.HasCount(1, feed3.Items);
        Assert.AreEqual(NotificationType.CardAssigned, feed3.Items[0].Type);
        Assert.AreEqual(1, feed3.Items[0].GroupCount);
        Assert.HasCount(pushesBefore + 2, recordingPush.Sent);

        // 4. Rapid 3 assignee comments on same card -> 1 CommentAdded (GroupCount=3) + 1 push
        var targetCardId = cardIds[0];
        var pushesBeforeComments = recordingPush.Sent.Count;
        for (var i = 1; i <= 3; i++)
        {
            var r = await aliceClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{targetCardId}/comments",
                new CreateCommentRequest($"Update note {i}")
            );
            Assert.AreEqual(HttpStatusCode.Created, r.StatusCode);
        }

        var feed4 = await bobClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(feed4);
        var commentItems = feed4.Items.Where(i => i.Type == NotificationType.CommentAdded).ToList();
        Assert.HasCount(1, commentItems);
        Assert.AreEqual(3, commentItems[0].GroupCount);
        Assert.HasCount(pushesBeforeComments + 1, recordingPush.Sent);

        // 5. Rapid 2 @mentions on same card -> 1 Mentioned (GroupCount=2) + 1 push
        var pushesBeforeMentions = recordingPush.Sent.Count;
        for (var i = 1; i <= 2; i++)
        {
            var r = await aliceClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{targetCardId}/comments",
                new CreateCommentRequest($"Hey @bobgrp check #{i}")
            );
            Assert.AreEqual(HttpStatusCode.Created, r.StatusCode);
        }

        var feed5 = await bobClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(feed5);
        var mentionItems = feed5.Items.Where(i => i.Type == NotificationType.Mentioned).ToList();
        Assert.HasCount(1, mentionItems);
        Assert.AreEqual(2, mentionItems[0].GroupCount);
        Assert.HasCount(pushesBeforeMentions + 1, recordingPush.Sent);

        // 6. ProcessDueApproachingAsync on 4+ cards with SendNotification -> 1 grouped AutomationTriggered + 1 push
        var ruleResp = await aliceClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/automations",
            new CreateBoardAutomationRuleRequest(
                "Due Ping",
                IsEnabled: true,
                TriggerType: AutomationTriggerType.DueDateApproaching,
                ActionType: AutomationActionType.SendNotification,
                ActionMessage: "Approaching deadline"
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, ruleResp.StatusCode);

        var pushesBeforeAuto = recordingPush.Sent.Count;
        using (var scope = factory.Services.CreateScope())
        {
            var engine = scope.ServiceProvider.GetRequiredService<IAutomationRuleEngine>();
            var triggered = await engine.ProcessDueApproachingAsync(DateTimeOffset.UtcNow);
            Assert.AreEqual(5, triggered);
        }

        var feed6 = await bobClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(feed6);
        var autoItems = feed6
            .Items.Where(i => i.Type == NotificationType.AutomationTriggered)
            .ToList();
        Assert.HasCount(1, autoItems);
        Assert.AreEqual(5, autoItems[0].GroupCount);
        StringAssert.Contains(autoItems[0].Title, "Automation: Due Ping (5 items)");
        Assert.HasCount(pushesBeforeAuto + 1, recordingPush.Sent);
    }

    [TestMethod]
    public async Task DigestService_IncludeUnassignedInFocus_IncludesUnassignedDueCardsForCollaborator()
    {
        var recordingEmail = new RecordingEmailSender();
        using var factory = new AppWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(recordingEmail);
            });
        });
        using var ownerClient = factory.CreateClient();
        using var collabClient = factory.CreateClient();

        var owner = await RegisterAndAuthorizeAsync(
            ownerClient,
            "digest-owner@example.com",
            "digowner"
        );
        var collab = await RegisterAndAuthorizeAsync(
            collabClient,
            "digest-collab@example.com",
            "digcollab"
        );

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Shared Digest Chores", KeyPrefix: "DGC")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage != ColumnStage.Done);

        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/sharing/members",
                new AddBoardMemberRequest(collab.Username, BoardRole.Editor)
            )
        ).EnsureSuccessStatusCode();

        // Mark board-shared notification as read so digest only fires when Focus has items
        (
            await collabClient.PostAsync("/api/notifications/read-all", null)
        ).EnsureSuccessStatusCode();

        (
            await collabClient.PutAsJsonAsync(
                "/api/notifications/preferences",
                new UpdateNotificationPreferencesRequest(
                    EnableEmailDigest: true,
                    DigestFrequency: DigestFrequency.Daily,
                    TimeZoneId: "UTC"
                )
            )
        ).EnsureSuccessStatusCode();

        var todayDue = new DateTimeOffset(
            DateTimeOffset.UtcNow.UtcDateTime.Date.AddHours(12),
            TimeSpan.Zero
        );
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: "Water plants", DueDate: todayDue)
            )
        ).EnsureSuccessStatusCode();
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Owner only task",
                    DueDate: todayDue,
                    AssigneeIds: [owner.Id]
                )
            )
        ).EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var digestSvc = scope.ServiceProvider.GetRequiredService<IDigestService>();
            Assert.AreEqual(0, await digestSvc.SendDueDigestsAsync());
            Assert.IsEmpty(recordingEmail.Sent);
        }

        // Enable IncludeUnassignedInFocus -> collaborator digest now includes unassigned due card only
        (
            await ownerClient.PutAsJsonAsync(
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

        using (var scope = factory.Services.CreateScope())
        {
            var digestSvc = scope.ServiceProvider.GetRequiredService<IDigestService>();
            Assert.AreEqual(1, await digestSvc.SendDueDigestsAsync());
        }

        Assert.HasCount(1, recordingEmail.Sent);
        Assert.IsTrue(recordingEmail.Sent.TryDequeue(out var sent));
        Assert.AreEqual(collab.Email, sent.ToEmail);
        StringAssert.Contains(sent.HtmlBody, "Water plants");
        Assert.DoesNotContain("Owner only task", sent.HtmlBody, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task AutomationMoveToColumn_RespectsWorkflowAllowedStatusesWipLimitAndResolutionClearing()
    {
        using var factory = new AppWebApplicationFactory();
        using var ownerClient = factory.CreateClient();
        await RegisterAndAuthorizeAsync(ownerClient, "auto-wf@example.com", "autowf");

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Workflow Guard Board", KeyPrefix: "WFG")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var todoCol = board.Columns.First(c => c.Title == "To Do");
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        // Restrict Task work type to exclude To Do
        var taskType = board.WorkItemTypes!.First(t => t.Name == "Task");
        (
            await ownerClient.PutAsJsonAsync(
                $"/api/boards/{board.Id}/work-types/{taskType.Id}",
                new UpdateWorkItemTypeRequest(
                    taskType.Name,
                    taskType.Icon,
                    taskType.Color,
                    taskType.Description,
                    taskType.HierarchyLevel,
                    taskType.IsDefault,
                    [backlogCol.Id, doneCol.Id]
                )
            )
        ).EnsureSuccessStatusCode();

        // Enforce WIP limit 1 on Done
        (
            await ownerClient.PutAsJsonAsync(
                $"/api/boards/{board.Id}/columns/{doneCol.Id}",
                new UpdateBoardColumnRequest(
                    doneCol.Title,
                    Stage: ColumnStage.Done,
                    Color: doneCol.Color,
                    Icon: doneCol.Icon,
                    WipLimit: 1,
                    EnforceWipLimit: true,
                    IsCollapsed: false
                )
            )
        ).EnsureSuccessStatusCode();

        // Automation 1: CardCreated -> MoveToColumn(To Do) [should skip for Task due to AllowedStatuses]
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    "Disallow Move To ToDo",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.CardCreated,
                    ActionType: AutomationActionType.MoveToColumn,
                    ActionColumnId: todoCol.Id
                )
            )
        ).EnsureSuccessStatusCode();

        // Automation 2: ChecklistCompleted -> MoveToColumn(Backlog) [should clear Resolution when leaving Done]
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    "Reopen To Backlog",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.ChecklistCompleted,
                    ActionType: AutomationActionType.MoveToColumn,
                    ActionColumnId: backlogCol.Id
                )
            )
        ).EnsureSuccessStatusCode();

        var taskResp = await ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(
                backlogCol.Id,
                Title: "Task Stay In Backlog",
                WorkItemTypeId: taskType.Id
            )
        );
        taskResp.EnsureSuccessStatusCode();
        var taskCard = await taskResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(taskCard);
        Assert.AreEqual(backlogCol.Id, taskCard.ColumnId);

        // Move task to Done with a resolution, then complete a checklist to trigger move back to Backlog
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{taskCard.Id}/move",
                new MoveCardRequest(doneCol.Id, Resolution: "Completed")
            )
        ).EnsureSuccessStatusCode();

        var cl = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{taskCard.Id}/checklists",
                new CreateChecklistRequest("Reopen check")
            )
        ).Content.ReadFromJsonAsync<CardChecklistDto>();
        Assert.IsNotNull(cl);

        var item = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{taskCard.Id}/checklists/{cl.Id}/items",
                new CreateChecklistItemRequest("Trigger")
            )
        ).Content.ReadFromJsonAsync<CardChecklistItemDto>();
        Assert.IsNotNull(item);

        (
            await ownerClient.PutAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{taskCard.Id}/checklists/{cl.Id}/items/{item.Id}",
                new UpdateChecklistItemRequest(item.Title, IsCompleted: true)
            )
        ).EnsureSuccessStatusCode();

        var afterReopen = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{taskCard.Id}"
        );
        Assert.IsNotNull(afterReopen);
        Assert.AreEqual(backlogCol.Id, afterReopen.ColumnId);
        Assert.IsNull(afterReopen.Resolution);
    }

    [TestMethod]
    public async Task AutomationsV2_ConditionsMultiActionsNewTriggersAndExecutionLog_WorkEndToEnd()
    {
        using var factory = new AppWebApplicationFactory();
        using var ownerClient = factory.CreateClient();
        await RegisterAndAuthorizeAsync(ownerClient, "autov2@example.com", "autov2owner");

        var boardResp = await ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Automations v2 Board", KeyPrefix: "AV2")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var hotLabel = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/labels",
                new CreateBoardLabelRequest("Hotfix", "#dc2626")
            )
        ).Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(hotLabel);

        var triageField = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/custom-fields",
                new CreateBoardCustomFieldRequest("TriageNote", CustomFieldType.Text)
            )
        ).Content.ReadFromJsonAsync<BoardCustomFieldDto>();
        Assert.IsNotNull(triageField);

        // Rule 1: LabelAdded (Hotfix) AND priority == Urgent -> SetDueDateOffset(+4), AddComment, SetFlag(true), SetCustomField
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    Name: "Escalate Urgent Hotfix",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.LabelAdded,
                    TriggerLabelId: hotLabel.Id,
                    Conditions: [new AutomationConditionDto("priority", "eq", "Urgent")],
                    Actions:
                    [
                        new AutomationActionSpecDto(
                            AutomationActionType.SetDueDateOffset,
                            ActionDueDateOffsetDays: 4
                        ),
                        new AutomationActionSpecDto(
                            AutomationActionType.AddComment,
                            ActionMessage: "Escalated automatically by v2 rule."
                        ),
                        new AutomationActionSpecDto(
                            AutomationActionType.SetFlag,
                            ActionFlagValue: true
                        ),
                        new AutomationActionSpecDto(
                            AutomationActionType.SetCustomField,
                            ActionCustomFieldId: triageField.Id,
                            ActionCustomFieldValue: "P0-Escalated"
                        ),
                    ],
                    ActionType: AutomationActionType.SetFlag
                )
            )
        ).EnsureSuccessStatusCode();

        // Low priority card with Hotfix label should NOT pass IF condition
        var lowCard = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Low priority tweak",
                    Priority: CardPriority.Low,
                    LabelIds: [hotLabel.Id]
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(lowCard);
        Assert.IsFalse(lowCard.IsFlagged);
        Assert.IsNull(lowCard.DueDate);
        Assert.IsEmpty(lowCard.Comments);

        // Urgent card with Hotfix label SHOULD match IF condition and run all 4 actions
        var urgentCard = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Production crash",
                    Priority: CardPriority.Urgent,
                    LabelIds: [hotLabel.Id]
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(urgentCard);
        Assert.IsTrue(urgentCard.IsFlagged);
        Assert.IsNotNull(urgentCard.DueDate);
        Assert.IsTrue(
            urgentCard.Comments.Any(c => c.BodyMarkdown.Contains("Escalated automatically"))
        );
        Assert.IsTrue(
            urgentCard.CustomFieldValues.Any(v =>
                v.CustomFieldId == triageField.Id && v.TextValue == "P0-Escalated"
            )
        );

        // Rule 2: AllChildCardsCompleted -> Move parent Epic to Done
        var epicType = board.WorkItemTypes!.First(t => t.Name == "Epic");
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    Name: "Complete Parent On All Children Done",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.AllChildCardsCompleted,
                    ActionType: AutomationActionType.MoveToColumn,
                    ActionColumnId: doneCol.Id
                )
            )
        ).EnsureSuccessStatusCode();

        var parentEpic = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: "Parent Epic", WorkItemTypeId: epicType.Id)
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(parentEpic);

        var childCard = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Sole Subtask",
                    ParentCardId: parentEpic.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(childCard);

        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{childCard.Id}/move",
                new MoveCardRequest(doneCol.Id)
            )
        ).EnsureSuccessStatusCode();

        var reloadedEpic = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{parentEpic.Id}"
        );
        Assert.IsNotNull(reloadedEpic);
        Assert.AreEqual(doneCol.Id, reloadedEpic.ColumnId);

        // Rule 3: CardUnblocked -> AddComment
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    Name: "Comment When Unblocked",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.CardUnblocked,
                    Actions:
                    [
                        new AutomationActionSpecDto(
                            AutomationActionType.AddComment,
                            ActionMessage: "All blockers resolved."
                        ),
                    ],
                    ActionType: AutomationActionType.AddComment,
                    ActionMessage: "All blockers resolved."
                )
            )
        ).EnsureSuccessStatusCode();

        var blocker = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: "Blocker item")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var dependent = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: "Blocked item")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(blocker);
        Assert.IsNotNull(dependent);

        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{blocker.Id}/links",
                new CreateCardLinkRequest(dependent.Id, CardLinkDirection.Blocks)
            )
        ).EnsureSuccessStatusCode();
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards/{blocker.Id}/move",
                new MoveCardRequest(doneCol.Id)
            )
        ).EnsureSuccessStatusCode();

        var unblockedDependent = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{dependent.Id}"
        );
        Assert.IsNotNull(unblockedDependent);
        Assert.IsTrue(
            unblockedDependent.Comments.Any(c => c.BodyMarkdown.Contains("All blockers resolved."))
        );

        // Rule 4: CardStaleInColumn + CardOverdue via ProcessStaleAndOverdueAsync + Execution log endpoint
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/automations",
                new CreateBoardAutomationRuleRequest(
                    Name: "Flag Stale",
                    IsEnabled: true,
                    TriggerType: AutomationTriggerType.CardStaleInColumn,
                    TriggerStaleHours: 24,
                    Actions:
                    [
                        new AutomationActionSpecDto(
                            AutomationActionType.SetFlag,
                            ActionFlagValue: true
                        ),
                    ],
                    ActionType: AutomationActionType.SetFlag
                )
            )
        ).EnsureSuccessStatusCode();

        var staleCard = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(
                    todoCol.Id,
                    Title: "Stale item",
                    DueDate: DateTimeOffset.UtcNow.AddDays(-2)
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(staleCard);

        using (var scope = factory.Services.CreateScope())
        {
            var engine = scope.ServiceProvider.GetRequiredService<IAutomationRuleEngine>();
            var processed = await engine.ProcessStaleAndOverdueAsync(
                DateTimeOffset.UtcNow.AddHours(30)
            );
            Assert.IsGreaterThanOrEqualTo(1, processed);
        }

        var refreshedStale = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{staleCard.Id}"
        );
        Assert.IsNotNull(refreshedStale);
        Assert.IsTrue(refreshedStale.IsFlagged);

        var executions = await ownerClient.GetFromJsonAsync<BoardAutomationExecutionDto[]>(
            $"/api/boards/{board.Id}/automations/executions"
        );
        Assert.IsNotNull(executions);
        Assert.IsGreaterThanOrEqualTo(3, executions.Length);
        Assert.IsTrue(executions.All(e => e.Succeeded));
    }

    [TestMethod]
    public async Task WebhooksV2_OutboxDeadLetterReplayAndInboundProviders_WorkEndToEnd()
    {
        var sender = new ToggleWebhookSender { ShouldSucceed = false };
        using var baseFactory = new AppWebApplicationFactory();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IWebhookSender>();
                services.AddSingleton<IWebhookSender>(sender);
            });
        });

        using var ownerClient = factory.CreateClient();
        using var anonClient = factory.CreateClient();
        await RegisterAndAuthorizeAsync(ownerClient, "whv2@example.com", "whv2owner");

        var board = await (
            await ownerClient.PostAsJsonAsync(
                "/api/boards",
                new CreateBoardRequest("Webhooks v2 Board", KeyPrefix: "WHV")
            )
        ).Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var todoCol = board.Columns.First(c => c.Stage == ColumnStage.Active);

        // Register outbound webhook while sender is failing
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/webhooks",
                new CreateBoardWebhookRequest(
                    Name: "Flaky Endpoint",
                    Url: "https://hooks.example.com/flaky",
                    Format: WebhookFormat.Slack,
                    IsEnabled: true,
                    Events: ["CardCreated"]
                )
            )
        ).EnsureSuccessStatusCode();

        // Trigger CardCreated -> 1st attempt fails inline -> delivery is Failed (AttemptCount = 1)
        (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(todoCol.Id, Title: "Outbox Test Card")
            )
        ).EnsureSuccessStatusCode();

        // Simulate 2 retry cycles in worker -> DeadLettered after 3 total attempts
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IBoardWebhookService>();
            var r1 = await svc.ProcessPendingDeliveriesAsync(DateTimeOffset.UtcNow.AddMinutes(1));
            Assert.AreEqual(1, r1);
            var r2 = await svc.ProcessPendingDeliveriesAsync(DateTimeOffset.UtcNow.AddMinutes(5));
            Assert.AreEqual(1, r2);
            var r3 = await svc.ProcessPendingDeliveriesAsync(DateTimeOffset.UtcNow.AddMinutes(15));
            Assert.AreEqual(0, r3);
        }

        var deliveries = await ownerClient.GetFromJsonAsync<BoardWebhookDeliveryDto[]>(
            $"/api/boards/{board.Id}/webhooks/deliveries"
        );
        Assert.IsNotNull(deliveries);
        Assert.HasCount(1, deliveries);
        Assert.AreEqual(WebhookDeliveryStatus.DeadLettered, deliveries[0].Status);
        Assert.AreEqual(3, deliveries[0].AttemptCount);

        // Endpoint recovers -> owner replays DeadLettered delivery
        sender.ShouldSucceed = true;
        var replayResp = await ownerClient.PostAsync(
            $"/api/boards/{board.Id}/webhooks/deliveries/{deliveries[0].Id}/replay",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, replayResp.StatusCode);
        var replayed = await replayResp.Content.ReadFromJsonAsync<BoardWebhookDeliveryDto>();
        Assert.IsNotNull(replayed);
        Assert.AreEqual(WebhookDeliveryStatus.Succeeded, replayed.Status);
        Assert.AreEqual(200, replayed.LastStatusCode);

        // Inbound webhook: GitHub with HMAC secret
        var ghCreated = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/webhooks/inbound",
                new CreateBoardInboundWebhookRequest(
                    Name: "GitHub Repo",
                    Provider: InboundWebhookProvider.GitHub,
                    TargetColumnId: todoCol.Id,
                    Secret: "gh-hmac-secret"
                )
            )
        ).Content.ReadFromJsonAsync<CreatedBoardInboundWebhookDto>();
        Assert.IsNotNull(ghCreated);

        var ghPayload =
            """{"issue":{"number":42,"title":"Fix OAuth callback","body":"Details here","html_url":"https://github.com/org/repo/issues/42"}}""";
        var badReq = new HttpRequestMessage(HttpMethod.Post, ghCreated.EndpointPath)
        {
            Content = new StringContent(ghPayload, Encoding.UTF8, "application/json"),
        };
        badReq.Headers.Add("X-Hub-Signature-256", "sha256=deadbeef");
        var badResp = await anonClient.SendAsync(badReq);
        Assert.AreEqual(HttpStatusCode.Forbidden, badResp.StatusCode);

        var validSig =
            "sha256="
            + Convert.ToHexStringLower(
                HMACSHA256.HashData(
                    Encoding.UTF8.GetBytes("gh-hmac-secret"),
                    Encoding.UTF8.GetBytes(ghPayload)
                )
            );
        var goodReq = new HttpRequestMessage(HttpMethod.Post, ghCreated.EndpointPath)
        {
            Content = new StringContent(ghPayload, Encoding.UTF8, "application/json"),
        };
        goodReq.Headers.Add("X-Hub-Signature-256", validSig);
        var goodResp = await anonClient.SendAsync(goodReq);
        Assert.AreEqual(HttpStatusCode.OK, goodResp.StatusCode);
        var ghResult = await goodResp.Content.ReadFromJsonAsync<InboundWebhookResultDto>();
        Assert.IsNotNull(ghResult);
        Assert.IsTrue(ghResult.Accepted);

        var ghCard = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{ghResult.CardId}"
        );
        Assert.IsNotNull(ghCard);
        Assert.AreEqual("#42: Fix OAuth callback", ghCard.Title);
        Assert.IsTrue(
            ghCard.Activities.Any(a => a.ClientAttribution == "Inbound Webhook: GitHub Repo")
        );

        // Inbound webhook: UptimeKuma down alert -> Urgent card
        var ukCreated = await (
            await ownerClient.PostAsJsonAsync(
                $"/api/boards/{board.Id}/webhooks/inbound",
                new CreateBoardInboundWebhookRequest(
                    Name: "Uptime Monitor",
                    Provider: InboundWebhookProvider.UptimeKuma,
                    TargetColumnId: todoCol.Id
                )
            )
        ).Content.ReadFromJsonAsync<CreatedBoardInboundWebhookDto>();
        Assert.IsNotNull(ukCreated);

        var ukResp = await anonClient.PostAsync(
            ukCreated.EndpointPath,
            new StringContent(
                """{"monitor":{"name":"API Production"},"heartbeat":{"status":0},"msg":"503 Service Unavailable"}""",
                Encoding.UTF8,
                "application/json"
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, ukResp.StatusCode);
        var ukResult = await ukResp.Content.ReadFromJsonAsync<InboundWebhookResultDto>();
        Assert.IsNotNull(ukResult);

        var ukCard = await ownerClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{ukResult.CardId}"
        );
        Assert.IsNotNull(ukCard);
        Assert.AreEqual("[DOWN] API Production", ukCard.Title);
        Assert.AreEqual(CardPriority.Urgent, ukCard.Priority);
    }

    private sealed class ToggleWebhookSender : IWebhookSender
    {
        public bool ShouldSucceed { get; set; }

        public Task<WebhookSendResult> SendAsync(
            string url,
            WebhookFormat format,
            string? secret,
            WebhookDispatchPayload payload,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                ShouldSucceed
                    ? new WebhookSendResult(true, 200)
                    : new WebhookSendResult(false, 500, "HTTP 500 Internal Server Error")
            );
    }

    private sealed record UnreadCountPayload(int UnreadCount);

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
