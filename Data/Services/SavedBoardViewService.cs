using System.Text.Json;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class SavedBoardViewService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier
) : ISavedBoardViewService
{
    private static readonly HashSet<string> AllowedViewModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "board",
        "list",
        "calendar",
        "tree",
        "timeline",
        "analytics",
    };

    public async Task<IReadOnlyList<SavedBoardViewDto>> ListViewsAsync(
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

        var views = await dbContext
            .SavedBoardViews.AsNoTracking()
            .Include(v => v.CreatedByUser)
            .Where(v => v.BoardId == boardId && (v.IsShared || v.CreatedByUserId == userId))
            .ToListAsync(cancellationToken);

        return views
            .OrderByDescending(v => v.IsDefault)
            .ThenByDescending(v => v.IsShared)
            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => MapView(v, v.CreatedByUser?.Username ?? "Unknown"))
            .ToList();
    }

    public async Task<SavedBoardViewDto> CreateViewAsync(
        Guid userId,
        Guid boardId,
        CreateSavedBoardViewRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Saved view name cannot be empty.",
                "Invalid view name"
            );
        }

        var normalizedMode = NormalizeViewMode(request.ViewMode);
        var normalizedFilterJson = ValidateFilterJson(request.FilterJson);

        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        if (request.IsShared && membership.Role > BoardRole.Editor)
        {
            throw new ForbiddenException(
                "Only board owners and editors can create shared board views."
            );
        }

        if (request.IsDefault && !request.IsShared)
        {
            throw new DomainValidationException(
                "Only shared board views can be set as the default view for everyone.",
                "Invalid default view"
            );
        }

        if (request.IsDefault)
        {
            await ClearDefaultViewsAsync(boardId, exceptViewId: null, cancellationToken);
        }

        var view = new SavedBoardView
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            CreatedByUserId = userId,
            Name = request.Name.Trim(),
            ViewMode = normalizedMode,
            FilterJson = normalizedFilterJson,
            IsShared = request.IsShared,
            IsDefault = request.IsDefault,
        };

        dbContext.SavedBoardViews.Add(view);
        await dbContext.SaveChangesAsync(cancellationToken);

        var username =
            await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Unknown";

        if (view.IsShared)
        {
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                view.Id,
                userId,
                includePublicShare: false,
                detail: $"Added shared view {view.Name}",
                cancellationToken
            );
        }

        return MapView(view, username);
    }

    public async Task<SavedBoardViewDto> UpdateViewAsync(
        Guid userId,
        Guid boardId,
        Guid viewId,
        UpdateSavedBoardViewRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Saved view name cannot be empty.",
                "Invalid view name"
            );
        }

        var normalizedMode = NormalizeViewMode(request.ViewMode);
        var normalizedFilterJson = ValidateFilterJson(request.FilterJson);

        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var view =
            await dbContext
                .SavedBoardViews.Include(v => v.CreatedByUser)
                .FirstOrDefaultAsync(v => v.Id == viewId && v.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Saved view '{viewId}' was not found.");

        var canManageSharedView = view.IsShared && membership.Role <= BoardRole.Editor;
        if (
            view.CreatedByUserId != userId
            && membership.Role != BoardRole.Owner
            && !canManageSharedView
        )
        {
            throw new ForbiddenException("You do not have permission to edit this saved view.");
        }

        if (request.IsShared && membership.Role > BoardRole.Editor)
        {
            throw new ForbiddenException(
                "Only board owners and editors can share saved views with the board."
            );
        }

        if (request.IsDefault && !request.IsShared)
        {
            throw new DomainValidationException(
                "Only shared board views can be set as the default view for everyone.",
                "Invalid default view"
            );
        }

        if (request.IsDefault)
        {
            await ClearDefaultViewsAsync(boardId, exceptViewId: view.Id, cancellationToken);
        }

        var wasShared = view.IsShared;
        var wasDefault = view.IsDefault;
        view.Name = request.Name.Trim();
        view.ViewMode = normalizedMode;
        view.FilterJson = normalizedFilterJson;
        view.IsShared = request.IsShared;
        view.IsDefault = request.IsShared && request.IsDefault;

        await dbContext.SaveChangesAsync(cancellationToken);

        if (wasShared || view.IsShared || wasDefault != view.IsDefault)
        {
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                view.Id,
                userId,
                includePublicShare: false,
                detail: $"Updated shared view {view.Name}",
                cancellationToken
            );
        }

        return MapView(view, view.CreatedByUser?.Username ?? "Unknown");
    }

    public async Task DeleteViewAsync(
        Guid userId,
        Guid boardId,
        Guid viewId,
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

        var view =
            await dbContext.SavedBoardViews.FirstOrDefaultAsync(
                v => v.Id == viewId && v.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Saved view '{viewId}' was not found.");

        if (view.CreatedByUserId != userId && membership.Role != BoardRole.Owner)
        {
            throw new ForbiddenException("You do not have permission to delete this saved view.");
        }

        var wasShared = view.IsShared;
        var viewName = view.Name;
        dbContext.SavedBoardViews.Remove(view);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (wasShared)
        {
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                viewId,
                userId,
                includePublicShare: false,
                detail: $"Deleted shared view {viewName}",
                cancellationToken
            );
        }
    }

    private static string NormalizeViewMode(string viewMode)
    {
        var trimmed = viewMode?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!AllowedViewModes.Contains(trimmed))
        {
            throw new DomainValidationException(
                "View mode must be 'board', 'list', 'calendar', 'tree', 'timeline', or 'analytics'.",
                "Invalid view mode"
            );
        }

        return trimmed;
    }

    private async Task ClearDefaultViewsAsync(
        Guid boardId,
        Guid? exceptViewId,
        CancellationToken cancellationToken
    )
    {
        var existingDefaults = await dbContext
            .SavedBoardViews.Where(v =>
                v.BoardId == boardId
                && v.IsDefault
                && (!exceptViewId.HasValue || v.Id != exceptViewId.Value)
            )
            .ToListAsync(cancellationToken);

        foreach (var existing in existingDefaults)
        {
            existing.IsDefault = false;
        }
    }

    private static string ValidateFilterJson(string filterJson)
    {
        if (string.IsNullOrWhiteSpace(filterJson))
        {
            return "{}";
        }

        try
        {
            using var doc = JsonDocument.Parse(filterJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new DomainValidationException(
                    "Filter configuration must be a JSON object.",
                    "Invalid filter payload"
                );
            }

            return filterJson.Trim();
        }
        catch (JsonException)
        {
            throw new DomainValidationException(
                "Filter configuration must be valid JSON.",
                "Invalid filter JSON"
            );
        }
    }

    private static SavedBoardViewDto MapView(SavedBoardView view, string createdByUsername) =>
        new(
            view.Id,
            view.BoardId,
            view.CreatedByUserId,
            createdByUsername,
            view.Name,
            view.ViewMode,
            view.FilterJson,
            view.IsShared,
            view.CreatedAt,
            view.ModifiedAt,
            view.IsDefault
        );
}
