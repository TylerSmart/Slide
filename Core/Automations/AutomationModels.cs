using System.ComponentModel.DataAnnotations;
using App.Core.Boards;

namespace App.Core.Automations;

public sealed record RecurringCardRuleDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string TitlePattern,
    string? DescriptionMarkdown,
    CardPriority Priority,
    Guid TargetColumnId,
    string TargetColumnTitle,
    Guid? TargetSwimlaneId,
    Guid? CardTemplateId,
    Guid? SourceCardId,
    RecurrenceFrequency Frequency,
    int IntervalDays,
    DateTimeOffset NextRunAt,
    DateTimeOffset? LastRunAt,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    int? DayOfMonth = null,
    RecurrenceMonthlyPattern MonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? MonthlyOrdinal = null,
    RecurrenceMonthlyDayType? MonthlyDayType = null,
    RecurrenceIntervalUnit IntervalUnit = RecurrenceIntervalUnit.Days,
    int IntervalValue = 1,
    int DaysOfWeek = 0
);

public sealed record CreateRecurringCardRuleRequest(
    [Required, MaxLength(120)] string Name,
    [Required, MaxLength(300)] string TitlePattern,
    [MaxLength(20000)] string? DescriptionMarkdown,
    CardPriority Priority,
    [Required] Guid TargetColumnId,
    Guid? TargetSwimlaneId = null,
    Guid? CardTemplateId = null,
    Guid? SourceCardId = null,
    RecurrenceFrequency Frequency = RecurrenceFrequency.Weekly,
    [Range(1, 3650)] int IntervalDays = 7,
    DateTimeOffset? NextRunAt = null,
    bool IsEnabled = true,
    [Range(1, 31)] int? DayOfMonth = null,
    RecurrenceMonthlyPattern MonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? MonthlyOrdinal = null,
    RecurrenceMonthlyDayType? MonthlyDayType = null,
    RecurrenceIntervalUnit IntervalUnit = RecurrenceIntervalUnit.Days,
    [Range(1, 3650)] int IntervalValue = 1,
    [Range(0, 127)] int DaysOfWeek = 0
);

public sealed record UpdateRecurringCardRuleRequest(
    [Required, MaxLength(120)] string Name,
    [Required, MaxLength(300)] string TitlePattern,
    [MaxLength(20000)] string? DescriptionMarkdown,
    CardPriority Priority,
    [Required] Guid TargetColumnId,
    Guid? TargetSwimlaneId = null,
    Guid? CardTemplateId = null,
    Guid? SourceCardId = null,
    RecurrenceFrequency Frequency = RecurrenceFrequency.Weekly,
    [Range(1, 3650)] int IntervalDays = 7,
    DateTimeOffset? NextRunAt = null,
    bool IsEnabled = true,
    [Range(1, 31)] int? DayOfMonth = null,
    RecurrenceMonthlyPattern MonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
    RecurrenceMonthlyOrdinal? MonthlyOrdinal = null,
    RecurrenceMonthlyDayType? MonthlyDayType = null,
    RecurrenceIntervalUnit IntervalUnit = RecurrenceIntervalUnit.Days,
    [Range(1, 3650)] int IntervalValue = 1,
    [Range(0, 127)] int DaysOfWeek = 0
);

public sealed record BoardAutomationRuleDto(
    Guid Id,
    Guid BoardId,
    string Name,
    bool IsEnabled,
    AutomationTriggerType TriggerType,
    Guid? TriggerColumnId,
    ColumnStage? TriggerStage,
    AutomationActionType ActionType,
    Guid? ActionColumnId,
    Guid? ActionLabelId,
    Guid? ActionUserId,
    CardPriority? ActionPriority,
    string? ActionMessage,
    int ExecutionCount,
    DateTimeOffset? LastTriggeredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CreateBoardAutomationRuleRequest(
    [Required, MaxLength(120)] string Name,
    bool IsEnabled,
    AutomationTriggerType TriggerType,
    Guid? TriggerColumnId = null,
    ColumnStage? TriggerStage = null,
    AutomationActionType ActionType = AutomationActionType.SetPriority,
    Guid? ActionColumnId = null,
    Guid? ActionLabelId = null,
    Guid? ActionUserId = null,
    CardPriority? ActionPriority = null,
    [MaxLength(500)] string? ActionMessage = null
);

public sealed record UpdateBoardAutomationRuleRequest(
    [Required, MaxLength(120)] string Name,
    bool IsEnabled,
    AutomationTriggerType TriggerType,
    Guid? TriggerColumnId = null,
    ColumnStage? TriggerStage = null,
    AutomationActionType ActionType = AutomationActionType.SetPriority,
    Guid? ActionColumnId = null,
    Guid? ActionLabelId = null,
    Guid? ActionUserId = null,
    CardPriority? ActionPriority = null,
    [MaxLength(500)] string? ActionMessage = null
);

public sealed record AutomationTriggerContext(
    Guid BoardId,
    Guid CardId,
    Guid ActorUserId,
    AutomationTriggerType TriggerType,
    Guid? TargetColumnId = null,
    ColumnStage? TargetStage = null,
    HashSet<Guid>? VisitedRuleIds = null
);

public sealed record BoardWebhookDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string Url,
    WebhookFormat Format,
    bool IsEnabled,
    bool HasSecret,
    IReadOnlyList<string> Events,
    DateTimeOffset? LastDeliveredAt,
    int? LastStatusCode,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CreateBoardWebhookRequest(
    [Required, MaxLength(120)] string Name,
    [Required, MaxLength(2048)] string Url,
    WebhookFormat Format = WebhookFormat.GenericJson,
    bool IsEnabled = true,
    [MaxLength(256)] string? Secret = null,
    IReadOnlyList<string>? Events = null
);

public sealed record UpdateBoardWebhookRequest(
    [Required, MaxLength(120)] string Name,
    [Required, MaxLength(2048)] string Url,
    WebhookFormat Format = WebhookFormat.GenericJson,
    bool IsEnabled = true,
    [MaxLength(256)] string? Secret = null,
    bool ClearSecret = false,
    IReadOnlyList<string>? Events = null
);

public sealed record WebhookDispatchPayload(
    Guid BoardId,
    string BoardTitle,
    string EventType,
    string Summary,
    DateTimeOffset OccurredAt,
    object? Data = null
);

public sealed record WebhookSendResult(bool Success, int StatusCode, string? Error = null);
