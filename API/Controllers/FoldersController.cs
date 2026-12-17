using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("folders")]
[Authorize]
public sealed class FoldersController(IBoardService boardService) : KanbanControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(BoardFolderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> CreateFolder(
        [FromBody] CreateBoardFolderRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var folder = await boardService.CreateFolderAsync(userId, request, cancellationToken);
            return Created($"/api/folders/{folder.Id}", folder);
        });

    [HttpPut("{folderId:guid}")]
    [ProducesResponseType(typeof(BoardFolderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateFolder(
        Guid folderId,
        [FromBody] UpdateBoardFolderRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.UpdateFolderAsync(userId, folderId, request, cancellationToken))
        );

    [HttpDelete("{folderId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteFolder(Guid folderId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await boardService.DeleteFolderAsync(userId, folderId, cancellationToken);
            return NoContent();
        });
}
