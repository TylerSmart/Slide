using App.Core.Analytics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/analytics")]
[Authorize]
public sealed class BoardAnalyticsController(IBoardAnalyticsService analyticsService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(BoardFlowAnalyticsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetBoardAnalytics(
        Guid boardId,
        [FromQuery] int days = 30,
        [FromQuery] Guid? projectBoardId = null,
        [FromQuery] Guid? workItemTypeId = null,
        [FromQuery] Guid? assigneeId = null,
        [FromQuery] Guid? labelId = null,
        [FromQuery] bool excludeWeekends = false,
        [FromQuery] bool windowRelativeCfd = false,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await analyticsService.GetBoardAnalyticsAsync(
                    userId,
                    boardId,
                    new BoardAnalyticsQuery(
                        WindowDays: days,
                        ProjectBoardId: projectBoardId,
                        WorkItemTypeId: workItemTypeId,
                        AssigneeId: assigneeId,
                        LabelId: labelId,
                        ExcludeWeekends: excludeWeekends,
                        WindowRelativeCfd: windowRelativeCfd
                    ),
                    cancellationToken
                )
            )
        );
}
