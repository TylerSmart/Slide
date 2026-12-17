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
    bool IsBlocked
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
    IReadOnlyList<CfdPointDto> CumulativeFlow
);
