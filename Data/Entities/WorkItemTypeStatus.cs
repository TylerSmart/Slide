namespace App.Data.Entities;

public sealed class WorkItemTypeStatus
{
    public Guid WorkItemTypeId { get; set; }

    public Guid StatusColumnId { get; set; }

    public WorkItemType WorkItemType { get; set; } = null!;

    public BoardColumn StatusColumn { get; set; } = null!;
}
