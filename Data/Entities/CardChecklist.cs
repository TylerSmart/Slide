namespace App.Data.Entities;

public sealed class CardChecklist : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CardId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Position { get; set; } = "V";

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Card Card { get; set; } = null!;

    public ICollection<CardChecklistItem> Items { get; set; } = new List<CardChecklistItem>();
}
