using App.Core.Boards;

namespace App.Data.Entities;

public sealed class CardTemplate : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string TitlePattern { get; set; } = string.Empty;

    public string? DescriptionMarkdown { get; set; }

    public CardPriority Priority { get; set; } = CardPriority.None;

    public decimal? StoryPoints { get; set; }

    public string? CoverColor { get; set; }

    public string LabelIdsJson { get; set; } = "[]";

    public string ChecklistsJson { get; set; } = "[]";

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;
}
