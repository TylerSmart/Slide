using System.Globalization;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Push;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace App.Data.Services;

public sealed class NotificationService(
    AppDbContext dbContext,
    IPushNotificationService pushNotificationService,
    ILogger<NotificationService> logger
) : INotificationService
{
    private static readonly TimeSpan CoalescingWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CoalescedPushCooldown = TimeSpan.FromMinutes(2);

    private int _batchDepth;
    private List<CreateNotificationInput>? _batchedInputs;

    public async Task<NotificationFeedDto> GetFeedAsync(
        Guid userId,
        bool unreadOnly = false,
        int limit = 40,
        CancellationToken cancellationToken = default
    )
    {
        var boundedLimit = Math.Clamp(limit, 1, 100);
        var unreadCount = await dbContext
            .UserNotifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

        var items = await dbContext
            .UserNotifications.AsNoTracking()
            .Where(n => n.UserId == userId && (!unreadOnly || !n.IsRead))
            .OrderByDescending(n => n.CreatedAt)
            .Take(boundedLimit)
            .Select(n => new UserNotificationDto(
                n.Id,
                n.Type,
                n.Title,
                n.Body,
                n.ActionUrl,
                n.BoardId,
                n.CardId,
                n.IsRead,
                n.ReadAt,
                n.CreatedAt,
                n.GroupCount
            ))
            .ToListAsync(cancellationToken);

        return new NotificationFeedDto(unreadCount, items);
    }

    public Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    ) =>
        dbContext
            .UserNotifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

    public async Task MarkReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default
    )
    {
        var notification =
            await dbContext.UserNotifications.FirstOrDefaultAsync(
                n => n.Id == notificationId && n.UserId == userId,
                cancellationToken
            ) ?? throw new NotFoundException($"Notification '{notificationId}' was not found.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var unread = await dbContext
            .UserNotifications.Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var item in unread)
        {
            item.IsRead = true;
            item.ReadAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserNotificationPreferenceDto> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var prefs = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        return prefs is null
            ? new UserNotificationPreferenceDto(
                NotifyOnMention: true,
                NotifyOnAssignment: true,
                NotifyOnComment: true,
                NotifyOnDueSoon: true,
                NotifyOnBoardShare: true,
                NotifyOnAutomation: true,
                EnableWebPush: true,
                EnableEmailDigest: false,
                DigestFrequency: DigestFrequency.Daily,
                QuietHoursStartUtc: null,
                QuietHoursEndUtc: null,
                NotifyOnDueToday: true,
                DueTodayReminderTime: DueTodayReminderTimeHelper.DefaultTime,
                TimeZoneId: null,
                DueTodayReminderTimes: [DueTodayReminderTimeHelper.DefaultTime],
                NotifyOnOverdue: true
            )
            : MapPreferences(prefs);
    }

    public async Task<UserNotificationPreferenceDto> UpdatePreferencesAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.QuietHoursStartUtc.HasValue != request.QuietHoursEndUtc.HasValue)
        {
            throw new DomainValidationException(
                "Both quiet hours start and end UTC hours must be set together.",
                "Invalid quiet hours"
            );
        }

        var normalizedReminderTimes = DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(
            request.DueTodayReminderTimes,
            request.DueTodayReminderTime,
            request.NotifyOnDueToday
        );

        string? normalizedTimeZoneId = null;
        if (!string.IsNullOrWhiteSpace(request.TimeZoneId))
        {
            var tzCandidate = request.TimeZoneId.Trim();
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(tzCandidate, out _))
            {
                throw new DomainValidationException(
                    $"Time zone '{tzCandidate}' is not recognized.",
                    "Invalid time zone"
                );
            }

            normalizedTimeZoneId = tzCandidate;
        }

        var userExists = await dbContext
            .Users.AsNoTracking()
            .AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
        {
            throw new NotFoundException($"User '{userId}' was not found.");
        }

        var prefs = await dbContext.UserNotificationPreferences.FirstOrDefaultAsync(
            p => p.UserId == userId,
            cancellationToken
        );
        if (prefs is null)
        {
            prefs = new UserNotificationPreference { Id = Guid.NewGuid(), UserId = userId };
            dbContext.UserNotificationPreferences.Add(prefs);
        }

        prefs.NotifyOnMention = request.NotifyOnMention;
        prefs.NotifyOnAssignment = request.NotifyOnAssignment;
        prefs.NotifyOnComment = request.NotifyOnComment;
        prefs.NotifyOnDueSoon = request.NotifyOnDueSoon;
        prefs.NotifyOnOverdue = request.NotifyOnOverdue;
        prefs.NotifyOnBoardShare = request.NotifyOnBoardShare;
        prefs.NotifyOnAutomation = request.NotifyOnAutomation;
        prefs.EnableWebPush = request.EnableWebPush;
        prefs.EnableEmailDigest = request.EnableEmailDigest;
        prefs.DigestFrequency = request.DigestFrequency;
        prefs.QuietHoursStartUtc = request.QuietHoursStartUtc;
        prefs.QuietHoursEndUtc = request.QuietHoursEndUtc;
        prefs.NotifyOnDueToday = request.NotifyOnDueToday;
        prefs.DueTodayReminderTime = DueTodayReminderTimeHelper.SerializeTimes(
            normalizedReminderTimes
        );
        prefs.TimeZoneId = normalizedTimeZoneId;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapPreferences(prefs);
    }

    public async Task NotifyAsync(
        CreateNotificationInput input,
        CancellationToken cancellationToken = default
    )
    {
        if (_batchDepth > 0)
        {
            (_batchedInputs ??= []).Add(input);
            return;
        }

        await NotifyCoreAsync(input, DateTimeOffset.UtcNow, cancellationToken);
    }

    public async Task RunBatchedAsync(
        Func<Task> action,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(action);

        _batchDepth++;
        var completed = false;
        try
        {
            await action();
            completed = true;
        }
        finally
        {
            _batchDepth--;
            if (_batchDepth == 0)
            {
                var pending = _batchedInputs;
                _batchedInputs = null;
                if (completed && pending is { Count: > 0 })
                {
                    await FlushBatchAsync(pending, cancellationToken);
                }
            }
        }
    }

    private async Task FlushBatchAsync(
        List<CreateNotificationInput> pending,
        CancellationToken cancellationToken
    )
    {
        var now = DateTimeOffset.UtcNow;
        var entries = new List<(bool IsGroup, List<CreateNotificationInput> Items)>();
        var groupIndex =
            new Dictionary<(Guid UserId, NotificationType Type, string GroupKey), int>();

        foreach (var input in pending)
        {
            var groupKey = NormalizeKey(input.GroupKey);
            if (groupKey is null)
            {
                entries.Add((false, [input]));
                continue;
            }

            var key = (input.UserId, input.Type, groupKey);
            if (!groupIndex.TryGetValue(key, out var idx))
            {
                idx = entries.Count;
                groupIndex[key] = idx;
                entries.Add((true, []));
            }

            entries[idx].Items.Add(input);
        }

        foreach (var (isGroup, items) in entries)
        {
            if (!isGroup)
            {
                await NotifyCoreAsync(items[0], now, cancellationToken);
                continue;
            }

            var deduped = new List<CreateNotificationInput>(items.Count);
            var seenDedupKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                var dedupKey = NormalizeKey(item.DeduplicationKey);
                if (dedupKey is not null && !seenDedupKeys.Add(dedupKey))
                {
                    continue;
                }

                deduped.Add(item);
            }

            if (deduped.Count == 0)
            {
                continue;
            }

            var merged = NotificationGroupingHelper.MergeBatch(deduped);
            await NotifyCoreAsync(merged, now, cancellationToken);
        }
    }

    public async Task<bool> SyncTimeZoneIfUnsetAsync(
        Guid userId,
        string timeZoneId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        var candidate = timeZoneId.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out _))
        {
            return false;
        }

        var userExists = await dbContext
            .Users.AsNoTracking()
            .AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
        {
            return false;
        }

        var prefs = await dbContext.UserNotificationPreferences.FirstOrDefaultAsync(
            p => p.UserId == userId,
            cancellationToken
        );
        if (prefs is null)
        {
            prefs = new UserNotificationPreference
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TimeZoneId = candidate,
            };
            dbContext.UserNotificationPreferences.Add(prefs);
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(prefs.TimeZoneId))
        {
            return false;
        }

        prefs.TimeZoneId = candidate;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> ScanDueNotificationsAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var horizon = now.UtcDateTime.Date.AddDays(3);

        var dueCards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
                .ThenInclude(b => b.Members)
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Where(c =>
                !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
                && c.DueDate.HasValue
                && c.DueDate.Value <= horizon
            )
            .ToListAsync(cancellationToken);

        if (dueCards.Count == 0)
        {
            return 0;
        }

        var cardsByUser = new Dictionary<Guid, List<Card>>();
        foreach (var card in dueCards)
        {
            var recipients =
                card.Assignees.Count > 0
                    ? card.Assignees.Select(a => a.UserId)
                    : card
                        .Board.Members.Where(m => m.Role <= BoardRole.Editor)
                        .Select(m => m.UserId);

            foreach (var recipientId in recipients.Distinct())
            {
                if (!cardsByUser.TryGetValue(recipientId, out var list))
                {
                    list = [];
                    cardsByUser[recipientId] = list;
                }

                list.Add(card);
            }
        }

        if (cardsByUser.Count == 0)
        {
            return 0;
        }

        var recipientIds = cardsByUser.Keys.ToList();
        var prefsByUser = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .Where(p => recipientIds.Contains(p.UserId))
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var created = 0;
        foreach (var (recipientId, userCards) in cardsByUser)
        {
            prefsByUser.TryGetValue(recipientId, out var prefs);
            if (prefs is { NotifyOnDueSoon: false, NotifyOnOverdue: false })
            {
                continue;
            }

            var tz = ResolveTimeZone(prefs?.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTime(now, tz);
            var firstSlotStr = DueTodayReminderTimeHelper.ParseStoredTimes(
                prefs?.DueTodayReminderTime
            )[0];
            if (
                !DueTodayReminderTimeHelper.TryNormalizeTime(
                    firstSlotStr,
                    out _,
                    out var firstSlotTime
                )
                || localNow.TimeOfDay < firstSlotTime
            )
            {
                continue;
            }

            var localToday = DateOnly.FromDateTime(localNow.DateTime);
            var localTomorrow = localToday.AddDays(1);

            if (prefs is not { NotifyOnDueSoon: false })
            {
                var dueSoonItems = userCards
                    .DistinctBy(c => c.Id)
                    .Where(c =>
                        DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime) == localTomorrow
                    )
                    .OrderBy(c => c.CardKey, StringComparer.OrdinalIgnoreCase)
                    .Select(c => new DueCardSummaryItem(
                        c.Id,
                        c.BoardId,
                        c.Board.Title,
                        c.CardKey,
                        c.Title,
                        DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime)
                    ))
                    .ToList();

                if (dueSoonItems.Count > 0)
                {
                    var summary = NotificationGroupingHelper.BuildDueSummary(
                        NotificationType.DueSoon,
                        dueSoonItems,
                        localTomorrow
                    );
                    var dedupKey =
                        $"duesoon:{localTomorrow.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

                    var inserted = await NotifyCoreAsync(
                        new CreateNotificationInput(
                            recipientId,
                            NotificationType.DueSoon,
                            summary.Title,
                            summary.Body,
                            summary.ActionUrl,
                            summary.BoardId,
                            summary.CardId,
                            dedupKey,
                            GroupKey: null,
                            GroupCount: summary.GroupCount
                        ),
                        now,
                        cancellationToken
                    );
                    if (inserted)
                    {
                        created++;
                    }
                }
            }

            if (prefs is not { NotifyOnOverdue: false })
            {
                var overdueItems = userCards
                    .DistinctBy(c => c.Id)
                    .Where(c => DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime) < localToday)
                    .OrderBy(c => c.DueDate!.Value)
                    .ThenBy(c => c.CardKey, StringComparer.OrdinalIgnoreCase)
                    .Select(c => new DueCardSummaryItem(
                        c.Id,
                        c.BoardId,
                        c.Board.Title,
                        c.CardKey,
                        c.Title,
                        DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime)
                    ))
                    .ToList();

                if (overdueItems.Count > 0)
                {
                    var summary = NotificationGroupingHelper.BuildDueSummary(
                        NotificationType.Overdue,
                        overdueItems,
                        localToday
                    );
                    var dedupKey =
                        $"overdue:{localToday.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

                    var inserted = await NotifyCoreAsync(
                        new CreateNotificationInput(
                            recipientId,
                            NotificationType.Overdue,
                            summary.Title,
                            summary.Body,
                            summary.ActionUrl,
                            summary.BoardId,
                            summary.CardId,
                            dedupKey,
                            GroupKey: null,
                            GroupCount: summary.GroupCount
                        ),
                        now,
                        cancellationToken
                    );
                    if (inserted)
                    {
                        created++;
                    }
                }
            }
        }

        return created;
    }

    public async Task<int> ScanDueTodayNotificationsAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var windowStart = now.UtcDateTime.Date.AddDays(-2);
        var windowEnd = now.UtcDateTime.Date.AddDays(3);

        var candidateCards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
                .ThenInclude(b => b.Members)
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Where(c =>
                !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
                && c.DueDate.HasValue
                && c.DueDate.Value >= windowStart
                && c.DueDate.Value < windowEnd
            )
            .ToListAsync(cancellationToken);

        if (candidateCards.Count == 0)
        {
            return 0;
        }

        var cardsByUser = new Dictionary<Guid, List<Card>>();
        foreach (var card in candidateCards)
        {
            var recipients =
                card.Assignees.Count > 0
                    ? card.Assignees.Select(a => a.UserId)
                    : card
                        .Board.Members.Where(m => m.Role <= BoardRole.Editor)
                        .Select(m => m.UserId);

            foreach (var recipientId in recipients.Distinct())
            {
                if (!cardsByUser.TryGetValue(recipientId, out var list))
                {
                    list = [];
                    cardsByUser[recipientId] = list;
                }

                list.Add(card);
            }
        }

        if (cardsByUser.Count == 0)
        {
            return 0;
        }

        var userIds = cardsByUser.Keys.ToList();
        var prefsByUser = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId))
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var created = 0;
        foreach (var (userId, userCards) in cardsByUser)
        {
            prefsByUser.TryGetValue(userId, out var prefs);
            if (prefs is { NotifyOnDueToday: false })
            {
                continue;
            }

            var tz = ResolveTimeZone(prefs?.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTime(now, tz);
            var dueSlot = DueTodayReminderTimeHelper.ResolveLatestDueSlot(
                prefs?.DueTodayReminderTime,
                localNow.TimeOfDay
            );
            if (dueSlot is null)
            {
                continue;
            }

            var localToday = DateOnly.FromDateTime(localNow.DateTime);
            var dueTodayItems = userCards
                .Where(c => DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime) == localToday)
                .OrderBy(c => c.CardKey, StringComparer.OrdinalIgnoreCase)
                .Select(c => new DueCardSummaryItem(
                    c.Id,
                    c.BoardId,
                    c.Board.Title,
                    c.CardKey,
                    c.Title,
                    DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime)
                ))
                .ToList();

            if (dueTodayItems.Count == 0)
            {
                continue;
            }

            var dedupKey =
                $"duetoday:{localToday.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}:{dueSlot}";
            var summary = NotificationGroupingHelper.BuildDueSummary(
                NotificationType.DueToday,
                dueTodayItems,
                localToday
            );

            var inserted = await NotifyCoreAsync(
                new CreateNotificationInput(
                    userId,
                    NotificationType.DueToday,
                    summary.Title,
                    summary.Body,
                    summary.ActionUrl,
                    summary.BoardId,
                    summary.CardId,
                    dedupKey,
                    GroupKey: null,
                    GroupCount: summary.GroupCount
                ),
                now,
                cancellationToken
            );
            if (inserted)
            {
                created++;
            }
        }

        return created;
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (
            !string.IsNullOrWhiteSpace(timeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out var resolved)
        )
        {
            return resolved;
        }

        return TimeZoneInfo.Utc;
    }

    private async Task<bool> NotifyCoreAsync(
        CreateNotificationInput input,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var userExists = await dbContext
            .Users.AsNoTracking()
            .AnyAsync(u => u.Id == input.UserId, cancellationToken);
        if (!userExists)
        {
            return false;
        }

        var prefs = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == input.UserId, cancellationToken);

        if (!IsTypeEnabled(prefs, input.Type))
        {
            return false;
        }

        var dedupKey = NormalizeKey(input.DeduplicationKey);
        if (dedupKey is not null)
        {
            var exists = await dbContext
                .UserNotifications.AsNoTracking()
                .AnyAsync(
                    n => n.UserId == input.UserId && n.DeduplicationKey == dedupKey,
                    cancellationToken
                );
            if (exists)
            {
                return false;
            }
        }

        var groupKey = NormalizeKey(input.GroupKey);
        var pushAllowed =
            input.BridgeToWebPush
            && (prefs?.EnableWebPush ?? true)
            && !IsWithinQuietHours(prefs, now);

        if (groupKey is not null)
        {
            var cutoff = now - CoalescingWindow;
            var existing = await dbContext
                .UserNotifications.Where(n =>
                    n.UserId == input.UserId
                    && !n.IsRead
                    && n.Type == input.Type
                    && n.GroupKey == groupKey
                    && n.CreatedAt >= cutoff
                )
                .OrderByDescending(n => n.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing is not null)
            {
                var updated = NotificationGroupingHelper.BuildCoalescedUpdate(
                    existing.Type,
                    existing.GroupCount,
                    existing.BoardId,
                    existing.CardId,
                    existing.ActionUrl,
                    input
                );

                var coalescedTitle = Truncate(updated.Title.Trim(), 200);
                var coalescedBody = Truncate(updated.Body.Trim(), 1000);
                var coalescedUrl = string.IsNullOrWhiteSpace(updated.ActionUrl)
                    ? null
                    : Truncate(updated.ActionUrl.Trim(), 500);

                existing.Title = coalescedTitle;
                existing.Body = coalescedBody;
                existing.ActionUrl = coalescedUrl;
                existing.BoardId = updated.BoardId;
                existing.CardId = updated.CardId;
                existing.GroupCount = updated.GroupCount;
                existing.CreatedAt = now;

                var shouldPushCoalesced =
                    pushAllowed
                    && (
                        !existing.LastPushSentAt.HasValue
                        || (now - existing.LastPushSentAt.Value) >= CoalescedPushCooldown
                    );
                if (shouldPushCoalesced)
                {
                    existing.LastPushSentAt = now;
                }

                await dbContext.SaveChangesAsync(cancellationToken);

                if (shouldPushCoalesced)
                {
                    await TrySendPushAsync(
                        input.UserId,
                        existing.Id,
                        coalescedTitle,
                        coalescedBody,
                        coalescedUrl,
                        groupKey,
                        cancellationToken
                    );
                }

                return true;
            }
        }

        var title = Truncate(input.Title.Trim(), 200);
        var body = Truncate(input.Body.Trim(), 1000);
        var actionUrl = string.IsNullOrWhiteSpace(input.ActionUrl)
            ? null
            : Truncate(input.ActionUrl.Trim(), 500);

        var entity = new UserNotification
        {
            Id = Guid.NewGuid(),
            UserId = input.UserId,
            Type = input.Type,
            Title = title,
            Body = body,
            ActionUrl = actionUrl,
            BoardId = input.BoardId,
            CardId = input.CardId,
            DeduplicationKey = dedupKey,
            GroupKey = groupKey,
            GroupCount = Math.Max(1, input.GroupCount),
            LastPushSentAt = pushAllowed ? now : null,
            IsRead = false,
        };

        dbContext.UserNotifications.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (pushAllowed)
        {
            await TrySendPushAsync(
                input.UserId,
                entity.Id,
                title,
                body,
                actionUrl,
                groupKey ?? dedupKey ?? $"slide-{input.Type}",
                cancellationToken
            );
        }

        return true;
    }

    private async Task TrySendPushAsync(
        Guid userId,
        Guid notificationId,
        string title,
        string body,
        string? actionUrl,
        string tag,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await pushNotificationService.SendToUserAsync(
                userId,
                new PushNotificationMessage(title, body, Url: actionUrl, Tag: tag),
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Failed to bridge notification {NotificationId} to Web Push for user {UserId}.",
                notificationId,
                userId
            );
        }
    }

    private static string? NormalizeKey(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Truncate(value.Trim(), 160);

    private static bool IsTypeEnabled(UserNotificationPreference? prefs, NotificationType type)
    {
        if (prefs is null)
        {
            return true;
        }

        return type switch
        {
            NotificationType.Mentioned => prefs.NotifyOnMention,
            NotificationType.CardAssigned => prefs.NotifyOnAssignment,
            NotificationType.CommentAdded => prefs.NotifyOnComment,
            NotificationType.DueSoon => prefs.NotifyOnDueSoon,
            NotificationType.Overdue => prefs.NotifyOnOverdue,
            NotificationType.DueToday => prefs.NotifyOnDueToday,
            NotificationType.BoardShared => prefs.NotifyOnBoardShare,
            NotificationType.AutomationTriggered => prefs.NotifyOnAutomation,
            _ => true,
        };
    }

    internal static bool IsWithinQuietHours(
        UserNotificationPreference? prefs,
        DateTimeOffset utcNow
    )
    {
        if (prefs?.QuietHoursStartUtc is not int start || prefs.QuietHoursEndUtc is not int end)
        {
            return false;
        }

        var hour = utcNow.UtcDateTime.Hour;
        if (start < end)
        {
            return hour >= start && hour < end;
        }

        if (start > end)
        {
            return hour >= start || hour < end;
        }

        return false;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static UserNotificationPreferenceDto MapPreferences(UserNotificationPreference p)
    {
        var times = DueTodayReminderTimeHelper.ParseStoredTimes(p.DueTodayReminderTime);
        return new(
            p.NotifyOnMention,
            p.NotifyOnAssignment,
            p.NotifyOnComment,
            p.NotifyOnDueSoon,
            p.NotifyOnBoardShare,
            p.NotifyOnAutomation,
            p.EnableWebPush,
            p.EnableEmailDigest,
            p.DigestFrequency,
            p.QuietHoursStartUtc,
            p.QuietHoursEndUtc,
            p.NotifyOnDueToday,
            times[0],
            p.TimeZoneId,
            times,
            p.NotifyOnOverdue
        );
    }
}
