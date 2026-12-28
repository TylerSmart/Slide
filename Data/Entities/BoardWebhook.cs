using App.Core.Automations;

namespace App.Data.Entities;

public sealed class BoardWebhook : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public WebhookFormat Format { get; set; } = WebhookFormat.GenericJson;

    public bool IsEnabled { get; set; } = true;

    public string? Secret { get; set; }

    public string EventsJson { get; set; } = "[]";

    public DateTimeOffset? LastDeliveredAt { get; set; }

    public int? LastStatusCode { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<BoardWebhookDelivery> Deliveries { get; set; } =
        new List<BoardWebhookDelivery>();
}
