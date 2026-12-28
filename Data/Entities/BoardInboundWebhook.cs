using App.Core.Automations;

namespace App.Data.Entities;

public sealed class BoardInboundWebhook : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public InboundWebhookProvider Provider { get; set; } = InboundWebhookProvider.Generic;

    public string TokenHash { get; set; } = string.Empty;

    public string? Secret { get; set; }

    public Guid TargetColumnId { get; set; }

    public Guid? DefaultWorkItemTypeId { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTimeOffset? LastReceivedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public BoardColumn TargetColumn { get; set; } = null!;
}
