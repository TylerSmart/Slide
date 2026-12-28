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

public sealed record AutomationConditionDto(
    [Required, MaxLength(64)] string Field,
    [Required, MaxLength(32)] string Operator,
    [MaxLength(500)] string? Value = null
);

public sealed record AutomationActionSpecDto(
    AutomationActionType ActionType,
    Guid? ActionColumnId = null,
    Guid? ActionLabelId = null,
    Guid? ActionUserId = null,
    CardPriority? ActionPriority = null,
    [MaxLength(500)] string? ActionMessage = null,
    int? ActionDueDateOffsetDays = null,
    bool? ActionFlagValue = null,
    Guid? ActionCustomFieldId = null,
    [MaxLength(1000)] string? ActionCustomFieldValue = null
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
    DateTimeOffset ModifiedAt,
    int? TriggerStaleHours = null,
    Guid? TriggerLabelId = null,
    IReadOnlyList<AutomationConditionDto>? Conditions = null,
    IReadOnlyList<AutomationActionSpecDto>? Actions = null
);

public sealed record BoardAutomationExecutionDto(
    Guid Id,
    Guid BoardId,
    Guid RuleId,
    string RuleName,
    Guid? CardId,
    string? CardKey,
    string TriggerType,
    string Summary,
    bool Succeeded,
    string? ErrorMessage,
    DateTimeOffset ExecutedAt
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
    [MaxLength(500)] string? ActionMessage = null,
    [Range(1, 8760)] int? TriggerStaleHours = null,
    Guid? TriggerLabelId = null,
    IReadOnlyList<AutomationConditionDto>? Conditions = null,
    IReadOnlyList<AutomationActionSpecDto>? Actions = null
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
    [MaxLength(500)] string? ActionMessage = null,
    [Range(1, 8760)] int? TriggerStaleHours = null,
    Guid? TriggerLabelId = null,
    IReadOnlyList<AutomationConditionDto>? Conditions = null,
    IReadOnlyList<AutomationActionSpecDto>? Actions = null
);

public sealed record AutomationTriggerContext(
    Guid BoardId,
    Guid CardId,
    Guid ActorUserId,
    AutomationTriggerType TriggerType,
    Guid? TargetColumnId = null,
    ColumnStage? TargetStage = null,
    HashSet<Guid>? VisitedRuleIds = null,
    Guid? LabelId = null,
    bool? IsFlagged = null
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

public sealed record BoardWebhookDeliveryDto(
    Guid Id,
    Guid BoardId,
    Guid WebhookId,
    string WebhookName,
    string EventType,
    WebhookDeliveryStatus Status,
    int AttemptCount,
    DateTimeOffset NextAttemptAt,
    int? LastStatusCode,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt
);

public sealed record BoardInboundWebhookDto(
    Guid Id,
    Guid BoardId,
    string Name,
    InboundWebhookProvider Provider,
    Guid TargetColumnId,
    string TargetColumnTitle,
    Guid? DefaultWorkItemTypeId,
    bool HasSecret,
    bool IsEnabled,
    DateTimeOffset? LastReceivedAt,
    DateTimeOffset CreatedAt
);

public sealed record CreatedBoardInboundWebhookDto(
    BoardInboundWebhookDto Webhook,
    string PlaintextToken,
    string EndpointPath
);

public sealed record CreateBoardInboundWebhookRequest(
    [Required, MaxLength(120)] string Name,
    [Required] Guid TargetColumnId,
    InboundWebhookProvider Provider = InboundWebhookProvider.Generic,
    Guid? DefaultWorkItemTypeId = null,
    [MaxLength(256)] string? Secret = null,
    bool IsEnabled = true
);

public sealed record InboundWebhookResultDto(
    bool Accepted,
    Guid? CardId,
    string? CardKey,
    string? Message
);
