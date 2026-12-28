using System.ComponentModel;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerToolType]
public sealed class BoardMcpTools(IBoardService boardService, IUserContext userContext)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerTool(
        Name = "list_boards",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List Kanban boards accessible to the authenticated user.")]
    public Task<CallToolResult> ListBoardsAsync(
        [Description("Include archived boards (default false)")] bool includeArchived = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            var boards = await boardService.ListBoardsAsync(
                CurrentUserId,
                includeArchived,
                cancellationToken
            );
            return McpAuthorizationGuard.FilterAllowedBoards(userContext, boards, b => b.Id);
        });

    [McpServerTool(
        Name = "get_board",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch full board details including columns, swimlanes, labels, custom fields, saved views, and cards."
    )]
    public Task<CallToolResult> GetBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Include archived cards (default false)")] bool includeArchivedCards = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                includeArchivedCards,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "create_board",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Create a new Kanban board with default columns.")]
    public Task<CallToolResult> CreateBoardAsync(
        [Description("Board title (max 160 chars)")] string title,
        [Description("Optional description")] string? description = null,
        [Description("Optional 2-10 char uppercase key prefix (e.g. SLD)")]
            string? keyPrefix = null,
        [Description("Optional Material icon name")] string? icon = null,
        [Description("Optional hex accent color (e.g. #2563eb)")] string? accentColor = null,
        [Description("Optional folder ID (Guid)")] Guid? folderId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (userContext.AllowedBoardIds is { Count: > 0 })
            {
                throw new ForbiddenException("Board-scoped tokens cannot create new boards.");
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Board title cannot be empty.",
                    "Invalid title"
                );
            }

            return await boardService.CreateBoardAsync(
                CurrentUserId,
                new CreateBoardRequest(
                    title.Trim(),
                    description,
                    keyPrefix,
                    icon,
                    accentColor,
                    FolderId: folderId
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_board",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Partially update board metadata (title, description, keyPrefix, icon, accentColor) while preserving unspecified fields."
    )]
    public Task<CallToolResult> UpdateBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Optional updated board title")] string? title = null,
        [Description("Optional updated description")] string? description = null,
        [Description("Clear existing description when true")] bool clearDescription = false,
        [Description("Optional updated 2-10 char uppercase key prefix")] string? keyPrefix = null,
        [Description("Optional updated Material icon name")] string? icon = null,
        [Description("Optional updated hex accent color")] string? accentColor = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (title is not null && string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Board title cannot be whitespace.",
                    "Invalid title"
                );
            }

            var existing = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );

            return await boardService.UpdateBoardAsync(
                CurrentUserId,
                boardId,
                new UpdateBoardRequest(
                    string.IsNullOrWhiteSpace(title) ? existing.Title : title.Trim(),
                    clearDescription ? null : (description ?? existing.Description),
                    keyPrefix ?? existing.KeyPrefix,
                    icon ?? existing.Icon,
                    accentColor ?? existing.AccentColor,
                    existing.BackgroundType,
                    existing.BackgroundValue,
                    existing.DefaultCardDensity,
                    existing.FeatureSettings,
                    existing.TimeZoneId
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "archive_board",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Archive a board safely without deleting its data.")]
    public Task<CallToolResult> ArchiveBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.ArchiveBoardAsync(CurrentUserId, boardId, cancellationToken);
        });

    [McpServerTool(
        Name = "restore_board",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Restore an archived board back to active status.")]
    public Task<CallToolResult> RestoreBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.RestoreBoardAsync(CurrentUserId, boardId, cancellationToken);
        });

    [McpServerTool(
        Name = "delete_board",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Permanently delete a board and all its columns, cards, and attachments.")]
    public Task<CallToolResult> DeleteBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            await boardService.DeleteBoardPermanentlyAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
            return new { deleted = true, boardId };
        });

    [McpServerTool(
        Name = "create_column",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Add a new column to a board.")]
    public Task<CallToolResult> CreateColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column title (max 120 chars)")] string title,
        [Description("Semantic column stage: Backlog, Active, or Done")]
            ColumnStage stage = ColumnStage.Active,
        [Description("Optional hex color")] string? color = null,
        [Description("Optional Material icon")] string? icon = null,
        [Description("Optional WIP card limit (>= 1)")] int? wipLimit = null,
        [Description("Reject moves exceeding WIP limit when true")] bool enforceWipLimit = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Column title cannot be empty.",
                    "Invalid title"
                );
            }

            return await boardService.CreateColumnAsync(
                CurrentUserId,
                boardId,
                new CreateBoardColumnRequest(
                    title.Trim(),
                    stage,
                    color,
                    icon,
                    wipLimit,
                    enforceWipLimit
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_column",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Partially update a board column while preserving unspecified settings.")]
    public Task<CallToolResult> UpdateColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column unique ID (Guid)")] Guid columnId,
        [Description("Optional updated column title")] string? title = null,
        [Description("Optional updated semantic stage")] ColumnStage? stage = null,
        [Description("Optional hex color")] string? color = null,
        [Description("Optional Material icon")] string? icon = null,
        [Description("Optional WIP limit (>= 1)")] int? wipLimit = null,
        [Description("Clear existing WIP limit when true")] bool clearWipLimit = false,
        [Description("Optional enforceWipLimit flag")] bool? enforceWipLimit = null,
        [Description("Optional collapsed state")] bool? isCollapsed = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );
            var existing =
                board.Columns.FirstOrDefault(c => c.Id == columnId)
                ?? throw new NotFoundException(
                    $"Column '{columnId}' was not found on board '{boardId}'."
                );

            return await boardService.UpdateColumnAsync(
                CurrentUserId,
                boardId,
                columnId,
                new UpdateBoardColumnRequest(
                    string.IsNullOrWhiteSpace(title) ? existing.Title : title.Trim(),
                    stage ?? existing.Stage,
                    color ?? existing.Color,
                    icon ?? existing.Icon,
                    clearWipLimit ? null : (wipLimit ?? existing.WipLimit),
                    enforceWipLimit ?? existing.EnforceWipLimit,
                    isCollapsed ?? existing.IsCollapsed
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "move_column",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Reorder a board column relative to neighboring columns.")]
    public Task<CallToolResult> MoveColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column unique ID (Guid)")] Guid columnId,
        [Description("Optional column ID to place before")] Guid? beforeColumnId = null,
        [Description("Optional column ID to place after")] Guid? afterColumnId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.MoveColumnAsync(
                CurrentUserId,
                boardId,
                columnId,
                new MoveBoardColumnRequest(beforeColumnId, afterColumnId),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "archive_column",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Archive a column on a board.")]
    public Task<CallToolResult> ArchiveColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column unique ID (Guid)")] Guid columnId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.ArchiveColumnAsync(
                CurrentUserId,
                boardId,
                columnId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "restore_column",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Restore an archived column on a board.")]
    public Task<CallToolResult> RestoreColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column unique ID (Guid)")] Guid columnId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.RestoreColumnAsync(
                CurrentUserId,
                boardId,
                columnId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_column",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Permanently delete a column from a board.")]
    public Task<CallToolResult> DeleteColumnAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Column unique ID (Guid)")] Guid columnId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            await boardService.DeleteColumnPermanentlyAsync(
                CurrentUserId,
                boardId,
                columnId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                columnId,
            };
        });

    [McpServerTool(
        Name = "create_swimlane",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Create a horizontal swimlane on a board.")]
    public Task<CallToolResult> CreateSwimlaneAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Swimlane title (max 120 chars)")] string title,
        [Description("Optional hex color")] string? color = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Swimlane title cannot be empty.",
                    "Invalid title"
                );
            }

            return await boardService.CreateSwimlaneAsync(
                CurrentUserId,
                boardId,
                new CreateBoardSwimlaneRequest(title.Trim(), color),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_swimlane",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Partially update a board swimlane.")]
    public Task<CallToolResult> UpdateSwimlaneAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Swimlane unique ID (Guid)")] Guid swimlaneId,
        [Description("Optional updated title")] string? title = null,
        [Description("Optional hex color")] string? color = null,
        [Description("Optional collapsed state")] bool? isCollapsed = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );
            var existing =
                board.Swimlanes.FirstOrDefault(s => s.Id == swimlaneId)
                ?? throw new NotFoundException(
                    $"Swimlane '{swimlaneId}' was not found on board '{boardId}'."
                );

            return await boardService.UpdateSwimlaneAsync(
                CurrentUserId,
                boardId,
                swimlaneId,
                new UpdateBoardSwimlaneRequest(
                    string.IsNullOrWhiteSpace(title) ? existing.Title : title.Trim(),
                    color ?? existing.Color,
                    isCollapsed ?? existing.IsCollapsed
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "archive_swimlane",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Archive a swimlane on a board.")]
    public Task<CallToolResult> ArchiveSwimlaneAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Swimlane unique ID (Guid)")] Guid swimlaneId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.ArchiveSwimlaneAsync(
                CurrentUserId,
                boardId,
                swimlaneId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "restore_swimlane",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Restore an archived swimlane on a board.")]
    public Task<CallToolResult> RestoreSwimlaneAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Swimlane unique ID (Guid)")] Guid swimlaneId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await boardService.RestoreSwimlaneAsync(
                CurrentUserId,
                boardId,
                swimlaneId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_swimlane",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Permanently delete a swimlane from a board.")]
    public Task<CallToolResult> DeleteSwimlaneAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Swimlane unique ID (Guid)")] Guid swimlaneId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            await boardService.DeleteSwimlanePermanentlyAsync(
                CurrentUserId,
                boardId,
                swimlaneId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                swimlaneId,
            };
        });

    [McpServerTool(
        Name = "create_label",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Create a colored label on a board.")]
    public Task<CallToolResult> CreateLabelAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Label name (max 60 chars)")] string name,
        [Description("Hex color (default #2563eb)")] string color = "#2563eb",
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new DomainValidationException("Label name cannot be empty.", "Invalid name");
            }

            return await boardService.CreateLabelAsync(
                CurrentUserId,
                boardId,
                new CreateBoardLabelRequest(name.Trim(), color),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_label",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Update an existing board label name and color.")]
    public Task<CallToolResult> UpdateLabelAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Label unique ID (Guid)")] Guid labelId,
        [Description("Updated label name")] string name,
        [Description("Updated hex color")] string color,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new DomainValidationException("Label name cannot be empty.", "Invalid name");
            }

            return await boardService.UpdateLabelAsync(
                CurrentUserId,
                boardId,
                labelId,
                new UpdateBoardLabelRequest(name.Trim(), color),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_label",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Delete a label from a board.")]
    public Task<CallToolResult> DeleteLabelAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Label unique ID (Guid)")] Guid labelId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            await boardService.DeleteLabelAsync(CurrentUserId, boardId, labelId, cancellationToken);
            return new
            {
                deleted = true,
                boardId,
                labelId,
            };
        });
}
