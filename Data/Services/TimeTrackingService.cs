using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class TimeTrackingService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier
) : ITimeTrackingService
{
    public async Task<ActiveTimerDto?> GetActiveTimerAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var active = await dbContext
            .CardTimeEntries.AsNoTracking()
            .Include(t => t.Board)
            .Include(t => t.Card)
            .Where(t =>
                t.UserId == userId
                && t.EndedAt == null
                && !t.Board.IsArchived
                && !t.Card.IsArchived
                && dbContext.BoardMembers.Any(m => m.BoardId == t.BoardId && m.UserId == userId)
            )
            .OrderByDescending(t => t.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return active is null
            ? null
            : new ActiveTimerDto(
                active.Id,
                active.BoardId,
                active.Board.Title,
                active.CardId,
                active.Card.CardKey,
                active.Card.Title,
                active.StartedAt,
                active.Note
            );
    }

    public async Task<CardTimeEntryDto> StartTimerAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        StartTimerRequest? request = null,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext.Cards.FirstOrDefaultAsync(
                c => c.Id == cardId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (card.IsArchived)
        {
            throw new DomainValidationException(
                "Restore an archived card before starting a timer on it.",
                "Card is archived"
            );
        }

        var now = DateTimeOffset.UtcNow;

        // Enforce single-active-timer-per-user across all boards atomically.
        var runningEntries = await dbContext
            .CardTimeEntries.Include(t => t.Card)
            .Where(t => t.UserId == userId && t.EndedAt == null)
            .ToListAsync(cancellationToken);

        var affectedOtherBoards = new HashSet<Guid>();
        foreach (var running in runningEntries)
        {
            var elapsed = Math.Max(1, (int)Math.Round((now - running.StartedAt).TotalSeconds));
            running.EndedAt = now;
            running.DurationSeconds = elapsed;

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = running.BoardId,
                    CardId = running.CardId,
                    ActorUserId = userId,
                    EventType = CardActivityType.TimeLogged,
                    Summary =
                        $"Tracked {FormatDuration(elapsed)} on {running.Card?.CardKey ?? "card"}",
                    OccurredAt = now,
                }
            );

            if (running.BoardId != boardId)
            {
                affectedOtherBoards.Add(running.BoardId);
            }
        }

        var entry = new CardTimeEntry
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            CardId = cardId,
            UserId = userId,
            StartedAt = now,
            EndedAt = null,
            DurationSeconds = 0,
            Note = string.IsNullOrWhiteSpace(request?.Note) ? null : request.Note.Trim(),
            IsManual = false,
        };

        dbContext.CardTimeEntries.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);

        var username =
            await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Unknown";

        foreach (var otherBoardId in affectedOtherBoards)
        {
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                otherBoardId,
                BoardRealtimeEvents.CardUpdated,
                null,
                userId,
                includePublicShare: true,
                detail: "Timer switched",
                cancellationToken
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        return MapEntry(entry, username, now);
    }

    public async Task<CardTimeEntryDto> StopTimerAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken = default
    )
    {
        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var entry =
            await dbContext
                .CardTimeEntries.Include(t => t.Card)
                .Include(t => t.User)
                .FirstOrDefaultAsync(
                    t => t.Id == entryId && t.BoardId == boardId && t.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Time entry '{entryId}' was not found.");

        if (entry.UserId != userId && membership.Role != BoardRole.Owner)
        {
            throw new ForbiddenException(
                "Only the timer owner or a board owner can stop this timer."
            );
        }

        if (entry.EndedAt.HasValue)
        {
            throw new DomainValidationException(
                "This timer has already been stopped.",
                "Timer already stopped"
            );
        }

        var now = DateTimeOffset.UtcNow;
        var duration = Math.Max(1, (int)Math.Round((now - entry.StartedAt).TotalSeconds));
        entry.EndedAt = now;
        entry.DurationSeconds = duration;

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.TimeLogged,
                Summary = $"Tracked {FormatDuration(duration)} on {entry.Card.CardKey}",
                OccurredAt = now,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: entry.Card.CardKey,
            cancellationToken
        );

        return MapEntry(entry, entry.User?.Username ?? "Unknown", now);
    }

    public async Task<CardTimeEntryDto> LogManualTimeAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateManualTimeEntryRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.DurationSeconds is < 1 or > 604800)
        {
            throw new DomainValidationException(
                "Manual duration must be between 1 second and 7 days.",
                "Invalid duration"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext.Cards.FirstOrDefaultAsync(
                c => c.Id == cardId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var now = DateTimeOffset.UtcNow;
        var startedAt = request.StartedAt ?? now.AddSeconds(-request.DurationSeconds);
        var endedAt = startedAt.AddSeconds(request.DurationSeconds);

        var entry = new CardTimeEntry
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            CardId = cardId,
            UserId = userId,
            StartedAt = startedAt,
            EndedAt = endedAt,
            DurationSeconds = request.DurationSeconds,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            IsManual = true,
        };

        dbContext.CardTimeEntries.Add(entry);
        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.TimeLogged,
                Summary = $"Logged {FormatDuration(request.DurationSeconds)} on {card.CardKey}",
                OccurredAt = now,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        var username =
            await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Unknown";

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        return MapEntry(entry, username, now);
    }

    public async Task DeleteTimeEntryAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken = default
    )
    {
        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var entry =
            await dbContext
                .CardTimeEntries.Include(t => t.Card)
                .FirstOrDefaultAsync(
                    t => t.Id == entryId && t.BoardId == boardId && t.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Time entry '{entryId}' was not found.");

        var canDelete =
            membership.Role == BoardRole.Owner
            || (entry.UserId == userId && membership.Role <= BoardRole.Editor);

        if (!canDelete)
        {
            throw new ForbiddenException("You do not have permission to delete this time entry.");
        }

        var cardKey = entry.Card.CardKey;
        dbContext.CardTimeEntries.Remove(entry);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: cardKey,
            cancellationToken
        );
    }

    private static CardTimeEntryDto MapEntry(
        CardTimeEntry entry,
        string username,
        DateTimeOffset now
    ) =>
        new(
            entry.Id,
            entry.BoardId,
            entry.CardId,
            entry.UserId,
            username,
            entry.StartedAt,
            entry.EndedAt,
            entry.EndedAt.HasValue
                ? Math.Max(0, entry.DurationSeconds)
                : Math.Max(0, (int)Math.Round((now - entry.StartedAt).TotalSeconds)),
            entry.Note,
            entry.IsManual,
            entry.CreatedAt
        );

    private static string FormatDuration(int totalSeconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
        if (span.TotalHours >= 1)
        {
            return $"{(int)span.TotalHours}h {span.Minutes}m";
        }

        if (span.TotalMinutes >= 1)
        {
            return $"{span.Minutes}m {span.Seconds}s";
        }

        return $"{span.Seconds}s";
    }
}
