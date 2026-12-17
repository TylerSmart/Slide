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
                QuietHoursEndUtc: null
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
            p.QuietHoursEndUtc
        );
}
