namespace App.Data.Entities;

public sealed class ProjectBoardWorkItemType
{
    public Guid ProjectBoardId { get; set; }

    public Guid WorkItemTypeId { get; set; }

    public ProjectBoard ProjectBoard { get; set; } = null!;

    public WorkItemType WorkItemType { get; set; } = null!;
}
