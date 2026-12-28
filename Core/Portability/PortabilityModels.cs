using System.ComponentModel.DataAnnotations;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Templates;

namespace App.Core.Portability;

public sealed record BackupColumnDto(
    Guid Id,
    string Title,
    string Position,
    string? Color,
    string? Icon,
    int? WipLimit,
    bool EnforceWipLimit,
    ColumnStage Stage,
    bool IsCollapsed,
    bool IsArchived
);

public sealed record BackupSwimlaneDto(
    Guid Id,
    string Title,
    string Position,
    string? Color,
    bool IsCollapsed,
    bool IsArchived
);

public sealed record BackupLabelDto(Guid Id, string Name, string Color);

public sealed record BackupCustomFieldDto(
    Guid Id,
    string Name,
    CustomFieldType FieldType,
    IReadOnlyList<string> Options,
    bool ShowOnCardFace,
    string Position
);

public sealed record BackupChecklistItemDto(
    string Title,
    bool IsCompleted,
    string Position,
    DateTimeOffset? DueDate
);

public sealed record BackupChecklistDto(
    string Title,
    string Position,
    IReadOnlyList<BackupChecklistItemDto> Items
);

public sealed record BackupCommentDto(
    string AuthorUsername,
    string BodyMarkdown,
    bool IsEdited,
    DateTimeOffset CreatedAt
);

public sealed record BackupCardCustomFieldValueDto(
    Guid CustomFieldId,
    string? TextValue,
    decimal? NumberValue,
    DateTimeOffset? DateValue,
    bool? BoolValue
);

public sealed record BackupTimeEntryDto(
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int DurationSeconds,
    string? Note,
    bool IsManual
);

public sealed record BackupWorkItemTypeDto(
    string Name,
    string? Description,
    string Color,
    string Icon,
    int HierarchyLevel,
    bool IsDefault,
    string Position,
    IReadOnlyList<string>? AllowedColumnTitles = null
);

public sealed record BackupProjectBoardColumnDto(
    string Title,
    string Position,
    int? WipLimit,
    bool EnforceWipLimit,
    bool IsCollapsed,
    IReadOnlyList<string> MappedColumnTitles
);

public sealed record BackupProjectBoardDto(
    string Name,
    string? Description,
    string Position,
    bool IsDefault,
    string? Icon = null,
    IReadOnlyList<string>? FilteredWorkItemTypeNames = null,
    IReadOnlyList<BackupProjectBoardColumnDto>? Columns = null
);

public sealed record BackupSavedViewDto(
    string Name,
    string ViewMode,
    string FilterJson,
    bool IsShared,
    bool IsDefault = false
);

public sealed record BackupAttachmentDto(
    string FileName,
    string ContentType,
    long SizeBytes,
    bool IsCover,
    string ZipEntryPath
);

public sealed record BackupCardRecurrenceDto(
    CardRecurrenceFrequency Frequency,
    int? IntervalValue = null,
    RecurrenceIntervalUnit? IntervalUnit = null,
    int? DaysOfWeekMask = null,
    int? DayOfMonth = null,
    RecurrenceMonthlyPattern? MonthlyPattern = null,
    RecurrenceMonthlyOrdinal? Ordinal = null,
    RecurrenceMonthlyDayType? DayType = null,
    CardRecurrenceMode Mode = CardRecurrenceMode.AfterCompletion,
    bool RequeueImmediately = false,
    string? TargetColumnTitle = null,
    bool ResetChecklists = true,
    int? IntervalDays = null
);

public sealed record BoardExportBinaryFileDto(string FileName, string ContentType, byte[] Content);

public sealed record BackupCardDto(
    Guid Id,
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
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<BackupChecklistDto> Checklists,
    IReadOnlyList<BackupCommentDto> Comments,
    IReadOnlyList<BackupCardCustomFieldValueDto> CustomFieldValues,
    IReadOnlyList<BackupTimeEntryDto> TimeEntries,
    string? WorkItemTypeName = null,
    string? ParentCardKey = null,
    bool IsFlagged = false,
    string? FlagNote = null,
    DateTimeOffset? FlaggedAt = null,
    string? Resolution = null,
    int? EstimatedMinutes = null,
    BackupCardRecurrenceDto? Recurrence = null,
    IReadOnlyList<string>? AssigneeUsernames = null,
    IReadOnlyList<BackupAttachmentDto>? Attachments = null
);

