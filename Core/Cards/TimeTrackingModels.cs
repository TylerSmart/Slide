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
