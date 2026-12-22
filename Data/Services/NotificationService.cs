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
                n.CreatedAt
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
        await NotifyCoreAsync(input, DateTimeOffset.UtcNow, cancellationToken);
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

        var recipientIds = dueCards
            .SelectMany(card =>
                card.Assignees.Count > 0
                    ? card.Assignees.Select(a => a.UserId)
                    : card
                        .Board.Members.Where(m => m.Role <= BoardRole.Editor)
                        .Select(m => m.UserId)
            )
            .Distinct()
            .ToList();

        if (recipientIds.Count == 0)
        {
            return 0;
        }

        var prefsByUser = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .Where(p => recipientIds.Contains(p.UserId))
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var created = 0;
        foreach (var card in dueCards)
        {
            var cardRecipients = (
                card.Assignees.Count > 0
                    ? card.Assignees.Select(a => a.UserId)
                    : card
                        .Board.Members.Where(m => m.Role <= BoardRole.Editor)
                        .Select(m => m.UserId)
            ).Distinct();

            var dueDay = DateOnly.FromDateTime(card.DueDate!.Value.UtcDateTime);
            var dateLabel = dueDay.ToString("MMM d", CultureInfo.InvariantCulture);
            var actionUrl = $"/boards/{card.BoardId}/cards/{card.CardKey}";

            foreach (var recipientId in cardRecipients)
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
                NotificationType type;
                string title;
                string body;
                string dedupKey;

                if (dueDay == localToday.AddDays(1))
                {
                    if (prefs is { NotifyOnDueSoon: false })
                    {
                        continue;
                    }

                    type = NotificationType.DueSoon;
                    title = $"Due soon: {card.CardKey}";
                    body = $"{card.Title} is due tomorrow ({dateLabel}).";
                    dedupKey =
                        $"duesoon:{card.Id}:{dueDay.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";
                }
                else if (dueDay < localToday)
                {
                    if (prefs is { NotifyOnOverdue: false })
                    {
                        continue;
                    }

                    type = NotificationType.Overdue;
                    title = $"Overdue card: {card.CardKey}";
                    body = $"{card.Title} was due on {dateLabel}.";
                    dedupKey =
                        $"overdue:{card.Id}:{localToday.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";
                }
                else
                {
                    continue;
                }

                var inserted = await NotifyCoreAsync(
                    new CreateNotificationInput(
                        recipientId,
                        type,
                        title,
                        body,
                        actionUrl,
                        card.BoardId,
                        card.Id,
                        dedupKey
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
            var dueTodayCards = userCards
                .Where(c => DateOnly.FromDateTime(c.DueDate!.Value.UtcDateTime) == localToday)
                .OrderBy(c => c.CardKey, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (dueTodayCards.Count == 0)
            {
                continue;
            }

            var dedupKey =
                $"duetoday:{localToday.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}:{dueSlot}";
            string title;
            string body;
            string actionUrl;
            Guid? boardId;
            Guid? cardId;

            if (dueTodayCards.Count == 1)
            {
                var single = dueTodayCards[0];
                title = $"Due today: {single.CardKey} — {single.Title}";
                body = $"{single.Board.Title} · Due today";
                actionUrl = $"/boards/{single.BoardId}/cards/{single.CardKey}";
                boardId = single.BoardId;
                cardId = single.Id;
            }
            else
            {
                title = $"{dueTodayCards.Count} items due today";
                var preview = string.Join(
                    ", ",
                    dueTodayCards.Take(3).Select(c => $"{c.CardKey} {c.Title}")
                );
                var overflow = dueTodayCards.Count > 3 ? $", +{dueTodayCards.Count - 3} more" : "";
                body = $"{preview}{overflow}";
                var distinctBoards = dueTodayCards.Select(c => c.BoardId).Distinct().ToList();
                boardId = distinctBoards.Count == 1 ? distinctBoards[0] : null;
                cardId = null;
                actionUrl = boardId.HasValue ? $"/boards/{boardId.Value}" : "/focus";
            }

            var inserted = await NotifyCoreAsync(
                new CreateNotificationInput(
                    userId,
                    NotificationType.DueToday,
                    title,
                    body,
                    actionUrl,
                    boardId,
                    cardId,
                    dedupKey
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

        var dedupKey = string.IsNullOrWhiteSpace(input.DeduplicationKey)
            ? null
            : Truncate(input.DeduplicationKey.Trim(), 200);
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
            IsRead = false,
        };

        dbContext.UserNotifications.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (
            input.BridgeToWebPush
            && (prefs?.EnableWebPush ?? true)
            && !IsWithinQuietHours(prefs, now)
        )
        {
            try
            {
                await pushNotificationService.SendToUserAsync(
                    input.UserId,
                    new PushNotificationMessage(
                        title,
                        body,
                        Url: actionUrl,
                        Tag: dedupKey ?? $"slide-{input.Type}"
                    ),
                    cancellationToken
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "Failed to bridge notification {NotificationId} to Web Push for user {UserId}.",
                    entity.Id,
                    input.UserId
                );
            }
        }

        return true;
    }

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
