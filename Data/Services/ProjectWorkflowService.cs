using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class ProjectWorkflowService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier
) : IProjectWorkflowService
{
    public async Task<IReadOnlyList<WorkItemTypeDto>> ListWorkItemTypesAsync(
        Guid userId,
        Guid boardId,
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

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        var activeStatusIds = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken)
        ).ToHashSet();

        var types = (
            await dbContext
                .WorkItemTypes.AsNoTracking()
                .Include(t => t.AllowedStatuses)
                .Where(t => t.BoardId == boardId)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(t => t.Position, StringComparer.Ordinal)
            .ToList();

        return types
            .Select(t => ProjectWorkflowDefaultsHelper.MapWorkItemType(t, activeStatusIds))
            .ToList();
    }

    public async Task<WorkItemTypeDto> CreateWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        CreateWorkItemTypeRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Work item type name cannot be empty.",
                "Invalid work item type"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        var trimmedName = request.Name.Trim();
        var exists = await dbContext.WorkItemTypes.AnyAsync(
            t => t.BoardId == boardId && t.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (exists)
        {
            throw new ConflictException(
                $"Work item type '{trimmedName}' already exists on this project."
            );
        }

        var activeStatusIds = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken)
        ).ToHashSet();

        var allowedIds = ValidateAllowedStatusIds(request.AllowedStatusIds, activeStatusIds);

        var existingPositions = await dbContext
            .WorkItemTypes.AsNoTracking()
            .Where(t => t.BoardId == boardId)
            .Select(t => t.Position)
            .ToListAsync(cancellationToken);
        var lastPos = existingPositions.OrderBy(p => p, StringComparer.Ordinal).LastOrDefault();

        var entity = new WorkItemType
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = trimmedName,
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "check_box" : request.Icon.Trim(),
            Color = string.IsNullOrWhiteSpace(request.Color) ? "#2563eb" : request.Color.Trim(),
            Description = NormalizeOptional(request.Description),
            HierarchyLevel = Math.Clamp(request.HierarchyLevel, 0, 2),
            IsDefault = false,
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
        };

        dbContext.WorkItemTypes.Add(entity);
        foreach (var statusId in allowedIds)
        {
            entity.AllowedStatuses.Add(
                new WorkItemTypeStatus { WorkItemTypeId = entity.Id, StatusColumnId = statusId }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            entity.Id,
            userId,
            includePublicShare: true,
            detail: entity.Name,
            cancellationToken
        );

        return ProjectWorkflowDefaultsHelper.MapWorkItemType(entity, activeStatusIds);
    }

    public async Task<WorkItemTypeDto> UpdateWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        Guid workItemTypeId,
        UpdateWorkItemTypeRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Work item type name cannot be empty.",
                "Invalid work item type"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var entity =
            await dbContext
                .WorkItemTypes.Include(t => t.AllowedStatuses)
                .FirstOrDefaultAsync(
                    t => t.Id == workItemTypeId && t.BoardId == boardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Work item type '{workItemTypeId}' was not found.");

        var trimmedName = request.Name.Trim();
        var duplicateName = await dbContext.WorkItemTypes.AnyAsync(
            t =>
                t.BoardId == boardId
                && t.Id != workItemTypeId
                && t.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (duplicateName)
        {
            throw new ConflictException(
                $"Work item type '{trimmedName}' already exists on this project."
            );
        }

        var activeStatusIds = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken)
        ).ToHashSet();

        var allowedIds = ValidateAllowedStatusIds(request.AllowedStatusIds, activeStatusIds);

        entity.Name = trimmedName;
        entity.Icon = string.IsNullOrWhiteSpace(request.Icon) ? entity.Icon : request.Icon.Trim();
        entity.Color = string.IsNullOrWhiteSpace(request.Color)
            ? entity.Color
            : request.Color.Trim();
        entity.Description = NormalizeOptional(request.Description);
        entity.HierarchyLevel = Math.Clamp(request.HierarchyLevel, 0, 2);

        if (request.IsDefault && !entity.IsDefault)
        {
            var others = await dbContext
                .WorkItemTypes.Where(t => t.BoardId == boardId && t.Id != entity.Id && t.IsDefault)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
            }
            entity.IsDefault = true;
        }

        dbContext.WorkItemTypeStatuses.RemoveRange(entity.AllowedStatuses);
        entity.AllowedStatuses.Clear();
        foreach (var statusId in allowedIds)
        {
            dbContext.WorkItemTypeStatuses.Add(
                new WorkItemTypeStatus { WorkItemTypeId = entity.Id, StatusColumnId = statusId }
            );
        }

        if (allowedIds.Count > 0)
        {
            var affectedCards = await dbContext
                .Cards.Where(c =>
                    c.BoardId == boardId && c.WorkItemTypeId == entity.Id && !c.IsArchived
                )
                .ToListAsync(cancellationToken);
            await MigrateDisallowedCardsAsync(
                boardId,
                userId,
                affectedCards,
                allowedIds,
                cancellationToken
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            entity.Id,
            userId,
            includePublicShare: true,
            detail: entity.Name,
            cancellationToken
        );

        return ProjectWorkflowDefaultsHelper.MapWorkItemType(entity, activeStatusIds);
    }

    public async Task DeleteWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        Guid workItemTypeId,
        Guid? replacementTypeId = null,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var types = await dbContext
            .WorkItemTypes.Include(t => t.AllowedStatuses)
            .Where(t => t.BoardId == boardId)
            .OrderByDescending(t => t.IsDefault)
            .ThenBy(t => t.Position)
            .ToListAsync(cancellationToken);

        var target =
            types.FirstOrDefault(t => t.Id == workItemTypeId)
            ?? throw new NotFoundException($"Work item type '{workItemTypeId}' was not found.");

        if (types.Count <= 1)
        {
            throw new DomainValidationException(
                "A project must retain at least one work item type.",
                "Cannot delete last work item type"
            );
        }

        var fallback = replacementTypeId.HasValue
            ? types.FirstOrDefault(t => t.Id == replacementTypeId.Value && t.Id != workItemTypeId)
                ?? throw new DomainValidationException(
                    $"Replacement work item type '{replacementTypeId.Value}' was not found.",
                    "Invalid replacement type"
                )
            : types.First(t => t.Id != workItemTypeId);

        if (target.IsDefault)
        {
            fallback.IsDefault = true;
        }

        var affectedCards = await dbContext
            .Cards.Where(c => c.BoardId == boardId && c.WorkItemTypeId == workItemTypeId)
            .ToListAsync(cancellationToken);
        foreach (var card in affectedCards)
        {
            card.WorkItemTypeId = fallback.Id;
        }

        var fallbackAllowed = fallback.AllowedStatuses.Select(s => s.StatusColumnId).ToList();
        if (fallbackAllowed.Count > 0)
        {
            await MigrateDisallowedCardsAsync(
                boardId,
                userId,
                affectedCards.Where(c => !c.IsArchived).ToList(),
                fallbackAllowed,
                cancellationToken
            );
        }

        var subBoardLinks = await dbContext
            .ProjectBoardWorkItemTypes.Where(l => l.WorkItemTypeId == workItemTypeId)
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoardWorkItemTypes.RemoveRange(subBoardLinks);

        dbContext.WorkItemTypes.Remove(target);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            workItemTypeId,
            userId,
            includePublicShare: true,
            detail: "Deleted work item type",
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<ProjectBoardDto>> ListProjectBoardsAsync(
        Guid userId,
        Guid boardId,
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

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        var activeStatusIds = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken)
        ).ToHashSet();

        var boards = (
            await dbContext
                .ProjectBoards.AsNoTracking()
                .AsSplitQuery()
                .Include(pb => pb.FilteredWorkItemTypes)
                .Include(pb => pb.Columns)
                    .ThenInclude(c => c.MappedStatuses)
                .Where(pb => pb.BoardId == boardId)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(pb => pb.Position, StringComparer.Ordinal)
            .ToList();

        return boards
            .Select(pb => ProjectWorkflowDefaultsHelper.MapProjectBoard(pb, activeStatusIds))
            .ToList();
    }

    public async Task<ProjectBoardDto> CreateProjectBoardAsync(
        Guid userId,
        Guid boardId,
        CreateProjectBoardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Board name cannot be empty.",
                "Invalid board name"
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

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        var trimmedName = request.Name.Trim();
        var duplicate = await dbContext.ProjectBoards.AnyAsync(
            pb => pb.BoardId == boardId && pb.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (duplicate)
        {
            throw new ConflictException($"Board '{trimmedName}' already exists in this project.");
        }

        var activeCols = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();
        var activeStatusIds = activeCols.Select(c => c.Id).ToHashSet();

        var typeIds = await ValidateWorkItemTypeIdsAsync(
            boardId,
            request.FilteredWorkItemTypeIds,
            cancellationToken
        );

        var existingPositions = await dbContext
            .ProjectBoards.AsNoTracking()
            .Where(pb => pb.BoardId == boardId)
            .Select(pb => pb.Position)
            .ToListAsync(cancellationToken);
        var lastPos = existingPositions.OrderBy(p => p, StringComparer.Ordinal).LastOrDefault();

        var projectBoard = new ProjectBoard
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = trimmedName,
            Description = NormalizeOptional(request.Description),
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "view_kanban" : request.Icon.Trim(),
            IsDefault = false,
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
        };

        dbContext.ProjectBoards.Add(projectBoard);
        foreach (var typeId in typeIds)
        {
            projectBoard.FilteredWorkItemTypes.Add(
                new ProjectBoardWorkItemType
                {
                    ProjectBoardId = projectBoard.Id,
                    WorkItemTypeId = typeId,
                }
            );
        }

        var columnInputs = BuildColumnInputsOrDefault(request.Columns, activeCols);
        ApplyColumnMappings(dbContext, projectBoard, columnInputs, activeStatusIds);

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            projectBoard.Id,
            userId,
            includePublicShare: true,
            detail: projectBoard.Name,
            cancellationToken
        );

        return ProjectWorkflowDefaultsHelper.MapProjectBoard(projectBoard, activeStatusIds);
    }

    public async Task<ProjectBoardDto> UpdateProjectBoardAsync(
        Guid userId,
        Guid boardId,
        Guid projectBoardId,
        UpdateProjectBoardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Board name cannot be empty.",
                "Invalid board name"
            );
        }

        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var projectBoard =
            await dbContext
                .ProjectBoards.AsSplitQuery()
                .Include(pb => pb.FilteredWorkItemTypes)
                .Include(pb => pb.Columns)
                    .ThenInclude(c => c.MappedStatuses)
                .FirstOrDefaultAsync(
                    pb => pb.Id == projectBoardId && pb.BoardId == boardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Board '{projectBoardId}' was not found.");

        if (projectBoard.IsDefault && membership.Role != BoardRole.Owner)
        {
            throw new ForbiddenException("Only a project owner can modify the default Main Board.");
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await dbContext.ProjectBoards.AnyAsync(
            pb =>
                pb.BoardId == boardId
                && pb.Id != projectBoardId
                && pb.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (duplicate)
        {
            throw new ConflictException($"Board '{trimmedName}' already exists in this project.");
        }

        var activeCols = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();
        var activeStatusIds = activeCols.Select(c => c.Id).ToHashSet();

        var typeIds = await ValidateWorkItemTypeIdsAsync(
            boardId,
            request.FilteredWorkItemTypeIds,
            cancellationToken
        );

        projectBoard.Name = trimmedName;
        projectBoard.Description = NormalizeOptional(request.Description);
        projectBoard.Icon = string.IsNullOrWhiteSpace(request.Icon)
            ? projectBoard.Icon
            : request.Icon.Trim();

        dbContext.ProjectBoardWorkItemTypes.RemoveRange(projectBoard.FilteredWorkItemTypes);
        projectBoard.FilteredWorkItemTypes.Clear();
        foreach (var typeId in typeIds)
        {
            dbContext.ProjectBoardWorkItemTypes.Add(
                new ProjectBoardWorkItemType
                {
                    ProjectBoardId = projectBoard.Id,
                    WorkItemTypeId = typeId,
                }
            );
        }

        if (request.Columns is not null)
        {
            var statusLinks = projectBoard.Columns.SelectMany(c => c.MappedStatuses).ToList();
            dbContext.ProjectBoardColumnStatuses.RemoveRange(statusLinks);
            dbContext.ProjectBoardColumns.RemoveRange(projectBoard.Columns);
            projectBoard.Columns.Clear();

            ApplyColumnMappings(dbContext, projectBoard, request.Columns, activeStatusIds);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            projectBoard.Id,
            userId,
            includePublicShare: true,
            detail: projectBoard.Name,
            cancellationToken
        );

        return ProjectWorkflowDefaultsHelper.MapProjectBoard(projectBoard, activeStatusIds);
    }

    public async Task DeleteProjectBoardAsync(
        Guid userId,
        Guid boardId,
        Guid projectBoardId,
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

        var boards = await dbContext
            .ProjectBoards.Where(pb => pb.BoardId == boardId)
            .ToListAsync(cancellationToken);

        var target =
            boards.FirstOrDefault(pb => pb.Id == projectBoardId)
            ?? throw new NotFoundException($"Board '{projectBoardId}' was not found.");

        if (target.IsDefault)
        {
            throw new DomainValidationException(
                "The default Main Board cannot be deleted.",
                "Cannot delete default board"
            );
        }

        if (boards.Count <= 1)
        {
            throw new DomainValidationException(
                "A project must retain at least one board.",
                "Cannot delete last board"
            );
        }

        dbContext.ProjectBoards.Remove(target);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            projectBoardId,
            userId,
            includePublicShare: true,
            detail: "Deleted project board",
            cancellationToken
        );
    }

    private async Task MigrateDisallowedCardsAsync(
        Guid boardId,
        Guid actorUserId,
        IReadOnlyList<Card> cardsToCheck,
        IReadOnlyList<Guid> allowedStatusIds,
        CancellationToken cancellationToken
    )
    {
        if (cardsToCheck.Count == 0 || allowedStatusIds.Count == 0)
        {
            return;
        }

        var allowedSet = allowedStatusIds.ToHashSet();
        var needsMove = cardsToCheck.Where(c => !allowedSet.Contains(c.ColumnId)).ToList();
        if (needsMove.Count == 0)
        {
            return;
        }

        var activeColumns = (
            await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();

        var columnsById = activeColumns.ToDictionary(c => c.Id);
        var fallbackTarget =
            activeColumns.FirstOrDefault(c => allowedSet.Contains(c.Id))
            ?? allowedStatusIds
                .Select(id => columnsById.GetValueOrDefault(id))
                .FirstOrDefault(c => c is not null);
        if (fallbackTarget is null)
        {
            return;
        }

        var lastPositions = (
            await dbContext
                .Cards.AsNoTracking()
                .Where(c =>
                    c.BoardId == boardId && c.ColumnId == fallbackTarget.Id && !c.IsArchived
                )
                .Select(c => new { c.SwimlaneId, c.Position })
                .ToListAsync(cancellationToken)
        )
            .GroupBy(x => x.SwimlaneId)
            .ToDictionary(
                g => g.Key ?? Guid.Empty,
                g =>
                    g.Select(x => x.Position)
                        .OrderBy(p => p, StringComparer.Ordinal)
                        .LastOrDefault()
            );

        var now = DateTimeOffset.UtcNow;
        foreach (var card in needsMove)
        {
            var prevColumn = columnsById.GetValueOrDefault(card.ColumnId);
            var laneKey = card.SwimlaneId ?? Guid.Empty;
            lastPositions.TryGetValue(laneKey, out var lastPos);
            var nextPos = App.Core.Ordering.FractionalIndex.GenerateKeyBetween(lastPos, null);
            lastPositions[laneKey] = nextPos;

            card.ColumnId = fallbackTarget.Id;
            card.Position = nextPos;
            card.ColumnEnteredAt = now;

            if (fallbackTarget.Stage == ColumnStage.Done)
            {
                card.CompletedAt ??= now;
            }
            else if (prevColumn?.Stage == ColumnStage.Done)
            {
                card.CompletedAt = null;
                card.Resolution = null;
            }

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = actorUserId,
                    EventType = CardActivityType.Moved,
                    FromColumnId = prevColumn?.Id,
                    ToColumnId = fallbackTarget.Id,
                    FromStage = prevColumn?.Stage,
                    ToStage = fallbackTarget.Stage,
                    Summary = $"Workflow migrated {card.CardKey} to {fallbackTarget.Title}",
                    OccurredAt = now,
                }
            );
        }
    }

    private static List<Guid> ValidateAllowedStatusIds(
        IReadOnlyList<Guid>? requestedIds,
        IReadOnlySet<Guid> activeStatusIds
    )
    {
        if (requestedIds is null || requestedIds.Count == 0)
        {
            return [];
        }

        var distinct = requestedIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Any(id => !activeStatusIds.Contains(id)))
        {
            throw new DomainValidationException(
                "Allowed statuses must belong to active workflow statuses on this project.",
                "Invalid workflow statuses"
            );
        }

        return distinct;
    }

    private async Task<List<Guid>> ValidateWorkItemTypeIdsAsync(
        Guid boardId,
        IReadOnlyList<Guid>? requestedTypeIds,
        CancellationToken cancellationToken
    )
    {
        if (requestedTypeIds is null || requestedTypeIds.Count == 0)
        {
            return [];
        }

        var distinct = requestedTypeIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var validCount = await dbContext.WorkItemTypes.CountAsync(
            t => t.BoardId == boardId && distinct.Contains(t.Id),
            cancellationToken
        );
        if (validCount != distinct.Count)
        {
            throw new DomainValidationException(
                "Filtered work item types must belong to this project.",
                "Invalid work item types"
            );
        }

        return distinct;
    }

    private static IReadOnlyList<ProjectBoardColumnInput> BuildColumnInputsOrDefault(
        IReadOnlyList<ProjectBoardColumnInput>? requested,
        IReadOnlyList<BoardColumn> activeStatusCols
    )
    {
        if (requested is { Count: > 0 })
        {
            return requested;
        }

        if (activeStatusCols.Count == 0)
        {
            throw new DomainValidationException(
                "Add at least one column mapping an active workflow status.",
                "No columns defined"
            );
        }

        return activeStatusCols
            .Select(c => new ProjectBoardColumnInput(
                c.Title,
                [c.Id],
                c.WipLimit,
                c.EnforceWipLimit,
                c.IsCollapsed
            ))
            .ToList();
    }

    private static void ApplyColumnMappings(
        AppDbContext dbContext,
        ProjectBoard projectBoard,
        IReadOnlyList<ProjectBoardColumnInput> inputs,
        IReadOnlySet<Guid> activeStatusIds
    )
    {
        if (inputs.Count == 0)
        {
            throw new DomainValidationException(
                "A board must contain at least one column.",
                "Invalid board columns"
            );
        }

        var keys = FractionalIndex.GenerateNKeysBetween(null, null, inputs.Count);
        for (var i = 0; i < inputs.Count; i++)
        {
            var colInput = inputs[i];
            if (string.IsNullOrWhiteSpace(colInput.Title))
            {
                throw new DomainValidationException(
                    "Board column title cannot be empty.",
                    "Invalid column title"
                );
            }

            if (colInput.EnforceWipLimit && !colInput.WipLimit.HasValue)
            {
                throw new DomainValidationException(
                    "WIP limit must be set when strict WIP enforcement is enabled.",
                    "Invalid WIP settings"
                );
            }

            var distinctStatusIds = (colInput.MappedStatusIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            if (
                distinctStatusIds.Count == 0
                || distinctStatusIds.Any(id => !activeStatusIds.Contains(id))
            )
            {
                throw new DomainValidationException(
                    $"Column '{colInput.Title.Trim()}' must map at least one active workflow status.",
                    "Invalid column status mapping"
                );
            }

            var colEntity = new ProjectBoardColumn
            {
                Id = Guid.NewGuid(),
                ProjectBoardId = projectBoard.Id,
                Title = colInput.Title.Trim(),
                Position = keys[i],
                WipLimit = colInput.WipLimit,
                EnforceWipLimit = colInput.EnforceWipLimit,
                IsCollapsed = colInput.IsCollapsed,
            };
            dbContext.ProjectBoardColumns.Add(colEntity);

            foreach (var statusId in distinctStatusIds)
            {
                dbContext.ProjectBoardColumnStatuses.Add(
                    new ProjectBoardColumnStatus
                    {
                        ProjectBoardColumnId = colEntity.Id,
                        StatusColumnId = statusId,
                    }
                );
            }
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
