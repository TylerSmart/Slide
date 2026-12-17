using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/columns")]
[Authorize]
public sealed class BoardColumnsController(IBoardService boardService) : KanbanControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(BoardColumnDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateColumn(
        Guid boardId,
        [FromBody] CreateBoardColumnRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var col = await boardService.CreateColumnAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/columns/{col.Id}", col);
        });

    [HttpPut("{columnId:guid}")]
    [ProducesResponseType(typeof(BoardColumnDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateColumn(
        Guid boardId,
        Guid columnId,
        [FromBody] UpdateBoardColumnRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.UpdateColumnAsync(
                    userId,
                    boardId,
                    columnId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{columnId:guid}/move")]
    [ProducesResponseType(typeof(BoardColumnDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> MoveColumn(
        Guid boardId,
        Guid columnId,
        [FromBody] MoveBoardColumnRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.MoveColumnAsync(
                    userId,
                    boardId,
                    columnId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{columnId:guid}/archive")]
    [ProducesResponseType(typeof(BoardColumnDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ArchiveColumn(
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.ArchiveColumnAsync(userId, boardId, columnId, cancellationToken))
        );

    [HttpPost("{columnId:guid}/restore")]
    [ProducesResponseType(typeof(BoardColumnDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RestoreColumn(
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.RestoreColumnAsync(userId, boardId, columnId, cancellationToken))
        );

    [HttpDelete("{columnId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteColumn(
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await boardService.DeleteColumnPermanentlyAsync(
                userId,
                boardId,
                columnId,
                cancellationToken
            );
            return NoContent();
        });
}
