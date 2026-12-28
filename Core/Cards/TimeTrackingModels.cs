using System.ComponentModel.DataAnnotations;

namespace App.Core.Cards;

public sealed record CardTimeEntryDto(
    Guid Id,
    Guid BoardId,
    Guid CardId,
    Guid UserId,
    string Username,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int DurationSeconds,
    string? Note,
    bool IsManual,
    DateTimeOffset CreatedAt
);

public sealed record ActiveTimerDto(
    Guid EntryId,
    Guid BoardId,
    string BoardTitle,
    Guid CardId,
    string CardKey,
    string CardTitle,
    DateTimeOffset StartedAt,
    string? Note
);

public sealed record StartTimerRequest([MaxLength(500)] string? Note = null);

public sealed record CreateManualTimeEntryRequest(
    [Range(1, 604800)] int DurationSeconds,
    DateTimeOffset? StartedAt = null,
    [MaxLength(500)] string? Note = null
);

public sealed record UpdateTimeEntryRequest(
    [Range(1, 604800)] int? DurationSeconds = null,
    DateTimeOffset? StartedAt = null,
    DateTimeOffset? EndedAt = null,
    [MaxLength(500)] string? Note = null,
    bool UpdateNote = false
);

public sealed record UserTimeTotalDto(
    Guid UserId,
    string Username,
    int TotalSeconds,
    int EntryCount
);

public sealed record WorkTypeTimeTotalDto(
    string WorkItemTypeName,
    string Color,
    int TotalSeconds,
    int CardCount
);

public sealed record CardTimeSummaryDto(
    Guid CardId,
    string CardKey,
    string Title,
    int TotalSeconds,
    int? EstimatedMinutes
);

public sealed record BoardTimeSummaryDto(
    Guid BoardId,
    int TotalTrackedSeconds,
    int TotalEstimatedMinutes,
    IReadOnlyList<UserTimeTotalDto> ByUser,
    IReadOnlyList<WorkTypeTimeTotalDto> ByWorkType,
    IReadOnlyList<CardTimeSummaryDto> TopCards
);
