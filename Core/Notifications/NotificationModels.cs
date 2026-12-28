using System.ComponentModel.DataAnnotations;

namespace App.Core.Notifications;

public enum NotificationType
{
    Mentioned = 0,
    CardAssigned = 1,
    CommentAdded = 2,
    DueSoon = 3,
    Overdue = 4,
    BoardShared = 5,
    AutomationTriggered = 6,
    DueToday = 7,
    General = 8,
    CardUnblocked = 9,
}

public enum DigestFrequency
{
    Off = 0,
    Daily = 1,
    Weekly = 2,
}

public sealed record UserNotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Body,
    string? ActionUrl,
    Guid? BoardId,
    Guid? CardId,
    bool IsRead,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt,
    int GroupCount = 1
);

public sealed record NotificationFeedDto(int UnreadCount, IReadOnlyList<UserNotificationDto> Items);

public sealed record UserNotificationPreferenceDto(
    bool NotifyOnMention,
    bool NotifyOnAssignment,
    bool NotifyOnComment,
    bool NotifyOnDueSoon,
    bool NotifyOnBoardShare,
    bool NotifyOnAutomation,
    bool EnableWebPush,
    bool EnableEmailDigest,
    DigestFrequency DigestFrequency,
    int? QuietHoursStartUtc,
    int? QuietHoursEndUtc,
    bool NotifyOnDueToday = true,
    string? DueTodayReminderTime = "08:00",
    string? TimeZoneId = null,
    IReadOnlyList<string>? DueTodayReminderTimes = null,
    bool NotifyOnOverdue = true
);

public sealed record UpdateNotificationPreferencesRequest(
    bool NotifyOnMention = true,
    bool NotifyOnAssignment = true,
    bool NotifyOnComment = true,
    bool NotifyOnDueSoon = true,
    bool NotifyOnBoardShare = true,
    bool NotifyOnAutomation = true,
    bool EnableWebPush = true,
    bool EnableEmailDigest = false,
    DigestFrequency DigestFrequency = DigestFrequency.Daily,
    [Range(0, 23)] int? QuietHoursStartUtc = null,
    [Range(0, 23)] int? QuietHoursEndUtc = null,
    bool NotifyOnDueToday = true,
    [MaxLength(200)] string? DueTodayReminderTime = "08:00",
    [MaxLength(100)] string? TimeZoneId = null,
    IReadOnlyList<string>? DueTodayReminderTimes = null,
    bool NotifyOnOverdue = true
);

public sealed record SyncTimeZoneRequest([Required, MaxLength(100)] string TimeZoneId);

public sealed record CreateNotificationInput(
    Guid UserId,
    NotificationType Type,
    string Title,
    string Body,
    string? ActionUrl = null,
    Guid? BoardId = null,
    Guid? CardId = null,
    string? DeduplicationKey = null,
    bool BridgeToWebPush = true,
    string? GroupKey = null,
    string? GroupContextLabel = null,
    string? GroupItemLabel = null,
    string? GroupActionUrl = null,
    int GroupCount = 1
);
