namespace App.Data.Entities;

public sealed class CardChecklistItem : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ChecklistId { get; set; }

    public string Title { get; set; } = string.Empty;

    public bool IsCompleted { get; set; }

    public string Position { get; set; } = "V";

    public DateTimeOffset? DueDate { get; set; }

    public Guid? AssigneeId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public CardChecklist Checklist { get; set; } = null!;

    public User? Assignee { get; set; }
}
