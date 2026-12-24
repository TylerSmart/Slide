using System.ComponentModel;
using App.Core.Analytics;
using App.Core.Interfaces;
using App.Core.Workspace;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerToolType]
public sealed class WorkspaceAnalyticsMcpTools(
    IWorkspaceQueryService workspaceQueryService,
    IBoardAnalyticsService analyticsService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerTool(
        Name = "search_workspace",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Search across accessible Slide boards, card keys, titles, descriptions, checklist items, comments, and custom fields."
    )]
    public Task<CallToolResult> SearchWorkspaceAsync(
        [Description("Search query string")] string? query = null,
        [Description("Optional board ID filter (Guid)")] Guid? boardId = null,
        [Description("Max results per category (default 30)")] int limit = 30,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await workspaceQueryService.SearchAsync(
                CurrentUserId,
                query,
                boardId,
                limit,
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "get_my_focus",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch the user's cross-board My Focus workbench grouped into Overdue, Due Today, Upcoming, and In Progress cards, plus any active timer."
    )]
    public Task<CallToolResult> GetMyFocusAsync(
        [Description("Client timezone offset from UTC in minutes (default 0)")]
            int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await workspaceQueryService.GetMyFocusAsync(
                CurrentUserId,
                timezoneOffsetMinutes,
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "get_board_analytics",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Compute flow analytics for a board: cycle time, lead time, weekly throughput, CFD points, and column WIP distribution."
    )]
    public Task<CallToolResult> GetBoardAnalyticsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Lookback window in days: e.g. 7, 30, 90 (default 30)")] int windowDays = 30,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await analyticsService.GetBoardAnalyticsAsync(
                CurrentUserId,
                boardId,
                windowDays,
                cancellationToken
            )
        );
}