public sealed record BackupCardLinkDto(
    string SourceCardKey,
    string TargetCardKey,
    CardLinkType LinkType
);

public sealed record BackupCardTemplateDto(
    Guid Id,
    string Name,
    string TitlePattern,
    string? DescriptionMarkdown,
    CardPriority Priority,
    decimal? StoryPoints,
    string? CoverColor,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<CardTemplateChecklistDef> Checklists
);

public sealed record BackupRecurringRuleDto(
    string Name,
    string TitlePattern,
    string? DescriptionMarkdown,
    CardPriority Priority,
    Guid TargetColumnId,
    Guid? TargetSwimlaneId,
    Guid? CardTemplateId,
    Guid? SourceCardId,
    RecurrenceFrequency Frequency,
    int IntervalDays,
    DateTimeOffset NextRunAt,
    bool IsEnabled,
    int? DayOfMonth = null,
    RecurrenceMonthlyPattern MonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? MonthlyOrdinal = null,
    RecurrenceMonthlyDayType? MonthlyDayType = null,
    RecurrenceIntervalUnit IntervalUnit = RecurrenceIntervalUnit.Days,
    int IntervalValue = 1,
    int DaysOfWeek = 0
);

public sealed record BackupAutomationRuleDto(
    string Name,
    bool IsEnabled,
    AutomationTriggerType TriggerType,
    Guid? TriggerColumnId,
    ColumnStage? TriggerStage,
    AutomationActionType ActionType,
    Guid? ActionColumnId,
    Guid? ActionLabelId,
    CardPriority? ActionPriority,
    string? ActionMessage
);

public sealed record SlideBoardBackupDto(
    string SchemaVersion,
    DateTimeOffset ExportedAt,
    string Title,
    string? Description,
    string KeyPrefix,
    int NextCardNumber,
    string Icon,
    string AccentColor,
    BoardBackgroundType BackgroundType,
    string? BackgroundValue,
    CardDensity DefaultCardDensity,
    IReadOnlyList<BackupColumnDto> Columns,
    IReadOnlyList<BackupSwimlaneDto> Swimlanes,
    IReadOnlyList<BackupLabelDto> Labels,
    IReadOnlyList<BackupCustomFieldDto> CustomFields,
    IReadOnlyList<BackupCardDto> Cards,
    IReadOnlyList<BackupCardLinkDto> Links,
    IReadOnlyList<BackupCardTemplateDto> CardTemplates,
    IReadOnlyList<BackupRecurringRuleDto> RecurringRules,
    IReadOnlyList<BackupAutomationRuleDto> AutomationRules,
    string? TimeZoneId = null,
    BoardFeatureSettingsDto? FeatureSettings = null,
    IReadOnlyList<BackupWorkItemTypeDto>? WorkItemTypes = null,
    IReadOnlyList<BackupProjectBoardDto>? ProjectBoards = null,
    IReadOnlyList<BackupSavedViewDto>? SavedViews = null
);

public sealed record ImportBoardJsonRequest(
    [Required] SlideBoardBackupDto Backup,
    [MaxLength(160)] string? TitleOverride = null,
    [MaxLength(10)] string? KeyPrefixOverride = null,
    Guid? FolderId = null
);

public sealed record CsvColumnMapping(
    [Required] string TitleColumn,
    string? DescriptionColumn = null,
    string? ColumnNameColumn = null,
    string? PriorityColumn = null,
    string? DueDateColumn = null,
    string? StartDateColumn = null,
    string? StoryPointsColumn = null,
    string? LabelsColumn = null
);

public sealed record ImportBoardCsvRequest(
    [Required] string CsvContent,
    [Required] CsvColumnMapping Mapping,
    Guid? DefaultColumnId = null,
    bool CreateMissingColumns = true,
    bool CreateMissingLabels = true
);

public sealed record CsvImportResultDto(
    int ImportedCardCount,
    int CreatedColumnCount,
    int CreatedLabelCount,
    int SkippedRowCount,
    IReadOnlyList<string> Warnings
);

public sealed record BoardExportFileDto(string FileName, string ContentType, string Content);
