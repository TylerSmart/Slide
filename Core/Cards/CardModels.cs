using System.ComponentModel.DataAnnotations;
using App.Core.Boards;

namespace App.Core.Cards;

public sealed record CardAssigneeDto(Guid UserId, string Username);

public sealed record CardChecklistItemDto(
    Guid Id,
    Guid ChecklistId,
    string Title,
    bool IsCompleted,
    string Position,
    DateTimeOffset? DueDate,
    Guid? AssigneeId,
    string? AssigneeUsername
);

public sealed record CardChecklistDto(
    Guid Id,
    Guid CardId,
    string Title,
    string Position,
    IReadOnlyList<CardChecklistItemDto> Items
);

public sealed record CardCommentDto(
    Guid Id,
    Guid CardId,
    Guid AuthorId,
    string AuthorUsername,
    string BodyMarkdown,
    bool IsEdited,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CardActivityChangeDto(
    string Field,
    string? OldValue,
    string? NewValue,
    string Kind = "field",
    IReadOnlyList<string>? Added = null,
    IReadOnlyList<string>? Removed = null
);

public sealed record CardActivityDto(
    Guid Id,
    Guid BoardId,
    Guid CardId,
    Guid ActorUserId,
    string ActorUsername,
    CardActivityType EventType,
    Guid? FromColumnId,
    Guid? ToColumnId,
    ColumnStage? FromStage,
    ColumnStage? ToStage,
    string Summary,
    DateTimeOffset OccurredAt,
    IReadOnlyList<CardActivityChangeDto>? Changes = null,
    string? ClientAttribution = null
);

public sealed record ChildCardSummaryDto(
    Guid Id,
    string CardKey,
    string Title,
    Guid ColumnId,
    string ColumnTitle,
    ColumnStage Stage,
    string WorkItemTypeName,
    string WorkItemTypeIcon,
    string WorkItemTypeColor,
    CardPriority Priority
);

public sealed record CardSummaryDto(
    Guid Id,
    Guid BoardId,
    Guid ColumnId,
    Guid? SwimlaneId,
    int CardNumber,
    string CardKey,
    string Title,
    string Position,
    CardPriority Priority,
    DateTimeOffset? StartDate,
    DateTimeOffset? DueDate,
    DateTimeOffset? CompletedAt,
    decimal? StoryPoints,
    string? CoverColor,
    Guid? CoverAttachmentId,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<CardAssigneeDto> Assignees,
    int ChecklistItemCount,
    int CompletedChecklistItemCount,
    int CommentCount,
    int AttachmentCount,
    int LinkCount,
    bool IsBlocked,
    int ActiveBlockerCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    IReadOnlyList<CardCustomFieldValueDto> CustomFieldValues,
    int TotalTrackedSeconds,
    Guid? WorkItemTypeId = null,
    string WorkItemTypeName = "Task",
    string WorkItemTypeIcon = "check_box",
    string WorkItemTypeColor = "#2563eb",
    int WorkItemTypeHierarchyLevel = 0,
    Guid? ParentCardId = null,
    string? ParentCardKey = null,
    string? ParentCardTitle = null,
    string? ParentCardColor = null,
    DateTimeOffset? ColumnEnteredAt = null,
    CardRecurrenceFrequency RecurrenceFrequency = CardRecurrenceFrequency.None,
    int RecurrenceIntervalDays = 7,
    CardRecurrenceMode RecurrenceMode = CardRecurrenceMode.AfterCompletion,
    Guid? RecurrenceTargetColumnId = null,
    DateTimeOffset? NextRequeueAt = null,
    DateTimeOffset? LastRequeuedAt = null,
    bool RecurrenceResetChecklists = true,
    string? Resolution = null,
    RecurrenceIntervalUnit RecurrenceIntervalUnit = RecurrenceIntervalUnit.Days,
    int RecurrenceIntervalValue = 1,
    int RecurrenceDaysOfWeek = 0,
    int? RecurrenceDayOfMonth = null,
    bool RecurrenceRequeueImmediately = false,
    bool IsFlagged = false,
    string? FlagNote = null,
    DateTimeOffset? FlaggedAt = null,
    RecurrenceMonthlyPattern RecurrenceMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal = null,
    RecurrenceMonthlyDayType? RecurrenceMonthlyDayType = null,
    int? EstimatedMinutes = null,
    int ChildCardCount = 0,
    int CompletedChildCardCount = 0,
    decimal ChildStoryPointsTotal = 0m,
    decimal CompletedChildStoryPoints = 0m
);

public sealed record CardDetailDto(
    Guid Id,
    Guid BoardId,
    Guid ColumnId,
    Guid? SwimlaneId,
    int CardNumber,
    string CardKey,
    string Title,
    string? DescriptionMarkdown,
    string Position,
    CardPriority Priority,
    DateTimeOffset? StartDate,
    DateTimeOffset? DueDate,
    DateTimeOffset? CompletedAt,
    decimal? StoryPoints,
    string? CoverColor,
    Guid? CoverAttachmentId,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    bool IsBlocked,
    int ActiveBlockerCount,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<CardAssigneeDto> Assignees,
    IReadOnlyList<CardChecklistDto> Checklists,
    IReadOnlyList<CardCommentDto> Comments,
    IReadOnlyList<CardActivityDto> Activities,
    IReadOnlyList<CardAttachmentDto> Attachments,
    IReadOnlyList<CardLinkViewDto> Links,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    IReadOnlyList<CardCustomFieldValueDto> CustomFieldValues,
    IReadOnlyList<CardTimeEntryDto> TimeEntries,
    int TotalTrackedSeconds,
    Guid? WorkItemTypeId = null,
    string WorkItemTypeName = "Task",
    string WorkItemTypeIcon = "check_box",
    string WorkItemTypeColor = "#2563eb",
    int WorkItemTypeHierarchyLevel = 0,
    Guid? ParentCardId = null,
    string? ParentCardKey = null,
    string? ParentCardTitle = null,
    string? ParentCardColor = null,
    IReadOnlyList<ChildCardSummaryDto>? ChildCards = null,
    DateTimeOffset? ColumnEnteredAt = null,
    CardRecurrenceFrequency RecurrenceFrequency = CardRecurrenceFrequency.None,
    int RecurrenceIntervalDays = 7,
    CardRecurrenceMode RecurrenceMode = CardRecurrenceMode.AfterCompletion,
    Guid? RecurrenceTargetColumnId = null,
    DateTimeOffset? NextRequeueAt = null,
    DateTimeOffset? LastRequeuedAt = null,
    bool RecurrenceResetChecklists = true,
    string? Resolution = null,
    RecurrenceIntervalUnit RecurrenceIntervalUnit = RecurrenceIntervalUnit.Days,
    int RecurrenceIntervalValue = 1,
    int RecurrenceDaysOfWeek = 0,
    int? RecurrenceDayOfMonth = null,
    bool RecurrenceRequeueImmediately = false,
    bool IsFlagged = false,
    string? FlagNote = null,
    DateTimeOffset? FlaggedAt = null,
    RecurrenceMonthlyPattern RecurrenceMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal = null,
    RecurrenceMonthlyDayType? RecurrenceMonthlyDayType = null,
    int? EstimatedMinutes = null,
    int TotalActivityCount = 0
);

public sealed record CreateCardRequest(
    [Required] Guid ColumnId,
    Guid? SwimlaneId = null,
    [Required, MaxLength(300)] string Title = "",
    [MaxLength(20000)] string? DescriptionMarkdown = null,
    CardPriority Priority = CardPriority.None,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? DueDate = null,
    [Range(0, 9999)] decimal? StoryPoints = null,
    [MaxLength(32)] string? CoverColor = null,
    IReadOnlyList<Guid>? LabelIds = null,
    IReadOnlyList<Guid>? AssigneeIds = null,
    bool InsertAtTop = false,
    Guid? WorkItemTypeId = null,
    Guid? ParentCardId = null,
    CardRecurrenceFrequency RecurrenceFrequency = CardRecurrenceFrequency.None,
    [Range(1, 3650)] int RecurrenceIntervalDays = 7,
    CardRecurrenceMode RecurrenceMode = CardRecurrenceMode.AfterCompletion,
    Guid? RecurrenceTargetColumnId = null,
    bool RecurrenceResetChecklists = true,
    [MaxLength(80)] string? Resolution = null,
    RecurrenceIntervalUnit RecurrenceIntervalUnit = RecurrenceIntervalUnit.Days,
    [Range(1, 3650)] int RecurrenceIntervalValue = 1,
    [Range(0, 127)] int RecurrenceDaysOfWeek = 0,
    [Range(1, 31)] int? RecurrenceDayOfMonth = null,
    bool RecurrenceRequeueImmediately = false,
    RecurrenceMonthlyPattern RecurrenceMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal = null,
    RecurrenceMonthlyDayType? RecurrenceMonthlyDayType = null,
    [Range(0, 100000)] int? EstimatedMinutes = null
);

public sealed record UpdateCardRequest(
    [Required, MaxLength(300)] string Title = "",
    [MaxLength(20000)] string? DescriptionMarkdown = null,
    CardPriority Priority = CardPriority.None,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? DueDate = null,
    [Range(0, 9999)] decimal? StoryPoints = null,
    [MaxLength(32)] string? CoverColor = null,
    IReadOnlyList<Guid>? LabelIds = null,
    IReadOnlyList<Guid>? AssigneeIds = null,
    Guid? WorkItemTypeId = null,
    Guid? ParentCardId = null,
    bool ClearParentCard = false,
    CardRecurrenceFrequency RecurrenceFrequency = CardRecurrenceFrequency.None,
    [Range(1, 3650)] int RecurrenceIntervalDays = 7,
    CardRecurrenceMode RecurrenceMode = CardRecurrenceMode.AfterCompletion,
    Guid? RecurrenceTargetColumnId = null,
    bool RecurrenceResetChecklists = true,
    [MaxLength(80)] string? Resolution = null,
    bool UpdateResolution = false,
    RecurrenceIntervalUnit RecurrenceIntervalUnit = RecurrenceIntervalUnit.Days,
    [Range(1, 3650)] int RecurrenceIntervalValue = 1,
    [Range(0, 127)] int RecurrenceDaysOfWeek = 0,
    [Range(1, 31)] int? RecurrenceDayOfMonth = null,
    bool RecurrenceRequeueImmediately = false,
    RecurrenceMonthlyPattern RecurrenceMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? RecurrenceMonthlyOrdinal = null,
    RecurrenceMonthlyDayType? RecurrenceMonthlyDayType = null,
    [Range(0, 100000)] int? EstimatedMinutes = null,
    bool UpdateEstimatedMinutes = false
);

public sealed record ColumnCardsPageDto(
    IReadOnlyList<CardSummaryDto> Cards,
    int TotalCount,
    int Skip,
    int Take,
    bool HasMore
);

public sealed record ApplyBoardSortOrderRequest(
    [Required, MaxLength(32)] string SortField,
    [MaxLength(8)] string? SortDirection = null,
    IReadOnlyList<Guid>? ColumnIds = null
);

public sealed record ApplyBoardSortOrderResultDto(
    int UpdatedCardCount,
    int UpdatedColumnCount,
    string SortField,
    string SortDirection
);

public sealed record MoveCardRequest(
    [Required] Guid TargetColumnId,
    Guid? TargetSwimlaneId = null,
    Guid? BeforeCardId = null,
    Guid? AfterCardId = null,
    [MaxLength(80)] string? Resolution = null,
    [MaxLength(10000)] string? ClosingCommentMarkdown = null,
    Guid? DuplicateOfCardId = null
);

public sealed record SetCardFlagRequest(
    bool IsFlagged,
    [MaxLength(10000)] string? NoteMarkdown = null
);

public sealed record CreateChecklistRequest([Required, MaxLength(160)] string Title);

public sealed record UpdateChecklistRequest([Required, MaxLength(160)] string Title);

public sealed record CreateChecklistItemRequest(
    [Required, MaxLength(300)] string Title,
    DateTimeOffset? DueDate = null,
    Guid? AssigneeId = null
);

public sealed record UpdateChecklistItemRequest(
    [Required, MaxLength(300)] string Title,
    bool IsCompleted = false,
    DateTimeOffset? DueDate = null,
    Guid? AssigneeId = null
);

public sealed record CreateCommentRequest([Required, MaxLength(10000)] string BodyMarkdown);

public sealed record UpdateCommentRequest([Required, MaxLength(10000)] string BodyMarkdown);

public sealed record CardActivitiesPageDto(
    IReadOnlyList<CardActivityDto> Items,
    int TotalCount,
    int Skip,
    int Take,
    bool HasMore
);

public sealed record ArchivedCardsPageDto(
    IReadOnlyList<CardSummaryDto> Items,
    int TotalCount,
    int Skip,
    int Take,
    bool HasMore
);
