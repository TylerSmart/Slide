using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/labels")]
[Authorize]
public sealed class BoardLabelsController(IBoardService boardService) : KanbanControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(BoardLabelDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateLabel(
        Guid boardId,
        [FromBody] CreateBoardLabelRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var label = await boardService.CreateLabelAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/labels/{label.Id}", label);
        });

    [HttpPut("{labelId:guid}")]
    [ProducesResponseType(typeof(BoardLabelDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateLabel(
        Guid boardId,
        Guid labelId,
        [FromBody] UpdateBoardLabelRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.UpdateLabelAsync(
                    userId,
                    boardId,
                    labelId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPut("reorder")]
    [ProducesResponseType(typeof(IReadOnlyList<BoardLabelDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ReorderLabels(
        Guid boardId,
        [FromBody] ReorderBoardLabelsRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.ReorderLabelsAsync(userId, boardId, request, cancellationToken))
        );

    [HttpDelete("{labelId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteLabel(
        Guid boardId,
        Guid labelId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await boardService.DeleteLabelAsync(userId, boardId, labelId, cancellationToken);
            return NoContent();
        });
}
