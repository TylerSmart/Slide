using App.Core.Boards;
using App.Core.Ordering;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

internal static class ProjectWorkflowDefaultsHelper
{
    public static IReadOnlyList<WorkItemType> BuildDefaultWorkItemTypes(Guid boardId)
    {
        var keys = FractionalIndex.GenerateNKeysBetween(null, null, 4);
        return
        [
            new WorkItemType
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Name = "Epic",
                Icon = "bolt",
                Color = "#9333ea",
                Description = "Large initiative or milestone grouping related work items.",
                HierarchyLevel = 1,
                IsDefault = false,
                Position = keys[0],
            },
            new WorkItemType
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Name = "Story",
                Icon = "bookmark",
                Color = "#16a34a",
                Description = "User-facing capability or deliverable feature.",
                HierarchyLevel = 0,
                IsDefault = false,
                Position = keys[1],
            },
            new WorkItemType
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Name = "Task",
                Icon = "check_box",
                Color = "#2563eb",
                Description = "Standard engineering, design, or operational work item.",
                HierarchyLevel = 0,
                IsDefault = true,
                Position = keys[2],
            },
            new WorkItemType
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Name = "Bug",
                Icon = "bug_report",
                Color = "#dc2626",
                Description = "Defect or regression requiring investigation and fix.",
                HierarchyLevel = 0,
                IsDefault = false,
                Position = keys[3],
            },
        ];
    }

    public static ProjectBoard BuildDefaultProjectBoard(
        Guid boardId,
        IReadOnlyList<BoardColumn> activeColumns
    )
    {
        var projectBoard = new ProjectBoard
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = "Main Board",
            Description = "Default board mapping all project workflow statuses.",
            Icon = "view_kanban",
            IsDefault = true,
            Position = "V",
        };

        var ordered = activeColumns
            .Where(c => !c.IsArchived)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();

        if (ordered.Count > 0)
        {
            var keys = FractionalIndex.GenerateNKeysBetween(null, null, ordered.Count);
            for (var i = 0; i < ordered.Count; i++)
            {
                var statusCol = ordered[i];
                var boardCol = new ProjectBoardColumn
                {
                    Id = Guid.NewGuid(),
                    ProjectBoardId = projectBoard.Id,
                    Title = statusCol.Title,
                    Position = string.IsNullOrEmpty(statusCol.Position)
                        ? keys[i]
                        : statusCol.Position,
                    WipLimit = statusCol.WipLimit,
                    EnforceWipLimit = statusCol.EnforceWipLimit,
                    IsCollapsed = statusCol.IsCollapsed,
                };
                boardCol.MappedStatuses.Add(
                    new ProjectBoardColumnStatus
                    {
                        ProjectBoardColumnId = boardCol.Id,
                        StatusColumnId = statusCol.Id,
                    }
                );
                projectBoard.Columns.Add(boardCol);
            }
        }

        return projectBoard;
    }

    public static async Task EnsureProjectDefaultsAsync(
        AppDbContext dbContext,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var hasTypes = await dbContext.WorkItemTypes.AnyAsync(
            t => t.BoardId == boardId,
            cancellationToken
        );
        var hasBoards = await dbContext.ProjectBoards.AnyAsync(
            b => b.BoardId == boardId,
            cancellationToken
        );
        var hasUntypedCards = await dbContext.Cards.AnyAsync(
            c => c.BoardId == boardId && c.WorkItemTypeId == null,
            cancellationToken
        );

        if (hasTypes && hasBoards && !hasUntypedCards)
        {
            return;
        }

        var changed = false;
        WorkItemType? defaultType = null;

        if (!hasTypes)
        {
            var seededTypes = BuildDefaultWorkItemTypes(boardId);
            dbContext.WorkItemTypes.AddRange(seededTypes);
            defaultType = seededTypes.FirstOrDefault(t => t.IsDefault) ?? seededTypes[0];
            changed = true;
        }
        else if (hasUntypedCards)
        {
            defaultType = await dbContext
                .WorkItemTypes.Where(t => t.BoardId == boardId)
                .OrderByDescending(t => t.IsDefault)
                .ThenBy(t => t.Position)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (defaultType is not null && hasUntypedCards)
        {
            var untypedCards = await dbContext
                .Cards.Where(c => c.BoardId == boardId && c.WorkItemTypeId == null)
                .ToListAsync(cancellationToken);
            foreach (var card in untypedCards)
            {
                card.WorkItemTypeId = defaultType.Id;
                changed = true;
            }
        }

        if (!hasBoards)
        {
            var activeCols = await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .ToListAsync(cancellationToken);

            var defaultBoard = BuildDefaultProjectBoard(boardId, activeCols);
            dbContext.ProjectBoards.Add(defaultBoard);
            changed = true;
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task AppendStatusColumnToDefaultBoardAsync(
        AppDbContext dbContext,
        Guid boardId,
        BoardColumn statusColumn,
        CancellationToken cancellationToken = default
    )
    {
        var defaultBoards = await dbContext
            .ProjectBoards.Include(pb => pb.Columns)
                .ThenInclude(c => c.MappedStatuses)
            .Where(pb => pb.BoardId == boardId && pb.IsDefault)
            .ToListAsync(cancellationToken);

        if (defaultBoards.Count == 0)
        {
            return;
        }

        foreach (var pb in defaultBoards)
        {
            var alreadyMapped = pb.Columns.Any(c =>
                c.MappedStatuses.Any(ms => ms.StatusColumnId == statusColumn.Id)
            );
            if (alreadyMapped)
            {
                continue;
            }

            var lastPos = pb
                .Columns.Select(c => c.Position)
                .OrderBy(p => p, StringComparer.Ordinal)
                .LastOrDefault();

            var newCol = new ProjectBoardColumn
            {
                Id = Guid.NewGuid(),
                ProjectBoardId = pb.Id,
                Title = statusColumn.Title,
                Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
                WipLimit = statusColumn.WipLimit,
                EnforceWipLimit = statusColumn.EnforceWipLimit,
                IsCollapsed = statusColumn.IsCollapsed,
            };
            dbContext.ProjectBoardColumns.Add(newCol);
            dbContext.ProjectBoardColumnStatuses.Add(
                new ProjectBoardColumnStatus
                {
                    ProjectBoardColumnId = newCol.Id,
                    StatusColumnId = statusColumn.Id,
                }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public static async Task SyncStatusColumnMetadataToDefaultBoardAsync(
        AppDbContext dbContext,
        BoardColumn statusColumn,
        CancellationToken cancellationToken = default
    )
    {
        var matchingCols = await dbContext
            .ProjectBoardColumns.Include(c => c.ProjectBoard)
            .Include(c => c.MappedStatuses)
            .Where(c =>
                c.ProjectBoard.BoardId == statusColumn.BoardId
                && c.ProjectBoard.IsDefault
                && c.MappedStatuses.Any(ms => ms.StatusColumnId == statusColumn.Id)
            )
            .ToListAsync(cancellationToken);

        foreach (var col in matchingCols)
        {
            if (col.MappedStatuses.Count == 1)
            {
                col.Title = statusColumn.Title;
                col.WipLimit = statusColumn.WipLimit;
                col.EnforceWipLimit = statusColumn.EnforceWipLimit;
                col.IsCollapsed = statusColumn.IsCollapsed;
            }
        }

        if (matchingCols.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task SyncStatusColumnOrderToDefaultBoardAsync(
        AppDbContext dbContext,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var defaultBoards = await dbContext
            .ProjectBoards.Include(pb => pb.Columns)
                .ThenInclude(c => c.MappedStatuses)
            .Where(pb => pb.BoardId == boardId && pb.IsDefault)
            .ToListAsync(cancellationToken);

        if (defaultBoards.Count == 0)
        {
            return;
        }

        var statusPositions = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived)
            .Select(c => new { c.Id, c.Position })
            .ToDictionaryAsync(c => c.Id, c => c.Position, cancellationToken);

        var changed = false;
        foreach (var pb in defaultBoards)
        {
            if (!pb.Columns.All(c => c.MappedStatuses.Count == 1))
            {
                continue;
            }

            foreach (var col in pb.Columns)
            {
                var statusId = col.MappedStatuses.First().StatusColumnId;
                if (statusPositions.TryGetValue(statusId, out var pos) && col.Position != pos)
                {
                    col.Position = pos;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task RemoveStatusColumnLinksAsync(
        AppDbContext dbContext,
        Guid boardId,
        Guid statusColumnId,
        CancellationToken cancellationToken = default
    )
    {
        var typeLinks = await dbContext
            .WorkItemTypeStatuses.Where(s => s.StatusColumnId == statusColumnId)
            .ToListAsync(cancellationToken);
        dbContext.WorkItemTypeStatuses.RemoveRange(typeLinks);

        var colLinks = await dbContext
            .ProjectBoardColumnStatuses.Where(s => s.StatusColumnId == statusColumnId)
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoardColumnStatuses.RemoveRange(colLinks);

        await dbContext.SaveChangesAsync(cancellationToken);

        var emptyBoardCols = await dbContext
            .ProjectBoardColumns.Include(c => c.ProjectBoard)
            .Include(c => c.MappedStatuses)
            .Where(c => c.ProjectBoard.BoardId == boardId && c.MappedStatuses.Count == 0)
            .ToListAsync(cancellationToken);
        if (emptyBoardCols.Count > 0)
        {
            dbContext.ProjectBoardColumns.RemoveRange(emptyBoardCols);
        }
    }

    public static WorkItemTypeDto MapWorkItemType(
        WorkItemType entity,
        IReadOnlySet<Guid> activeStatusIds
    ) =>
        new(
            entity.Id,
            entity.BoardId,
            entity.Name,
            entity.Icon,
            entity.Color,
            entity.Description,
            entity.HierarchyLevel,
            entity.IsDefault,
            entity.Position,
            entity
                .AllowedStatuses.Where(s => activeStatusIds.Contains(s.StatusColumnId))
                .Select(s => s.StatusColumnId)
                .Distinct()
                .ToList()
        );

    public static ProjectBoardDto MapProjectBoard(
        ProjectBoard entity,
        IReadOnlySet<Guid> activeStatusIds
    ) =>
        new(
            entity.Id,
            entity.BoardId,
            entity.Name,
            entity.Description,
            entity.Icon,
            entity.IsDefault,
            entity.Position,
            entity.FilteredWorkItemTypes.Select(t => t.WorkItemTypeId).Distinct().ToList(),
            entity
                .Columns.DistinctBy(c => c.Id)
                .OrderBy(c => c.Position, StringComparer.Ordinal)
                .Select(c => new ProjectBoardColumnDto(
                    c.Id,
                    c.ProjectBoardId,
                    c.Title,
                    c.Position,
                    c.WipLimit,
                    c.EnforceWipLimit,
                    c.IsCollapsed,
                    c.MappedStatuses.Where(s => activeStatusIds.Contains(s.StatusColumnId))
                        .Select(s => s.StatusColumnId)
                        .Distinct()
                        .ToList()
                ))
                .Where(c => c.MappedStatusIds.Count > 0)
                .ToList()
        );
}
