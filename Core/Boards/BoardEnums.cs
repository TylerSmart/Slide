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
    AttachmentAdded = 10,
    AttachmentDeleted = 11,
    LinkAdded = 12,
    LinkRemoved = 13,
    MemberAdded = 14,
    MemberRemoved = 15,
    CustomFieldUpdated = 16,
    TimeLogged = 17,
    AutomationApplied = 18,
    RecurringCreated = 19,
    Requeued = 20,
    Flagged = 21,
    Unflagged = 22,
}

public enum CardRecurrenceFrequency
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Biweekly = 3,
    Monthly = 4,
    CustomDays = 5,
    Custom = 6,
    Yearly = 7,
}

public enum RecurrenceIntervalUnit
{
    Days = 0,
    Weeks = 1,
    Months = 2,
    Years = 3,
}

public enum RecurrenceMonthlyPattern
{
    DayOfMonth = 0,
    OrdinalWeekday = 1,
    LastDayOfMonth = 2,
}

public enum RecurrenceMonthlyOrdinal
{
    First = 1,
    Second = 2,
    Third = 3,
    Fourth = 4,
    Last = 5,
}

public enum RecurrenceMonthlyDayType
{
    Sunday = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 3,
    Thursday = 4,
    Friday = 5,
    Saturday = 6,
    Weekday = 7,
    WeekendDay = 8,
}

public enum CardRecurrenceMode
{
    AfterCompletion = 0,
    FixedSchedule = 1,
}

public enum CustomFieldType
{
    Text = 0,
    Number = 1,
    Dropdown = 2,
    Date = 3,
    Checkbox = 4,
    Url = 5,
}

public enum BulkCardActionType
{
    MoveToColumn = 0,
    SetPriority = 1,
    AddLabel = 2,
    RemoveLabel = 3,
    AddAssignee = 4,
    RemoveAssignee = 5,
    Archive = 6,
    Delete = 7,
    SetDueDate = 8,
}

public enum CardLinkType
{
    Blocks = 0,
    RelatedTo = 1,
    ParentOf = 2,
    Duplicates = 3,
}

public enum CardLinkDirection
{
    Blocks = 0,
    BlockedBy = 1,
    RelatedTo = 2,
    ParentOf = 3,
    SubCardOf = 4,
    Duplicates = 5,
    DuplicatedBy = 6,
}
