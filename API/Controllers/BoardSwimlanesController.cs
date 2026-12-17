using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/swimlanes")]
[Authorize]
public sealed class BoardSwimlanesController(IBoardService boardService) : KanbanControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(BoardSwimlaneDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateSwimlane(
        Guid boardId,
        [FromBody] CreateBoardSwimlaneRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var lane = await boardService.CreateSwimlaneAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/swimlanes/{lane.Id}", lane);
        });

    [HttpPut("{swimlaneId:guid}")]
    [ProducesResponseType(typeof(BoardSwimlaneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateSwimlane(
        Guid boardId,
        Guid swimlaneId,
        [FromBody] UpdateBoardSwimlaneRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.UpdateSwimlaneAsync(
                    userId,
                    boardId,
                    swimlaneId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{swimlaneId:guid}/move")]
    [ProducesResponseType(typeof(BoardSwimlaneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> MoveSwimlane(
        Guid boardId,
        Guid swimlaneId,
        [FromBody] MoveBoardSwimlaneRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.MoveSwimlaneAsync(
                    userId,
                    boardId,
                    swimlaneId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{swimlaneId:guid}/archive")]
    [ProducesResponseType(typeof(BoardSwimlaneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ArchiveSwimlane(
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.ArchiveSwimlaneAsync(
                    userId,
                    boardId,
                    swimlaneId,
                    cancellationToken
                )
            )
        );

    [HttpPost("{swimlaneId:guid}/restore")]
    [ProducesResponseType(typeof(BoardSwimlaneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RestoreSwimlane(
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.RestoreSwimlaneAsync(
                    userId,
                    boardId,
                    swimlaneId,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{swimlaneId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteSwimlane(
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await boardService.DeleteSwimlanePermanentlyAsync(
                userId,
                boardId,
                swimlaneId,
                cancellationToken
            );
            return NoContent();
        });
}
