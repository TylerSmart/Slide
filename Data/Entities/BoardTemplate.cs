using App.Core.Boards;

namespace App.Data.Entities;

public sealed class BoardTemplate : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OwnerId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Icon { get; set; } = "view_kanban";

    public string AccentColor { get; set; } = "#2563eb";

    public BoardBackgroundType BackgroundType { get; set; } = BoardBackgroundType.Default;

    public CardDensity DefaultCardDensity { get; set; } = CardDensity.Comfortable;

    public string ColumnsJson { get; set; } = "[]";

    public string LabelsJson { get; set; } = "[]";

    public string CustomFieldsJson { get; set; } = "[]";

    public string? FeatureSettingsJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public User Owner { get; set; } = null!;
}
