namespace App.Data.Entities;

public sealed class ProjectBoardColumn : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProjectBoardId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Position { get; set; } = "V";

    public int? WipLimit { get; set; }

    public bool EnforceWipLimit { get; set; }

    public bool IsCollapsed { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public ProjectBoard ProjectBoard { get; set; } = null!;

    public ICollection<ProjectBoardColumnStatus> MappedStatuses { get; set; } =
        new List<ProjectBoardColumnStatus>();
}
