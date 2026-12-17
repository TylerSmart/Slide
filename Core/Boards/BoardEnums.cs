namespace App.Core.Boards;

public enum BoardRole
{
    Owner = 0,
    Editor = 1,
    Viewer = 2,
}

public enum BoardBackgroundType
{
    Default = 0,
    Tint = 1,
    Dots = 2,
    Grid = 3,
    CoverImage = 4,
}

public enum CardDensity
{
    Compact = 0,
    Comfortable = 1,
    Detailed = 2,
}

public enum ColumnStage
{
    Backlog = 0,
    Active = 1,
    Done = 2,
}

public enum CardPriority
{
    None = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4,
}

public enum CardActivityType
{
    Created = 0,
    Updated = 1,
    Moved = 2,
    Archived = 3,
    Restored = 4,
    Commented = 5,
    Assigned = 6,
    Unassigned = 7,
    ChecklistCompleted = 8,
    LabelChanged = 9,
}
