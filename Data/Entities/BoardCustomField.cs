using App.Core.Boards;

namespace App.Data.Entities;

public sealed class BoardCustomField : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public CustomFieldType FieldType { get; set; } = CustomFieldType.Text;

    public string OptionsJson { get; set; } = "[]";

    public bool ShowOnCardFace { get; set; }

    public string Position { get; set; } = "V";

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<CardCustomFieldValue> Values { get; set; } =
        new List<CardCustomFieldValue>();
}
