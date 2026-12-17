namespace App.Data.Entities;

public sealed class CardTimeEntry : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid CardId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    public int DurationSeconds { get; set; }

    public string? Note { get; set; }

    public bool IsManual { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public Card Card { get; set; } = null!;

    public User User { get; set; } = null!;
}
