using System.ComponentModel;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using App.Core.Portability;
using App.Core.Workspace;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerResourceType]
public sealed class SlideMcpResources(
    IBoardService boardService,
    IWorkspaceQueryService workspaceQueryService,
    IBoardPortabilityService portabilityService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerResource(
        UriTemplate = "slide://boards",
        Name = "boards",
        Title = "Accessible Boards",
        MimeType = "application/json"
    )]
    [Description("JSON list of Kanban boards accessible to the authenticated user.")]
    public Task<TextResourceContents> GetBoardsAsync(
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync(async () =>
        {
            var boards = await boardService.ListBoardsAsync(
                CurrentUserId,
                false,
                cancellationToken
            );
            var filtered = McpAuthorizationGuard.FilterAllowedBoards(
                userContext,
                boards,
                b => b.Id
            );
            return new TextResourceContents
            {
                Uri = "slide://boards",
                MimeType = "application/json",
                Text = McpToolResultHelper.Serialize(filtered),
            };
        });

    [McpServerResource(
        UriTemplate = "slide://boards/{id}",
        Name = "board_detail",
        Title = "Board Detail Snapshot",
        MimeType = "application/json"
    )]
    [Description(
        "Full JSON snapshot of a specific Slide board (columns, swimlanes, labels, custom fields, and cards)."
    )]
    public Task<TextResourceContents> GetBoardDetailAsync(
        [Description("Board unique ID (Guid)")] string id,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync(async () =>
        {
            if (!Guid.TryParse(id, out var boardId))
            {
                throw new DomainValidationException(
                    $"Invalid board ID '{id}'. Expected a valid GUID.",
                    "Invalid board ID"
                );
            }

            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );
            return new TextResourceContents
            {
                Uri = $"slide://boards/{boardId}",
                MimeType = "application/json",
                Text = McpToolResultHelper.Serialize(board),
            };
        });

    [McpServerResource(
        UriTemplate = "slide://boards/{id}/markdown",
        Name = "board_markdown",
        Title = "Board Markdown Export",
        MimeType = "text/markdown"
    )]
    [Description("Clean Markdown digest of a specific Slide board and its cards.")]
    public Task<TextResourceContents> GetBoardMarkdownAsync(
        [Description("Board unique ID (Guid)")] string id,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync(async () =>
        {
            if (!Guid.TryParse(id, out var boardId))
            {
                throw new DomainValidationException(
                    $"Invalid board ID '{id}'. Expected a valid GUID.",
                    "Invalid board ID"
                );
            }

            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var file = await portabilityService.ExportMarkdownAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
            var markdown = file.Content;
            return new TextResourceContents
            {
                Uri = $"slide://boards/{boardId}/markdown",
                MimeType = "text/markdown",
                Text = markdown,
            };
        });

    [McpServerResource(
        UriTemplate = "slide://focus",
        Name = "my_focus",
        Title = "My Focus Workbench",
        MimeType = "application/json"
    )]
    [Description(
        "JSON snapshot of the user's cross-board My Focus workbench (today plan, overdue, due today, upcoming, in-progress, active timer)."
    )]
    public Task<TextResourceContents> GetMyFocusAsync(
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync(async () =>
        {
            var focus = await workspaceQueryService.GetMyFocusAsync(
                CurrentUserId,
                0,
                cancellationToken
            );

            var allowed = userContext.AllowedBoardIds;
            if (allowed is { Count: > 0 })
            {
                var timer =
                    focus.ActiveTimer is not null && allowed.Contains(focus.ActiveTimer.BoardId)
                        ? focus.ActiveTimer
                        : null;
                focus = new MyFocusResponseDto(
                    McpAuthorizationGuard.FilterAllowedBoards(
                        userContext,
                        focus.Overdue,
                        c => c.BoardId
                    ),
                    McpAuthorizationGuard.FilterAllowedBoards(
                        userContext,
                        focus.DueToday,
                        c => c.BoardId
                    ),
                    McpAuthorizationGuard.FilterAllowedBoards(
                        userContext,
                        focus.Upcoming,
                        c => c.BoardId
                    ),
                    McpAuthorizationGuard.FilterAllowedBoards(
                        userContext,
                        focus.InProgressAndOther,
                        c => c.BoardId
                    ),
                    timer,
                    focus.TodayPlan is null
                        ? null
                        : McpAuthorizationGuard.FilterAllowedBoards(
                            userContext,
                            focus.TodayPlan,
                            c => c.BoardId
                        ),
                    focus.InProgress is null
                        ? null
                        : McpAuthorizationGuard.FilterAllowedBoards(
                            userContext,
                            focus.InProgress,
                            c => c.BoardId
                        ),
                    focus.Backlog is null
                        ? null
                        : McpAuthorizationGuard.FilterAllowedBoards(
                            userContext,
                            focus.Backlog,
                            c => c.BoardId
                        )
                );
            }

            return new TextResourceContents
            {
                Uri = "slide://focus",
                MimeType = "application/json",
                Text = McpToolResultHelper.Serialize(focus),
            };
        });
}
