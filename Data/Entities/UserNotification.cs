using App.Core.Notifications;

namespace App.Data.Entities;

public sealed class UserNotification : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public NotificationType Type { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public string? ActionUrl { get; set; }

    public Guid? BoardId { get; set; }

    public Guid? CardId { get; set; }

    public string? DeduplicationKey { get; set; }

    public string? GroupKey { get; set; }

    public int GroupCount { get; set; } = 1;

    public DateTimeOffset? LastPushSentAt { get; set; }

    public bool IsRead { get; set; }

    public DateTimeOffset? ReadAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public User User { get; set; } = null!;

    public Board? Board { get; set; }

    public Card? Card { get; set; }
}
