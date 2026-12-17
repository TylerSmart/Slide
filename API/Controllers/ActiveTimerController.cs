using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("time-entries")]
[Authorize]
public sealed class ActiveTimerController(ITimeTrackingService timeTrackingService)
    : KanbanControllerBase
{
    [HttpGet("active")]
    [ProducesResponseType(typeof(ActiveTimerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> GetActiveTimer(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var active = await timeTrackingService.GetActiveTimerAsync(userId, cancellationToken);
            return active is null ? NoContent() : Ok(active);
        });
}
