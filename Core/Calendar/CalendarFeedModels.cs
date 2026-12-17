using App.Core.Boards;

namespace App.Core.Calendar;

public sealed record CalendarFeedTokenDto(
    bool HasToken,
    bool IsActive,
    string? Token,
    string? FeedPath,
    DateTimeOffset? UpdatedAt
);

public sealed record CalendarFeedCardItem(
    Guid CardId,
    Guid BoardId,
    string BoardTitle,
    string CardKey,
    string Title,
    string ColumnTitle,
    ColumnStage Stage,
    CardPriority Priority,
    DateTimeOffset? StartDate,
    DateTimeOffset DueDate,
    DateTimeOffset? CompletedAt,
    DateTimeOffset ModifiedAt
);
