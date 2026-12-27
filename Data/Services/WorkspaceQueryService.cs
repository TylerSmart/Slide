using App.Core.Boards;
using App.Core.Cards;
using App.Core.Workspace;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class WorkspaceQueryService(
    AppDbContext dbContext,
    ITimeTrackingService timeTrackingService
) : IWorkspaceQueryService
{
    public async Task<GlobalSearchResultDto> SearchAsync(
        Guid userId,
        string? query,
        Guid? boardId = null,
        int limit = 30,
        CancellationToken cancellationToken = default
    )
    {
        var clampedLimit = Math.Clamp(limit, 1, 100);

        if (boardId.HasValue)
        {
            await KanbanAccessHelper.RequireBoardAccessAsync(
                dbContext,
                userId,
                boardId.Value,
                BoardRole.Viewer,
                asNoTracking: true,
                cancellationToken
            );
        }

        var memberships = await dbContext
            .BoardMembers.AsNoTracking()
            .Include(m => m.Board)
            .Where(m =>
                m.UserId == userId
                && !m.Board.IsArchived
                && (!boardId.HasValue || m.BoardId == boardId.Value)
            )
            .ToListAsync(cancellationToken);

        var accessibleBoards = memberships
            .Select(m => new { m.Board, m.IsFavorite })
            .OrderByDescending(x => x.IsFavorite)
            .ThenByDescending(x => x.Board.ModifiedAt)
            .ToList();

        var term = query?.Trim();
        if (string.IsNullOrWhiteSpace(term))
        {
            var initialBoards = accessibleBoards
                .Take(8)
                .Select(x => new SearchBoardHitDto(
                    x.Board.Id,
                    x.Board.Title,
                    x.Board.KeyPrefix,
                    x.Board.Icon,
                    x.Board.AccentColor,
                    x.Board.Description
                ))
                .ToList();

            return new GlobalSearchResultDto(initialBoards, []);
        }

        var matchingBoards = accessibleBoards
            .Where(x =>
                ContainsIgnoreCase(x.Board.Title, term)
                || ContainsIgnoreCase(x.Board.KeyPrefix, term)
                || ContainsIgnoreCase(x.Board.Description, term)
            )
            .Take(8)
            .Select(x => new SearchBoardHitDto(
                x.Board.Id,
                x.Board.Title,
                x.Board.KeyPrefix,
                x.Board.Icon,
                x.Board.AccentColor,
                x.Board.Description
            ))
            .ToList();

        var accessibleBoardIds = accessibleBoards.Select(x => x.Board.Id).ToHashSet();
        if (accessibleBoardIds.Count == 0)
        {
            return new GlobalSearchResultDto(matchingBoards, []);
        }

        var cards = await dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Include(c => c.Comments)
            .Include(c => c.CustomFieldValues)
            .Where(c =>
                accessibleBoardIds.Contains(c.BoardId) && !c.IsArchived && !c.Column.IsArchived
            )
            .ToListAsync(cancellationToken);

        var cardHits = new List<(int Rank, DateTimeOffset ModifiedAt, SearchCardHitDto Hit)>();

        foreach (var card in cards)
        {
            var match = FindBestCardMatch(card, term);
            if (match is null)
            {
                continue;
            }

            cardHits.Add(
                (
                    match.Value.Rank,
                    card.ModifiedAt,
                    new SearchCardHitDto(
                        card.Id,
                        card.BoardId,
                        card.Board.Title,
                        card.Board.AccentColor,
                        card.CardKey,
                        card.Title,
                        card.Column.Title,
                        card.Priority,
                        card.DueDate,
                        match.Value.Reason,
                        match.Value.Snippet
                    )
                )
            );
        }

        var orderedCards = cardHits
            .OrderBy(x => x.Rank)
            .ThenByDescending(x => x.ModifiedAt)
            .Take(clampedLimit)
            .Select(x => x.Hit)
            .ToList();

        return new GlobalSearchResultDto(matchingBoards, orderedCards);
    }

    public async Task<MyFocusResponseDto> GetMyFocusAsync(
        Guid userId,
        int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    )
    {
        var localToday = CardDueDateHelper.ResolveLocalToday(
            DateTimeOffset.UtcNow,
            timezoneOffsetMinutes
        );
        var upcomingEndDay = localToday.AddDays(7);

        var activeTimer = await timeTrackingService.GetActiveTimerAsync(userId, cancellationToken);

        var memberships = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m => m.UserId == userId && !m.Board.IsArchived)
            .Select(m => new { m.BoardId, m.Board.FeatureSettingsJson })
            .ToListAsync(cancellationToken);

        var boardIds = memberships.Select(m => m.BoardId).Distinct().ToHashSet();
        if (boardIds.Count == 0)
        {
            return new MyFocusResponseDto([], [], [], [], activeTimer);
        }

        var boardFeaturesById = memberships
            .GroupBy(m => m.BoardId)
            .ToDictionary(
                g => g.Key,
                g => BoardFeatureSettingsSerializer.Deserialize(g.First().FeatureSettingsJson)
            );

        var includeUnassignedBoardIds = boardFeaturesById
            .Where(kv => kv.Value.IncludeUnassignedInFocus)
            .Select(kv => kv.Key)
            .ToHashSet();

        var doneColumns = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c =>
                boardIds.Contains(c.BoardId) && !c.IsArchived && c.Stage == ColumnStage.Done
            )
            .Select(c => new
            {
                c.BoardId,
                c.Id,
                c.Position,
            })
            .ToListAsync(cancellationToken);

        var doneColumnByBoard = doneColumns
            .GroupBy(c => c.BoardId)
            .ToDictionary(
                g => g.Key,
                g => (Guid?)g.OrderBy(c => c.Position, StringComparer.Ordinal).First().Id
            );

        var candidateCards = await dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Board)
                .ThenInclude(b => b.Members)
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Include(c => c.TimeEntries)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .Where(c =>
                boardIds.Contains(c.BoardId)
                && !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
                && (
                    c.Assignees.Any(a => a.UserId == userId)
                    || c.Board.Members.Count == 1
                    || (includeUnassignedBoardIds.Contains(c.BoardId) && !c.Assignees.Any())
                )
            )
            .ToListAsync(cancellationToken);

        var overdue = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();
        var dueToday = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();
        var upcoming = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();
        var inProgressAndOther = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();

        foreach (var card in candidateCards)
        {
            var (isBlocked, _) = KanbanAccessHelper.ComputeBlockedMetrics(card);
            var totalTracked = KanbanAccessHelper.ComputeTotalTrackedSeconds(card);
            var hasRunningTimer = activeTimer is not null && activeTimer.CardId == card.Id;
            doneColumnByBoard.TryGetValue(card.BoardId, out var doneColumnId);

            var item = new FocusCardItemDto(
                card.Id,
                card.BoardId,
                card.Board.Title,
                card.Board.AccentColor,
                card.CardKey,
                card.Title,
                card.ColumnId,
                card.Column.Title,
                card.Column.Stage,
                doneColumnId,
                card.Priority,
                card.StartDate,
                card.DueDate,
                card.StoryPoints,
                isBlocked,
                totalTracked,
                hasRunningTimer,
                TimeTrackingEnabled: boardFeaturesById.GetValueOrDefault(card.BoardId)?.TimeTracking
                    ?? true
            );

            if (card.DueDate.HasValue)
            {
                var dueDay = DateOnly.FromDateTime(card.DueDate.Value.UtcDateTime);
                if (dueDay < localToday)
                {
                    overdue.Add((card.ModifiedAt, item));
                }
                else if (dueDay == localToday)
                {
                    dueToday.Add((card.ModifiedAt, item));
                }
                else if (dueDay <= upcomingEndDay)
                {
                    upcoming.Add((card.ModifiedAt, item));
                }
                else
                {
                    inProgressAndOther.Add((card.ModifiedAt, item));
                }
            }
            else
            {
                inProgressAndOther.Add((card.ModifiedAt, item));
            }
        }

        return new MyFocusResponseDto(
            SortBucket(overdue),
            SortBucket(dueToday),
            SortBucket(upcoming),
            SortBucket(inProgressAndOther),
            activeTimer
        );
    }

    private static IReadOnlyList<FocusCardItemDto> SortBucket(
        List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)> items
    ) =>
        items
            .OrderBy(x => x.Item.DueDate is null)
            .ThenBy(x => x.Item.DueDate)
            .ThenByDescending(x => x.Item.Priority)
            .ThenByDescending(x => x.ModifiedAt)
            .Select(x => x.Item)
            .ToList();

    private static (int Rank, string Reason, string? Snippet)? FindBestCardMatch(
        Card card,
        string term
    )
    {
        if (string.Equals(card.CardKey, term, StringComparison.OrdinalIgnoreCase))
        {
            return (0, "Card Key", card.CardKey);
        }

        if (ContainsIgnoreCase(card.CardKey, term))
        {
            return (1, "Card Key", card.CardKey);
        }

        if (ContainsIgnoreCase(card.Title, term))
        {
            return (2, "Title", card.Title);
        }

        if (ContainsIgnoreCase(card.DescriptionMarkdown, term))
        {
            return (3, "Description", BuildSnippet(card.DescriptionMarkdown!, term));
        }

        foreach (var cfValue in card.CustomFieldValues)
        {
            if (ContainsIgnoreCase(cfValue.TextValue, term))
            {
                return (4, "Custom Field", BuildSnippet(cfValue.TextValue!, term));
            }
        }

        foreach (var checklist in card.Checklists)
        {
            foreach (var item in checklist.Items)
            {
                if (ContainsIgnoreCase(item.Title, term))
                {
                    return (5, "Checklist Item", BuildSnippet(item.Title, term));
                }
            }
        }

        foreach (var comment in card.Comments)
        {
            if (ContainsIgnoreCase(comment.BodyMarkdown, term))
            {
                return (6, "Comment", BuildSnippet(comment.BodyMarkdown, term));
            }
        }

        return null;
    }

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string BuildSnippet(string source, string term)
    {
        var singleLine = source.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (singleLine.Length <= 110)
        {
            return singleLine;
        }

        var index = singleLine.IndexOf(term, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return singleLine[..107] + "...";
        }

        var start = Math.Max(0, index - 35);
        var length = Math.Min(110, singleLine.Length - start);
        var excerpt = singleLine.Substring(start, length).Trim();
        if (start > 0)
        {
            excerpt = "..." + excerpt;
        }

        if (start + length < singleLine.Length)
        {
            excerpt += "...";
        }

        return excerpt;
    }
}
