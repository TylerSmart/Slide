using App.Core.Notifications;

namespace App.Data.Entities;

public sealed class UserNotificationPreference : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public bool NotifyOnMention { get; set; } = true;

    public bool NotifyOnAssignment { get; set; } = true;

    public bool NotifyOnComment { get; set; } = true;

    public bool NotifyOnDueSoon { get; set; } = true;

    public bool NotifyOnOverdue { get; set; } = true;

    public bool NotifyOnDueToday { get; set; } = true;

    public string? DueTodayReminderTime { get; set; } = "08:00";

    public string? TimeZoneId { get; set; }

    public bool NotifyOnBoardShare { get; set; } = true;

    public bool NotifyOnAutomation { get; set; } = true;

    public bool EnableWebPush { get; set; } = true;

    public bool EnableEmailDigest { get; set; }

    public DigestFrequency DigestFrequency { get; set; } = DigestFrequency.Daily;

    public int? QuietHoursStartUtc { get; set; }

    public int? QuietHoursEndUtc { get; set; }

    public DateTimeOffset? LastDigestSentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public User User { get; set; } = null!;
}
