namespace App.Data.Entities;

public sealed class CardLabel
{
    public Guid CardId { get; set; }

    public Guid LabelId { get; set; }

    public Card Card { get; set; } = null!;

    public BoardLabel Label { get; set; } = null!;
}
