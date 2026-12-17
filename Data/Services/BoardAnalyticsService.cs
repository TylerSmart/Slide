using App.Core.Analytics;
using App.Core.Boards;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardAnalyticsService(AppDbContext dbContext) : IBoardAnalyticsService
{
    public async Task<BoardFlowAnalyticsDto> GetBoardAnalyticsAsync(
        Guid userId,
        Guid boardId,
        int windowDays = 30,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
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

        var columnInputs = columns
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
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .Where(c => c.BoardId == boardId)
            .ToListAsync(cancellationToken);

        var cardInputs = cards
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
                KanbanAccessHelper.ComputeBlockedMetrics(c).IsBlocked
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

        return FlowAnalyticsCalculator.Compute(
            boardId,
            windowDays,
            columnInputs,
            cardInputs,
            activities
        );
    }
}
