using App.Core.Boards;

namespace App.Data.Entities;

public sealed class Card : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid ColumnId { get; set; }

    public Guid? SwimlaneId { get; set; }

    public Guid? WorkItemTypeId { get; set; }

    public Guid? ParentCardId { get; set; }

    public int CardNumber { get; set; }

    public string CardKey { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? DescriptionMarkdown { get; set; }

    public string Position { get; set; } = "V";

    public CardPriority Priority { get; set; } = CardPriority.None;

    public DateTimeOffset? StartDate { get; set; }

    public DateTimeOffset? DueDate { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset ColumnEnteredAt { get; set; }

    public decimal? StoryPoints { get; set; }

    public int? EstimatedMinutes { get; set; }

    public string? CoverColor { get; set; }

    public string? Resolution { get; set; }

    public Guid? CoverAttachmentId { get; set; }

    public CardRecurrenceFrequency RecurrenceFrequency { get; set; } = CardRecurrenceFrequency.None;

    public int RecurrenceIntervalDays { get; set; } = 7;

    public RecurrenceIntervalUnit RecurrenceIntervalUnit { get; set; } =
        RecurrenceIntervalUnit.Days;

    public int RecurrenceIntervalValue { get; set; } = 1;

    public int RecurrenceDaysOfWeek { get; set; }

    public int? RecurrenceDayOfMonth { get; set; }

    public RecurrenceMonthlyPattern RecurrenceMonthlyPattern { get; set; } =
        RecurrenceMonthlyPattern.DayOfMonth;

    public RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal { get; set; }

    public RecurrenceMonthlyDayType? RecurrenceMonthlyDayType { get; set; }

    public CardRecurrenceMode RecurrenceMode { get; set; } = CardRecurrenceMode.AfterCompletion;

    public bool RecurrenceRequeueImmediately { get; set; }

    public Guid? RecurrenceTargetColumnId { get; set; }

    public DateTimeOffset? NextRequeueAt { get; set; }

    public DateTimeOffset? LastRequeuedAt { get; set; }

    public bool RecurrenceResetChecklists { get; set; } = true;

    public bool IsArchived { get; set; }

    public DateTimeOffset? ArchivedAt { get; set; }

    public bool IsFlagged { get; set; }

    public string? FlagNote { get; set; }

    public DateTimeOffset? FlaggedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public BoardColumn Column { get; set; } = null!;

    public BoardSwimlane? Swimlane { get; set; }

    public WorkItemType? WorkItemType { get; set; }

    public Card? ParentCard { get; set; }

    public ICollection<Card> ChildCards { get; set; } = new List<Card>();

    public ICollection<CardLabel> Labels { get; set; } = new List<CardLabel>();

    public ICollection<CardAssignee> Assignees { get; set; } = new List<CardAssignee>();

    public ICollection<CardChecklist> Checklists { get; set; } = new List<CardChecklist>();

    public ICollection<CardComment> Comments { get; set; } = new List<CardComment>();

    public ICollection<CardActivity> Activities { get; set; } = new List<CardActivity>();

    public ICollection<CardAttachment> Attachments { get; set; } = new List<CardAttachment>();

    public ICollection<CardLink> OutgoingLinks { get; set; } = new List<CardLink>();

    public ICollection<CardLink> IncomingLinks { get; set; } = new List<CardLink>();

    public ICollection<CardCustomFieldValue> CustomFieldValues { get; set; } =
        new List<CardCustomFieldValue>();

    public ICollection<CardTimeEntry> TimeEntries { get; set; } = new List<CardTimeEntry>();
}
