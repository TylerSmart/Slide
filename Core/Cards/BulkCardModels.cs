using System.ComponentModel.DataAnnotations;
using App.Core.Boards;

namespace App.Core.Cards;

public sealed record BulkCardActionRequest(
    [Required] IReadOnlyList<Guid> CardIds,
    BulkCardActionType Action,
    Guid? TargetColumnId = null,
    Guid? TargetSwimlaneId = null,
    CardPriority? Priority = null,
    Guid? LabelId = null,
    Guid? AssigneeUserId = null,
    [MaxLength(80)] string? Resolution = null,
    [MaxLength(10000)] string? ClosingCommentMarkdown = null,
    DateTimeOffset? DueDate = null
);

public sealed record BulkCardActionResultDto(
    int AffectedCount,
    IReadOnlyList<Guid> AffectedCardIds
);

public sealed record BulkEditCardsRequest(
    [Required] IReadOnlyList<Guid> CardIds,
    bool UpdateColumn = false,
    Guid? TargetColumnId = null,
    bool UpdateSwimlane = false,
    Guid? TargetSwimlaneId = null,
    bool UpdateWorkItemType = false,
    Guid? WorkItemTypeId = null,
    bool UpdateParentCard = false,
    Guid? ParentCardId = null,
    bool UpdatePriority = false,
    CardPriority Priority = CardPriority.None,
    bool UpdateStartDate = false,
    DateTimeOffset? StartDate = null,
    bool UpdateDueDate = false,
    DateTimeOffset? DueDate = null,
    bool UpdateStoryPoints = false,
    [Range(0, 9999)] decimal? StoryPoints = null,
    bool UpdateCoverColor = false,
    [MaxLength(32)] string? CoverColor = null,
    bool UpdateResolution = false,
    [MaxLength(80)] string? Resolution = null,
    IReadOnlyList<Guid>? AddLabelIds = null,
    IReadOnlyList<Guid>? RemoveLabelIds = null,
    IReadOnlyList<Guid>? AddAssigneeIds = null,
    IReadOnlyList<Guid>? RemoveAssigneeIds = null,
    bool UpdateRecurrence = false,
    CardRecurrenceFrequency RecurrenceFrequency = CardRecurrenceFrequency.None,
    [Range(1, 3650)] int RecurrenceIntervalDays = 7,
    RecurrenceIntervalUnit RecurrenceIntervalUnit = RecurrenceIntervalUnit.Days,
    [Range(1, 3650)] int RecurrenceIntervalValue = 1,
    [Range(0, 127)] int RecurrenceDaysOfWeek = 0,
    [Range(1, 31)] int? RecurrenceDayOfMonth = null,
    CardRecurrenceMode RecurrenceMode = CardRecurrenceMode.AfterCompletion,
    bool RecurrenceRequeueImmediately = false,
    Guid? RecurrenceTargetColumnId = null,
    bool RecurrenceResetChecklists = true,
    IReadOnlyList<SetCardCustomFieldValueItem>? CustomFieldUpdates = null,
    RecurrenceMonthlyPattern RecurrenceMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal = null,
    RecurrenceMonthlyDayType? RecurrenceMonthlyDayType = null
);
