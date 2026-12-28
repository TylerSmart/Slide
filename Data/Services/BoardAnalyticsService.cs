using App.Core.Analytics;
using App.Core.Boards;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardAnalyticsService(AppDbContext dbContext) : IBoardAnalyticsService
{
    public Task<BoardFlowAnalyticsDto> GetBoardAnalyticsAsync(
        Guid userId,
        Guid boardId,
        int windowDays = 30,
        CancellationToken cancellationToken = default
    ) =>
        GetBoardAnalyticsAsync(
            userId,
            boardId,
            new BoardAnalyticsQuery(WindowDays: windowDays),
            cancellationToken
        );

    public async Task<BoardFlowAnalyticsDto> GetBoardAnalyticsAsync(
        Guid userId,
        Guid boardId,
        BoardAnalyticsQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var access = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var columns = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c => c.BoardId == boardId)
            .ToListAsync(cancellationToken);

        HashSet<Guid>? subBoardAllowedColumnIds = null;
        HashSet<Guid>? subBoardAllowedTypeIds = null;
        if (query.ProjectBoardId is { } projectBoardId)
        {
            var projectBoard = await dbContext
                .ProjectBoards.AsNoTracking()
                .Include(pb => pb.Columns)
                    .ThenInclude(c => c.MappedStatuses)
                .Include(pb => pb.FilteredWorkItemTypes)
                .FirstOrDefaultAsync(
                    pb => pb.Id == projectBoardId && pb.BoardId == boardId,
                    cancellationToken
                );

            if (projectBoard is not null)
            {
                var mappedCols = projectBoard
                    .Columns.SelectMany(c => c.MappedStatuses.Select(ms => ms.StatusColumnId))
                    .ToHashSet();
                if (mappedCols.Count > 0)
                {
                    subBoardAllowedColumnIds = mappedCols;
                }

                var filteredTypes = projectBoard
                    .FilteredWorkItemTypes.Select(ft => ft.WorkItemTypeId)
                    .ToHashSet();
                if (filteredTypes.Count > 0)
                {
                    subBoardAllowedTypeIds = filteredTypes;
                }
            }
        }

        var columnInputs = columns
            .Where(c => subBoardAllowedColumnIds is null || subBoardAllowedColumnIds.Contains(c.Id))
            .Select(c => new AnalyticsColumnInput(
                c.Id,
                c.Title,
                c.Position,
                c.Stage,
                c.Color,
                c.WipLimit,
                c.IsArchived
            ))
            .ToList();

        var cards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Include(c => c.Labels)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .Where(c => c.BoardId == boardId)
            .ToListAsync(cancellationToken);

        var filteredCards = cards
            .Where(c =>
                (subBoardAllowedColumnIds is null || subBoardAllowedColumnIds.Contains(c.ColumnId))
                && (
                    subBoardAllowedTypeIds is null
                    || (
                        c.WorkItemTypeId.HasValue
                        && subBoardAllowedTypeIds.Contains(c.WorkItemTypeId.Value)
                    )
                )
                && (query.WorkItemTypeId is null || c.WorkItemTypeId == query.WorkItemTypeId)
                && (query.AssigneeId is null || c.Assignees.Any(a => a.UserId == query.AssigneeId))
                && (query.LabelId is null || c.Labels.Any(l => l.LabelId == query.LabelId))
            )
            .ToList();

        var filteredCardIds = filteredCards.Select(c => c.Id).ToHashSet();

        var cardInputs = filteredCards
            .Select(c => new AnalyticsCardInput(
                c.Id,
                c.ColumnId,
                c.Column.Stage,
                c.Priority,
                c.StoryPoints,
                c.CreatedAt,
                c.DueDate,
                c.CompletedAt,
                c.IsArchived,
                c.ArchivedAt,
                KanbanAccessHelper.ComputeBlockedMetrics(c).IsBlocked,
                c.CardKey,
                c.Title,
                c.Resolution,
                c.ColumnEnteredAt,
                c.WorkItemTypeId,
                c.ParentCardId,
                c.Assignees.Select(a => a.UserId).ToList(),
                c.Labels.Select(l => l.LabelId).ToList(),
                c.IsFlagged
            ))
            .ToList();

        var activities = await dbContext
            .CardActivities.AsNoTracking()
            .Where(a => a.BoardId == boardId && (a.FromStage.HasValue || a.ToStage.HasValue))
            .OrderBy(a => a.OccurredAt)
            .Select(a => new AnalyticsTransitionInput(
                a.CardId,
                a.EventType,
                a.FromStage,
                a.ToStage,
                a.OccurredAt
            ))
            .ToListAsync(cancellationToken);

        var filteredActivities = activities.Where(a => filteredCardIds.Contains(a.CardId)).ToList();

        return FlowAnalyticsCalculator.Compute(
            boardId,
            query.WindowDays,
            columnInputs,
            cardInputs,
            filteredActivities,
            excludeWeekends: query.ExcludeWeekends,
            windowRelativeCfd: query.WindowRelativeCfd,
            timeZoneId: access.Board.TimeZoneId
        );
    }
}
