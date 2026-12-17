namespace App.Data.Entities;

public sealed class CardCustomFieldValue : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid CardId { get; set; }

    public Guid CustomFieldId { get; set; }

    public string? TextValue { get; set; }

    public decimal? NumberValue { get; set; }

    public DateTimeOffset? DateValue { get; set; }

    public bool? BoolValue { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public Card Card { get; set; } = null!;

    public BoardCustomField CustomField { get; set; } = null!;
}
