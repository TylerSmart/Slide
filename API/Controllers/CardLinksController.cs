using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/cards/{cardId:guid}/links")]
[Authorize]
public sealed class CardLinksController(ICardCollaborationService collaborationService)
    : KanbanControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CardLinkViewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateLink(
        Guid boardId,
        Guid cardId,
        [FromBody] CreateCardLinkRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await collaborationService.CreateLinkAsync(
                userId,
                boardId,
                cardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{cardId}/links/{dto.Id}", dto);
        });

    [HttpDelete("{linkId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteLink(
        Guid boardId,
        Guid cardId,
        Guid linkId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await collaborationService.DeleteLinkAsync(
                userId,
                boardId,
                cardId,
                linkId,
                cancellationToken
            );
            return NoContent();
        });
}
