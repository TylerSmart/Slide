namespace App.Data.Entities;

public sealed class ProjectBoardColumnStatus
{
    public Guid ProjectBoardColumnId { get; set; }

    public Guid StatusColumnId { get; set; }

    public ProjectBoardColumn ProjectBoardColumn { get; set; } = null!;

    public BoardColumn StatusColumn { get; set; } = null!;
}
