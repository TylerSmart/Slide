using App.Core.Boards;

namespace App.Core.Analytics;

public sealed record AnalyticsColumnInput(
    Guid Id,
    string Title,
    string Position,
    ColumnStage Stage,
    string? Color,
    int? WipLimit,
    bool IsArchived
);

public sealed record AnalyticsCardInput(
    Guid Id,
    Guid ColumnId,
    ColumnStage CurrentStage,
    CardPriority Priority,
    decimal? StoryPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DueDate,
    DateTimeOffset? CompletedAt,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    bool IsBlocked,
    string CardKey = "",
    string Title = "",
    string? Resolution = null,
    DateTimeOffset? ColumnEnteredAt = null,
    Guid? WorkItemTypeId = null,
    Guid? ParentCardId = null,
    IReadOnlyList<Guid>? AssigneeIds = null,
    IReadOnlyList<Guid>? LabelIds = null,
    bool IsFlagged = false
);

public sealed record BoardAnalyticsQuery(
    int WindowDays = 30,
    Guid? ProjectBoardId = null,
    Guid? WorkItemTypeId = null,
    Guid? AssigneeId = null,
    Guid? LabelId = null,
    bool ExcludeWeekends = false,
    bool WindowRelativeCfd = false
);

public sealed record AnalyticsTransitionInput(
    Guid CardId,
    CardActivityType EventType,
    ColumnStage? FromStage,
    ColumnStage? ToStage,
    DateTimeOffset OccurredAt
);

public sealed record ColumnDistributionDto(
    Guid ColumnId,
    string Title,
    ColumnStage Stage,
    string? Color,
    int CardCount,
    decimal StoryPoints,
    int? WipLimit,
    bool IsOverWip
);

public sealed record WeeklyThroughputPointDto(
    string WeekStartIso,
    int CompletedCards,
    decimal CompletedStoryPoints
);

public sealed record CfdPointDto(
    string DateIso,
    int BacklogCards,
    int ActiveCards,
    int DoneCards,
    decimal BacklogPoints,
    decimal ActivePoints,
    decimal DonePoints
);

public sealed record AgingWipItemDto(
    Guid CardId,
    string CardKey,
    string Title,
    Guid ColumnId,
    string ColumnTitle,
    double AgeInActiveHours,
    double AgeInCurrentColumnHours,
    double? Sle85Hours,
    bool ExceedsSle,
    bool IsBlocked,
    bool IsFlagged
);

public sealed record EpicBurnupItemDto(
    Guid EpicCardId,
    string CardKey,
    string Title,
    int TotalChildCards,
    int CompletedChildCards,
    decimal TotalStoryPoints,
    decimal CompletedStoryPoints,
    int CompletionPercent
);

public sealed record BoardFlowAnalyticsDto(
    Guid BoardId,
    int WindowDays,
    int ActiveCardCount,
    decimal ActiveStoryPoints,
    int CompletedInWindowCount,
    decimal CompletedInWindowPoints,
    int BlockedCardCount,
    int OverdueCardCount,
    double? AverageCycleTimeHours,
    double? MedianCycleTimeHours,
    double? AverageLeadTimeHours,
    double? MedianLeadTimeHours,
    IReadOnlyList<ColumnDistributionDto> ColumnDistribution,
    IReadOnlyList<WeeklyThroughputPointDto> WeeklyThroughput,
    IReadOnlyList<CfdPointDto> CumulativeFlow,
    double? CycleTimeSle85Hours = null,
    double? FlowEfficiencyPercent = null,
    int ExcludedNonDeliveryCount = 0,
    bool ExcludeWeekends = false,
    bool WindowRelativeCfd = false,
    string? TimeZoneId = null,
    IReadOnlyList<AgingWipItemDto>? AgingWip = null,
    IReadOnlyList<EpicBurnupItemDto>? EpicBurnup = null
);
