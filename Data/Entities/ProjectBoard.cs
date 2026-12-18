namespace App.Data.Entities;

public sealed class ProjectBoard : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Icon { get; set; } = "view_kanban";

    public bool IsDefault { get; set; }

    public string Position { get; set; } = "V";

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<ProjectBoardWorkItemType> FilteredWorkItemTypes { get; set; } =
        new List<ProjectBoardWorkItemType>();

    public ICollection<ProjectBoardColumn> Columns { get; set; } = new List<ProjectBoardColumn>();
}
