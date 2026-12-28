using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/cards/{cardId:guid}/time-entries")]
[Authorize]
public sealed class CardTimeEntriesController(ITimeTrackingService timeTrackingService)
    : KanbanControllerBase
{
    [HttpPost("start")]
    [ProducesResponseType(typeof(CardTimeEntryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> StartTimer(
        Guid boardId,
        Guid cardId,
        [FromBody] StartTimerRequest? request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var entry = await timeTrackingService.StartTimerAsync(
                userId,
                boardId,
                cardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{cardId}/time-entries/{entry.Id}", entry);
        });

    [HttpPost("{entryId:guid}/stop")]
    [ProducesResponseType(typeof(CardTimeEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> StopTimer(
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await timeTrackingService.StopTimerAsync(
                    userId,
                    boardId,
                    cardId,
                    entryId,
                    cancellationToken
                )
            )
        );

    [HttpPost("manual")]
    [ProducesResponseType(typeof(CardTimeEntryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> LogManualTime(
        Guid boardId,
        Guid cardId,
        [FromBody] CreateManualTimeEntryRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var entry = await timeTrackingService.LogManualTimeAsync(
                userId,
                boardId,
                cardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{cardId}/time-entries/{entry.Id}", entry);
        });

    [HttpPut("{entryId:guid}")]
    [ProducesResponseType(typeof(CardTimeEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateTimeEntry(
        Guid boardId,
        Guid cardId,
        Guid entryId,
        [FromBody] UpdateTimeEntryRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await timeTrackingService.UpdateTimeEntryAsync(
                    userId,
                    boardId,
                    cardId,
                    entryId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{entryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteTimeEntry(
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await timeTrackingService.DeleteTimeEntryAsync(
                userId,
                boardId,
                cardId,
                entryId,
                cancellationToken
            );
            return NoContent();
        });
}
