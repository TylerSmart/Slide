using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/views")]
[Authorize]
public sealed class SavedBoardViewsController(ISavedBoardViewService savedBoardViewService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SavedBoardViewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListViews(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await savedBoardViewService.ListViewsAsync(userId, boardId, cancellationToken))
        );

    [HttpPost]
    [ProducesResponseType(typeof(SavedBoardViewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateView(
        Guid boardId,
        [FromBody] CreateSavedBoardViewRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await savedBoardViewService.CreateViewAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/views/{dto.Id}", dto);
        });

    [HttpPut("{viewId:guid}")]
    [ProducesResponseType(typeof(SavedBoardViewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateView(
        Guid boardId,
        Guid viewId,
        [FromBody] UpdateSavedBoardViewRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await savedBoardViewService.UpdateViewAsync(
                    userId,
                    boardId,
                    viewId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{viewId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteView(
        Guid boardId,
        Guid viewId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await savedBoardViewService.DeleteViewAsync(userId, boardId, viewId, cancellationToken);
            return NoContent();
        });
}
