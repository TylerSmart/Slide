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
        {
            if (boardId is Guid bid && bid != Guid.Empty)
            {
                McpAuthorizationGuard.RequireBoardAllowed(userContext, bid);
            }

            var result = await workspaceQueryService.SearchAsync(
                CurrentUserId,
                query,
                boardId,
                limit,
                cancellationToken
            );

            return new GlobalSearchResultDto(
                McpAuthorizationGuard.FilterAllowedBoards(userContext, result.Boards, b => b.Id),
                McpAuthorizationGuard.FilterAllowedBoards(userContext, result.Cards, c => c.BoardId)
            );
        });

    [McpServerTool(
        Name = "get_my_focus",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch the user's cross-board My Focus workbench grouped into Today's Plan, Overdue, Due Today, Upcoming, In Progress, and Backlog cards, plus any active timer."
    )]
    public Task<CallToolResult> GetMyFocusAsync(
        [Description("Client timezone offset from UTC in minutes (default 0)")]
            int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            var focus = await workspaceQueryService.GetMyFocusAsync(
                CurrentUserId,
                timezoneOffsetMinutes,
                cancellationToken
            );

            var allowed = userContext.AllowedBoardIds;
            if (allowed is null || allowed.Count == 0)
            {
                return focus;
            }

            var timer =
                focus.ActiveTimer is not null && allowed.Contains(focus.ActiveTimer.BoardId)
                    ? focus.ActiveTimer
                    : null;

            return new MyFocusResponseDto(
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
        });

    [McpServerTool(
        Name = "get_board_analytics",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Compute flow analytics for a board: cycle time, lead time, flow efficiency, 85th SLE, aging WIP, epic burnup, weekly throughput, CFD points, and column WIP distribution."
    )]
    public Task<CallToolResult> GetBoardAnalyticsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Lookback window in days: e.g. 7, 30, 90 (default 30)")] int windowDays = 30,
        [Description("Optional sub-board ID filter (Guid)")] Guid? projectBoardId = null,
        [Description("Optional work item type ID filter (Guid)")] Guid? workItemTypeId = null,
        [Description("Optional assignee user ID filter (Guid)")] Guid? assigneeId = null,
        [Description("Optional label ID filter (Guid)")] Guid? labelId = null,
        [Description("Exclude Saturday/Sunday hours from dwell/cycle/lead times")]
            bool excludeWeekends = false,
        [Description("Subtract historical pre-window Done counts from CFD")]
            bool windowRelativeCfd = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await analyticsService.GetBoardAnalyticsAsync(
                CurrentUserId,
                boardId,
                new BoardAnalyticsQuery(
                    WindowDays: windowDays,
                    ProjectBoardId: projectBoardId,
                    WorkItemTypeId: workItemTypeId,
                    AssigneeId: assigneeId,
                    LabelId: labelId,
                    ExcludeWeekends: excludeWeekends,
                    WindowRelativeCfd: windowRelativeCfd
                ),
                cancellationToken
            );
        });
}
