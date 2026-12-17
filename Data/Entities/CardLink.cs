using App.Core.Boards;

namespace App.Data.Entities;

public sealed class CardLink : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid SourceCardId { get; set; }

    public Guid TargetCardId { get; set; }

    public CardLinkType LinkType { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public Card SourceCard { get; set; } = null!;

    public Card TargetCard { get; set; } = null!;

    public User CreatedByUser { get; set; } = null!;
}
