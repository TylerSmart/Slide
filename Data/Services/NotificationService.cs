using System.Globalization;
using App.Core.Boards;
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
                DueTodayReminderTime: "08:00",
                TimeZoneId: null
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

        string? normalizedReminderTime = null;
        if (!string.IsNullOrWhiteSpace(request.DueTodayReminderTime))
        {
            var rawTime = request.DueTodayReminderTime.Trim();
            if (
                !TimeSpan.TryParseExact(
                    rawTime,
                    @"hh\:mm",
                    CultureInfo.InvariantCulture,
                    out var parsedTime
                )
                || parsedTime < TimeSpan.Zero
                || parsedTime >= TimeSpan.FromHours(24)
            )
            {
                throw new DomainValidationException(
                    "Due-today reminder time must be in 24-hour HH:mm format (00:00 to 23:59).",
                    "Invalid reminder time"
                );
            }

            normalizedReminderTime = parsedTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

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
        prefs.NotifyOnBoardShare = request.NotifyOnBoardShare;
        prefs.NotifyOnAutomation = request.NotifyOnAutomation;
        prefs.EnableWebPush = request.EnableWebPush;
        prefs.EnableEmailDigest = request.EnableEmailDigest;
        prefs.DigestFrequency = request.DigestFrequency;
        prefs.QuietHoursStartUtc = request.QuietHoursStartUtc;
        prefs.QuietHoursEndUtc = request.QuietHoursEndUtc;
        prefs.NotifyOnDueToday = request.NotifyOnDueToday;
        prefs.DueTodayReminderTime = normalizedReminderTime ?? "08:00";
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

    public async Task<int> ScanDueNotificationsAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var horizon = now.AddHours(24);

        var dueCards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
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

        var created = 0;
        foreach (var card in dueCards)
        {
            if (card.Assignees.Count == 0)
            {
                continue;
            }

            var isOverdue = card.DueDate!.Value < now;
            var type = isOverdue ? NotificationType.Overdue : NotificationType.DueSoon;
            var dueKey = card.DueDate.Value.UtcDateTime.ToString(
                "yyyyMMddHH",
                CultureInfo.InvariantCulture
            );
            var dedupPrefix = isOverdue ? "overdue" : "duesoon";
            var title = isOverdue ? $"Overdue card: {card.CardKey}" : $"Due soon: {card.CardKey}";
            var body = isOverdue
                ? $"{card.Title} was due on {card.DueDate.Value.UtcDateTime:MMM d, HH:mm} UTC."
                : $"{card.Title} is due on {card.DueDate.Value.UtcDateTime:MMM d, HH:mm} UTC.";
            var actionUrl = $"/boards/{card.BoardId}/cards/{card.CardKey}";

            foreach (var assignee in card.Assignees)
            {
                var inserted = await NotifyCoreAsync(
                    new CreateNotificationInput(
                        assignee.UserId,
                        type,
                        title,
                        body,
                        actionUrl,
                        card.BoardId,
                        card.Id,
                        $"{dedupPrefix}:{card.Id}:{dueKey}"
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
            var reminderTimeStr = string.IsNullOrWhiteSpace(prefs?.DueTodayReminderTime)
                ? "08:00"
                : prefs!.DueTodayReminderTime!.Trim();

            if (
                !TimeSpan.TryParseExact(
                    reminderTimeStr,
                    @"hh\:mm",
                    CultureInfo.InvariantCulture,
                    out var reminderTime
                )
            )
            {
                reminderTime = TimeSpan.FromHours(8);
                reminderTimeStr = "08:00";
            }

            if (localNow.TimeOfDay < reminderTime)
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
                $"duetoday:{localToday.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}:{reminderTimeStr}";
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

        if ((prefs?.EnableWebPush ?? true) && !IsWithinQuietHours(prefs, now))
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
            NotificationType.DueSoon or NotificationType.Overdue => prefs.NotifyOnDueSoon,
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

    private static UserNotificationPreferenceDto MapPreferences(UserNotificationPreference p) =>
        new(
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
            p.DueTodayReminderTime ?? "08:00",
            p.TimeZoneId
        );
}
