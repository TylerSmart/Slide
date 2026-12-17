namespace App.Data.Entities;

public sealed class CardAssignee
{
    public Guid CardId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

    public Card Card { get; set; } = null!;

    public User User { get; set; } = null!;
}
