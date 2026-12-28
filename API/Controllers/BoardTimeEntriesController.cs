using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/time-entries")]
[Authorize]
public sealed class BoardTimeEntriesController(ITimeTrackingService timeTrackingService)
    : KanbanControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType(typeof(BoardTimeSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetSummary(
        Guid boardId,
        [FromQuery] int? days = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await timeTrackingService.GetBoardTimeSummaryAsync(
                    userId,
                    boardId,
                    days,
                    cancellationToken
                )
            )
        );
}
