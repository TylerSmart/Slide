using App.Core.Boards;

namespace App.Data.Entities;

public sealed class CardActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid CardId { get; set; }

    public Guid ActorUserId { get; set; }

    public CardActivityType EventType { get; set; }

    public Guid? FromColumnId { get; set; }

    public Guid? ToColumnId { get; set; }

    public ColumnStage? FromStage { get; set; }

    public ColumnStage? ToStage { get; set; }

    public string Summary { get; set; } = string.Empty;

    public string? ChangesJson { get; set; }

    public string? ClientAttribution { get; set; }

    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;

    public Board Board { get; set; } = null!;

    public Card Card { get; set; } = null!;

    public User ActorUser { get; set; } = null!;
}
