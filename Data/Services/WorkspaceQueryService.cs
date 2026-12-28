using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Workspace;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class WorkspaceQueryService(
    AppDbContext dbContext,
    ITimeTrackingService timeTrackingService
) : IWorkspaceQueryService
{
    public Task<GlobalSearchResultDto> SearchAsync(
        Guid userId,
        string? query,
        Guid? boardId = null,
        int limit = 30,
        CancellationToken cancellationToken = default
    ) => SearchAsync(userId, query, boardId, filter: null, skip: 0, limit, cancellationToken);

    public async Task<GlobalSearchResultDto> SearchAsync(
        Guid userId,
        string? query,
        Guid? boardId,
        SearchCardsFilter? filter,
        int skip = 0,
        int limit = 30,
        CancellationToken cancellationToken = default
    )
    {
        var clampedLimit = Math.Clamp(limit, 1, 100);
        var normalizedSkip = Math.Max(0, skip);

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

        var accessibleBoards = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m =>
                m.UserId == userId
                && !m.Board.IsArchived
                && (!boardId.HasValue || m.BoardId == boardId.Value)
            )
            .Select(m => new
            {
                m.Board.Id,
                m.Board.Title,
                m.Board.KeyPrefix,
                m.Board.Icon,
                m.Board.AccentColor,
                m.Board.Description,
                m.Board.ModifiedAt,
                m.IsFavorite,
            })
            .OrderByDescending(x => x.IsFavorite)
            .ThenByDescending(x => x.ModifiedAt)
            .ToListAsync(cancellationToken);

        var term = query?.Trim();
        var hasTerm = !string.IsNullOrWhiteSpace(term);
        var hasFacets =
            filter is not null
            && (
                filter.Priority.HasValue
                || filter.AssigneeId.HasValue
                || filter.LabelId.HasValue
                || filter.Stage.HasValue
                || filter.IsOverdue.HasValue
                || filter.IsFlagged.HasValue
                || filter.WorkItemTypeId.HasValue
            );

        if (!hasTerm && !hasFacets)
        {
            var initialBoards = accessibleBoards
                .Take(8)
                .Select(x => new SearchBoardHitDto(
                    x.Id,
                    x.Title,
                    x.KeyPrefix,
                    x.Icon,
                    x.AccentColor,
                    x.Description
                ))
                .ToList();

            return new GlobalSearchResultDto(initialBoards, [], 0, false);
        }

        var matchingBoards = hasTerm
            ? accessibleBoards
                .Where(x =>
                    ContainsIgnoreCase(x.Title, term!)
                    || ContainsIgnoreCase(x.KeyPrefix, term!)
                    || ContainsIgnoreCase(x.Description, term!)
                )
                .Take(8)
                .Select(x => new SearchBoardHitDto(
                    x.Id,
                    x.Title,
                    x.KeyPrefix,
                    x.Icon,
                    x.AccentColor,
                    x.Description
                ))
                .ToList()
            : accessibleBoards
                .Take(8)
                .Select(x => new SearchBoardHitDto(
                    x.Id,
                    x.Title,
                    x.KeyPrefix,
                    x.Icon,
                    x.AccentColor,
                    x.Description
                ))
                .ToList();

        var accessibleBoardIds = accessibleBoards.Select(x => x.Id).ToHashSet();
        if (accessibleBoardIds.Count == 0)
        {
            return new GlobalSearchResultDto(matchingBoards, [], 0, false);
        }

        var cardsQuery = dbContext
            .Cards.AsNoTracking()
            .Where(c =>
                accessibleBoardIds.Contains(c.BoardId) && !c.IsArchived && !c.Column.IsArchived
            );

        if (filter is not null)
        {
            if (filter.Priority.HasValue)
            {
                cardsQuery = cardsQuery.Where(c => c.Priority == filter.Priority.Value);
            }
            if (filter.AssigneeId.HasValue)
            {
                var aid = filter.AssigneeId.Value;
                cardsQuery = cardsQuery.Where(c => c.Assignees.Any(a => a.UserId == aid));
            }
            if (filter.LabelId.HasValue)
            {
                var lid = filter.LabelId.Value;
                cardsQuery = cardsQuery.Where(c => c.Labels.Any(l => l.LabelId == lid));
            }
            if (filter.Stage.HasValue)
            {
                var stage = filter.Stage.Value;
                cardsQuery = cardsQuery.Where(c => c.Column.Stage == stage);
            }
            if (filter.IsFlagged.HasValue)
            {
                var flagged = filter.IsFlagged.Value;
                cardsQuery = cardsQuery.Where(c => c.IsFlagged == flagged);
            }
            if (filter.WorkItemTypeId.HasValue)
            {
                var witId = filter.WorkItemTypeId.Value;
                cardsQuery = cardsQuery.Where(c => c.WorkItemTypeId == witId);
            }
            if (filter.IsOverdue.HasValue)
            {
                var todayUtcStart = new DateTimeOffset(
                    DateTimeOffset.UtcNow.UtcDateTime.Date,
                    TimeSpan.Zero
                );
                if (filter.IsOverdue.Value)
                {
                    cardsQuery = cardsQuery.Where(c =>
                        c.Column.Stage != ColumnStage.Done
                        && c.DueDate != null
                        && c.DueDate < todayUtcStart
                    );
                }
                else
                {
                    cardsQuery = cardsQuery.Where(c =>
                        c.Column.Stage == ColumnStage.Done
                        || c.DueDate == null
                        || c.DueDate >= todayUtcStart
                    );
                }
            }
        }

        string? likePattern = null;
        string? upperTerm = null;
        if (hasTerm)
        {
            upperTerm = term!.ToUpperInvariant();
            likePattern = $"%{EscapeLikePattern(term)}%";
            cardsQuery = cardsQuery.Where(c =>
                EF.Functions.Like(c.CardKey, likePattern)
                || EF.Functions.Like(c.Title, likePattern)
                || (
                    c.DescriptionMarkdown != null
                    && EF.Functions.Like(c.DescriptionMarkdown, likePattern)
                )
                || c.CustomFieldValues.Any(v =>
                    v.TextValue != null && EF.Functions.Like(v.TextValue, likePattern)
                )
                || c.Checklists.Any(cl =>
                    cl.Items.Any(i => EF.Functions.Like(i.Title, likePattern))
                )
                || c.Comments.Any(cm => EF.Functions.Like(cm.BodyMarkdown, likePattern))
            );
        }

        var totalCardCount = await cardsQuery.CountAsync(cancellationToken);
        if (totalCardCount == 0 || normalizedSkip >= totalCardCount)
        {
            return new GlobalSearchResultDto(matchingBoards, [], totalCardCount, false);
        }

        IOrderedQueryable<Card> orderedQuery = hasTerm
            ? cardsQuery
                .OrderByDescending(c => c.CardKey == upperTerm!)
                .ThenByDescending(c => EF.Functions.Like(c.Title, likePattern!))
                .ThenByDescending(c => c.ModifiedAt)
            : cardsQuery.OrderByDescending(c => c.ModifiedAt);

        var pageRows = await orderedQuery
            .Skip(normalizedSkip)
            .Take(clampedLimit)
            .Select(c => new ProjectedSearchCard(
                c.Id,
                c.BoardId,
                c.Board.Title,
                c.Board.AccentColor,
                c.CardKey,
                c.Title,
                c.Column.Title,
                c.Priority,
                c.DueDate,
                c.ModifiedAt,
                c.DescriptionMarkdown,
                c.CustomFieldValues.Where(v => v.TextValue != null)
                    .Select(v => v.TextValue!)
                    .ToList(),
                c.Checklists.SelectMany(cl => cl.Items.Select(i => i.Title)).ToList(),
                c.Comments.Select(cm => cm.BodyMarkdown).ToList()
            ))
            .ToListAsync(cancellationToken);

        var cardHits = new List<SearchCardHitDto>(pageRows.Count);
        foreach (var row in pageRows)
        {
            var match = hasTerm
                ? FindBestProjectedMatch(row, term!)
                : (0, "Filtered", (string?)null);
            if (match is null)
            {
                continue;
            }

            cardHits.Add(
                new SearchCardHitDto(
                    row.CardId,
                    row.BoardId,
                    row.BoardTitle,
                    row.BoardAccentColor,
                    row.CardKey,
                    row.Title,
                    row.ColumnTitle,
                    row.Priority,
                    row.DueDate,
                    match.Value.Reason,
                    match.Value.Snippet
                )
            );
        }

        var hasMore = normalizedSkip + pageRows.Count < totalCardCount;
        return new GlobalSearchResultDto(matchingBoards, cardHits, totalCardCount, hasMore);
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
            return new MyFocusResponseDto([], [], [], [], activeTimer, [], [], []);
        }

        var todayPinsRaw = await dbContext
            .UserFocusPins.AsNoTracking()
            .Where(p => p.UserId == userId && p.PinDate == localToday)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.CreatedAt)
            .Select(p => new { p.CardId, p.SortOrder })
            .ToListAsync(cancellationToken);

        var pinOrderByCard = todayPinsRaw
            .DistinctBy(p => p.CardId)
            .ToDictionary(p => p.CardId, p => p.SortOrder);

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
            .Include(c => c.Labels)
                .ThenInclude(cl => cl.Label)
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
        var inProgress = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();
        var backlog = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();
        var todayPlan = new List<(DateTimeOffset ModifiedAt, FocusCardItemDto Item)>();

        foreach (var card in candidateCards)
        {
            var (isBlocked, _) = KanbanAccessHelper.ComputeBlockedMetrics(card);
            var totalTracked = KanbanAccessHelper.ComputeTotalTrackedSeconds(card);
            var hasRunningTimer = activeTimer is not null && activeTimer.CardId == card.Id;
            doneColumnByBoard.TryGetValue(card.BoardId, out var doneColumnId);
            var boardFeatures = boardFeaturesById.GetValueOrDefault(card.BoardId);
            var isPinned = pinOrderByCard.TryGetValue(card.Id, out var pinSortOrder);
            var labelsEnabled = boardFeatures?.Labels ?? true;
            IReadOnlyList<BoardLabelDto> cardLabels = labelsEnabled
                ? card
                    .Labels.Where(cl => cl.Label is not null)
                    .Select(cl => cl.Label)
                    .OrderBy(l => l.Position)
                    .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(l => new BoardLabelDto(l.Id, l.BoardId, l.Name, l.Color, l.Position))
                    .ToList()
                : [];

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
                TimeTrackingEnabled: boardFeatures?.TimeTracking ?? true,
                IsPinnedForToday: isPinned,
                PinSortOrder: isPinned ? pinSortOrder : null,
                EstimatedMinutes: card.EstimatedMinutes,
                WarnOnCompleteBlocked: boardFeatures?.WarnOnCompleteBlocked ?? true,
                Labels: cardLabels
            );

            if (isPinned)
            {
                todayPlan.Add((card.ModifiedAt, item));
            }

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
                    if (card.Column.Stage == ColumnStage.Active)
                    {
                        inProgress.Add((card.ModifiedAt, item));
                    }
                    else
                    {
                        backlog.Add((card.ModifiedAt, item));
                    }
                }
            }
            else
            {
                inProgressAndOther.Add((card.ModifiedAt, item));
                if (card.Column.Stage == ColumnStage.Active)
                {
                    inProgress.Add((card.ModifiedAt, item));
                }
                else
                {
                    backlog.Add((card.ModifiedAt, item));
                }
            }
        }

        var orderedTodayPlan = todayPlan
            .OrderBy(x => x.Item.PinSortOrder ?? int.MaxValue)
            .ThenByDescending(x => x.Item.Priority)
            .ThenBy(x => x.Item.DueDate ?? DateTimeOffset.MaxValue)
            .ThenByDescending(x => x.ModifiedAt)
            .Select(x => x.Item)
            .ToList();

        return new MyFocusResponseDto(
            SortBucket(overdue),
            SortBucket(dueToday),
            SortBucket(upcoming),
            SortBucket(inProgressAndOther),
            activeTimer,
            TodayPlan: orderedTodayPlan,
            InProgress: SortBucket(inProgress),
            Backlog: SortBucket(backlog)
        );
    }

    public async Task<MyFocusResponseDto> PinFocusCardAsync(
        Guid userId,
        PinFocusCardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var card =
            await dbContext
                .Cards.AsNoTracking()
                .Include(c => c.Board)
                .Include(c => c.Column)
                .FirstOrDefaultAsync(c => c.Id == request.CardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{request.CardId}' was not found.");

        if (card.IsArchived || card.Board.IsArchived || card.Column.IsArchived)
        {
            throw new NotFoundException($"Card '{request.CardId}' was not found.");
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            card.BoardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var localToday = CardDueDateHelper.ResolveLocalToday(
            DateTimeOffset.UtcNow,
            request.TzOffsetMinutes
        );

        var existingPins = await dbContext
            .UserFocusPins.AsNoTracking()
            .Where(p => p.UserId == userId && p.PinDate == localToday)
            .ToListAsync(cancellationToken);

        if (existingPins.All(p => p.CardId != card.Id))
        {
            var nextSortOrder =
                existingPins.Count == 0 ? 0 : existingPins.Max(p => p.SortOrder) + 1;
            dbContext.UserFocusPins.Add(
                new UserFocusPin
                {
                    UserId = userId,
                    CardId = card.Id,
                    PinDate = localToday,
                    SortOrder = nextSortOrder,
                }
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return await GetMyFocusAsync(userId, request.TzOffsetMinutes, cancellationToken);
    }

    public async Task<MyFocusResponseDto> UnpinFocusCardAsync(
        Guid userId,
        Guid cardId,
        int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    )
    {
        var localToday = CardDueDateHelper.ResolveLocalToday(
            DateTimeOffset.UtcNow,
            timezoneOffsetMinutes
        );

        var pins = await dbContext
            .UserFocusPins.Where(p =>
                p.UserId == userId && p.CardId == cardId && p.PinDate == localToday
            )
            .ToListAsync(cancellationToken);

        if (pins.Count > 0)
        {
            dbContext.UserFocusPins.RemoveRange(pins);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return await GetMyFocusAsync(userId, timezoneOffsetMinutes, cancellationToken);
    }

    public async Task<MyFocusResponseDto> ReorderFocusPinsAsync(
        Guid userId,
        ReorderFocusPinsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var localToday = CardDueDateHelper.ResolveLocalToday(
            DateTimeOffset.UtcNow,
            request.TzOffsetMinutes
        );

        var pins = await dbContext
            .UserFocusPins.Where(p => p.UserId == userId && p.PinDate == localToday)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        if (pins.Count > 0)
        {
            var rankByCard = new Dictionary<Guid, int>();
            var rank = 0;
            foreach (var cardId in request.OrderedCardIds.Distinct())
            {
                rankByCard[cardId] = rank++;
            }

            var orderedPins = pins.OrderBy(p =>
                    rankByCard.TryGetValue(p.CardId, out var explicitRank)
                        ? explicitRank
                        : int.MaxValue
                )
                .ThenBy(p => p.SortOrder)
                .ToList();

            for (var i = 0; i < orderedPins.Count; i++)
            {
                orderedPins[i].SortOrder = i;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return await GetMyFocusAsync(userId, request.TzOffsetMinutes, cancellationToken);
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

    private sealed record ProjectedSearchCard(
        Guid CardId,
        Guid BoardId,
        string BoardTitle,
        string BoardAccentColor,
        string CardKey,
        string Title,
        string ColumnTitle,
        CardPriority Priority,
        DateTimeOffset? DueDate,
        DateTimeOffset ModifiedAt,
        string? DescriptionMarkdown,
        IReadOnlyList<string> CustomFieldTexts,
        IReadOnlyList<string> ChecklistTexts,
        IReadOnlyList<string> CommentTexts
    );

    private static string EscapeLikePattern(string input) =>
        input
            .Replace("[", "[[]", StringComparison.Ordinal)
            .Replace("%", "[%]", StringComparison.Ordinal)
            .Replace("_", "[_]", StringComparison.Ordinal);

    private static (int Rank, string Reason, string? Snippet)? FindBestProjectedMatch(
        ProjectedSearchCard card,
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

        foreach (var textValue in card.CustomFieldTexts)
        {
            if (ContainsIgnoreCase(textValue, term))
            {
                return (4, "Custom Field", BuildSnippet(textValue, term));
            }
        }

        foreach (var itemTitle in card.ChecklistTexts)
        {
            if (ContainsIgnoreCase(itemTitle, term))
            {
                return (5, "Checklist Item", BuildSnippet(itemTitle, term));
            }
        }

        foreach (var commentBody in card.CommentTexts)
        {
            if (ContainsIgnoreCase(commentBody, term))
            {
                return (6, "Comment", BuildSnippet(commentBody, term));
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
