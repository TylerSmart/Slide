using App.Core.Boards;

namespace App.Data.Entities;

public sealed class BoardColumn : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Position { get; set; } = "V";

    public string? Color { get; set; }

    public string? Icon { get; set; }

    public int? WipLimit { get; set; }

    public bool EnforceWipLimit { get; set; }

    public ColumnStage Stage { get; set; } = ColumnStage.Active;

    public bool IsCollapsed { get; set; }

    public bool IsArchived { get; set; }

    public DateTimeOffset? ArchivedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<Card> Cards { get; set; } = new List<Card>();
}
