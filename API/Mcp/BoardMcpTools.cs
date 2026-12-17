using System.ComponentModel;
using System.Security.Claims;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerToolType]
public sealed class BoardMcpTools(
    IBoardService boardService,
    ICardService cardService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerTool(Name = "list_boards", ReadOnly = true)]
    [Description("List Kanban boards accessible to the authenticated user.")]
    public Task<CallToolResult> ListBoardsAsync(
        [Description("Include archived boards (default false)")] bool includeArchived = false,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
                await boardService.ListBoardsAsync(
                    CurrentUserId,
                    includeArchived,
                    cancellationToken
                )
        );
    }

    [McpServerTool(Name = "create_board")]
    [Description("Create a new Kanban board with default columns and labels.")]
    public Task<CallToolResult> CreateBoardAsync(
        [Description("Board title (max 160 chars)")] string title,
        [Description("Optional description")] string? description = null,
        [Description("Optional 2-10 char uppercase key prefix (e.g. SLD)")]
            string? keyPrefix = null,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
            {
                if (string.IsNullOrWhiteSpace(title))
                {
                    throw new DomainValidationException(
                        "Board title cannot be empty.",
                        "Invalid title"
                    );
                }

                return await boardService.CreateBoardAsync(
                    CurrentUserId,
                    new CreateBoardRequest(title.Trim(), description, keyPrefix),
                    cancellationToken
                );
            }
        );
    }

    [McpServerTool(Name = "get_board", ReadOnly = true)]
    [Description(
        "Fetch full board details including columns, swimlanes, labels, and active cards."
    )]
    public Task<CallToolResult> GetBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Include archived cards (default false)")] bool includeArchivedCards = false,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
                await boardService.GetBoardAsync(
                    CurrentUserId,
                    boardId,
                    includeArchivedCards,
                    cancellationToken
                )
        );
    }

    [McpServerTool(Name = "create_card")]
    [Description("Create a new card in a specified board and column.")]
    public Task<CallToolResult> CreateCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Target column ID (Guid)")] Guid columnId,
        [Description("Card title (max 300 chars)")] string title,
        [Description("Optional Markdown description")] string? descriptionMarkdown = null,
        [Description("Optional swimlane ID (Guid)")] Guid? swimlaneId = null,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
            {
                if (string.IsNullOrWhiteSpace(title))
                {
                    throw new DomainValidationException(
                        "Card title cannot be empty.",
                        "Invalid title"
                    );
                }

                return await cardService.CreateCardAsync(
                    CurrentUserId,
                    boardId,
                    new CreateCardRequest(columnId, swimlaneId, title.Trim(), descriptionMarkdown),
                    cancellationToken
                );
            }
        );
    }

    [McpServerTool(Name = "move_card")]
    [Description("Move a card to a target column, optional swimlane, or relative card position.")]
    public Task<CallToolResult> MoveCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Target column ID (Guid)")] Guid targetColumnId,
        [Description("Optional target swimlane ID (Guid)")] Guid? targetSwimlaneId = null,
        [Description("Optional preceding card ID for ordering")] Guid? beforeCardId = null,
        [Description("Optional following card ID for ordering")] Guid? afterCardId = null,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
                await cardService.MoveCardAsync(
                    CurrentUserId,
                    boardId,
                    cardId,
                    new MoveCardRequest(
                        targetColumnId,
                        targetSwimlaneId,
                        beforeCardId,
                        afterCardId
                    ),
                    cancellationToken
                )
        );
    }

    [McpServerTool(Name = "archive_card")]
    [Description("Archive an active card by ID.")]
    public Task<CallToolResult> ArchiveCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        ClaimsPrincipal? user = null,
        CancellationToken cancellationToken = default
    )
    {
        return McpToolResultHelper.ExecuteAsync(
            user,
            async () =>
                await cardService.ArchiveCardAsync(
                    CurrentUserId,
                    boardId,
                    cardId,
                    cancellationToken
                )
        );
    }
}
