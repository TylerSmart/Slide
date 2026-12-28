using System.ComponentModel.DataAnnotations;
using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.Workspace;

public sealed record SearchBoardHitDto(
    Guid Id,
    string Title,
    string KeyPrefix,
    string Icon,
    string AccentColor,
    string? Description
);

public sealed record SearchCardHitDto(
    Guid CardId,
    Guid BoardId,
    string BoardTitle,
    string BoardAccentColor,
    string CardKey,
    string Title,
    string ColumnTitle,
    CardPriority Priority,
    DateTimeOffset? DueDate,
    string MatchReason,
    string? MatchSnippet
);

public sealed record SearchCardsFilter(
    CardPriority? Priority = null,
    Guid? AssigneeId = null,
    Guid? LabelId = null,
    ColumnStage? Stage = null,
    bool? IsOverdue = null,
    bool? IsFlagged = null,
    Guid? WorkItemTypeId = null
);

public sealed record GlobalSearchResultDto(
    IReadOnlyList<SearchBoardHitDto> Boards,
    IReadOnlyList<SearchCardHitDto> Cards,
    int TotalCardCount = 0,
    bool HasMore = false
);

public sealed record FocusCardItemDto(
    Guid CardId,
    Guid BoardId,
    string BoardTitle,
    string BoardAccentColor,
    string CardKey,
    string Title,
    Guid ColumnId,
    string ColumnTitle,
    ColumnStage ColumnStage,
    Guid? DoneColumnId,
    CardPriority Priority,
    DateTimeOffset? StartDate,
    DateTimeOffset? DueDate,
    decimal? StoryPoints,
    bool IsBlocked,
    int TotalTrackedSeconds,
    bool HasRunningTimer,
    bool TimeTrackingEnabled = true,
    bool IsPinnedForToday = false,
    int? PinSortOrder = null,
    int? EstimatedMinutes = null,
    bool WarnOnCompleteBlocked = true,
    IReadOnlyList<BoardLabelDto>? Labels = null
);

public sealed record MyFocusResponseDto(
    IReadOnlyList<FocusCardItemDto> Overdue,
    IReadOnlyList<FocusCardItemDto> DueToday,
    IReadOnlyList<FocusCardItemDto> Upcoming,
    IReadOnlyList<FocusCardItemDto> InProgressAndOther,
    ActiveTimerDto? ActiveTimer,
    IReadOnlyList<FocusCardItemDto>? TodayPlan = null,
    IReadOnlyList<FocusCardItemDto>? InProgress = null,
    IReadOnlyList<FocusCardItemDto>? Backlog = null
);

public sealed record PinFocusCardRequest([Required] Guid CardId, int TzOffsetMinutes = 0);

public sealed record ReorderFocusPinsRequest(
    [Required] IReadOnlyList<Guid> OrderedCardIds,
    int TzOffsetMinutes = 0
);
