namespace App.Data.Entities;

public sealed class CardComment : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CardId { get; set; }

    public Guid AuthorId { get; set; }

    public string BodyMarkdown { get; set; } = string.Empty;

    public bool IsEdited { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Card Card { get; set; } = null!;

    public User Author { get; set; } = null!;
}
