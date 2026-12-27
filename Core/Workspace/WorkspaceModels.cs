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

public sealed record GlobalSearchResultDto(
    IReadOnlyList<SearchBoardHitDto> Boards,
    IReadOnlyList<SearchCardHitDto> Cards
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
    bool TimeTrackingEnabled = true
);

public sealed record MyFocusResponseDto(
    IReadOnlyList<FocusCardItemDto> Overdue,
    IReadOnlyList<FocusCardItemDto> DueToday,
    IReadOnlyList<FocusCardItemDto> Upcoming,
    IReadOnlyList<FocusCardItemDto> InProgressAndOther,
    ActiveTimerDto? ActiveTimer
);
