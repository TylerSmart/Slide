namespace App.Data.Entities;

public sealed class WorkItemType : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Icon { get; set; } = "check_box";

    public string Color { get; set; } = "#2563eb";

    public string? Description { get; set; }

    public int HierarchyLevel { get; set; }

    public bool IsDefault { get; set; }

    public string Position { get; set; } = "V";

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<WorkItemTypeStatus> AllowedStatuses { get; set; } =
        new List<WorkItemTypeStatus>();

    public ICollection<ProjectBoardWorkItemType> ProjectBoardLinks { get; set; } =
        new List<ProjectBoardWorkItemType>();

    public ICollection<Card> Cards { get; set; } = new List<Card>();
}
