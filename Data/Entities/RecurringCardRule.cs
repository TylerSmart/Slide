using App.Core.Automations;
using App.Core.Boards;

namespace App.Data.Entities;

public sealed class RecurringCardRule : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string TitlePattern { get; set; } = string.Empty;

    public string? DescriptionMarkdown { get; set; }

    public CardPriority Priority { get; set; } = CardPriority.None;

    public Guid TargetColumnId { get; set; }

    public Guid? TargetSwimlaneId { get; set; }

    public Guid? CardTemplateId { get; set; }

    public Guid? SourceCardId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Weekly;

    public int IntervalDays { get; set; } = 7;

    public RecurrenceIntervalUnit IntervalUnit { get; set; } = RecurrenceIntervalUnit.Days;

    public int IntervalValue { get; set; } = 1;

    public int DaysOfWeek { get; set; }

    public int? DayOfMonth { get; set; }

    public RecurrenceMonthlyPattern MonthlyPattern { get; set; } =
        RecurrenceMonthlyPattern.DayOfMonth;

    public RecurrenceMonthlyOrdinal? MonthlyOrdinal { get; set; }

    public RecurrenceMonthlyDayType? MonthlyDayType { get; set; }

    public DateTimeOffset NextRunAt { get; set; }

    public DateTimeOffset? LastRunAt { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public BoardColumn TargetColumn { get; set; } = null!;

    public BoardSwimlane? TargetSwimlane { get; set; }

    public CardTemplate? CardTemplate { get; set; }

    public Card? SourceCard { get; set; }

    public User CreatedByUser { get; set; } = null!;
}
