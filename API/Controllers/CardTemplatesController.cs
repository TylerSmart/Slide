using App.Core.Cards;
using App.Core.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/card-templates")]
[Authorize]
public sealed class CardTemplatesController(ITemplateService templateService) : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CardTemplateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListCardTemplates(
        Guid boardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await templateService.ListCardTemplatesAsync(userId, boardId, cancellationToken))
        );

    [HttpPost]
    [ProducesResponseType(typeof(CardTemplateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateCardTemplate(
        Guid boardId,
        [FromBody] CreateCardTemplateRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await templateService.CreateCardTemplateAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/card-templates/{dto.Id}", dto);
        });

    [HttpPut("{templateId:guid}")]
    [ProducesResponseType(typeof(CardTemplateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateCardTemplate(
        Guid boardId,
        Guid templateId,
        [FromBody] UpdateCardTemplateRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await templateService.UpdateCardTemplateAsync(
                    userId,
                    boardId,
                    templateId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{templateId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteCardTemplate(
        Guid boardId,
        Guid templateId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await templateService.DeleteCardTemplateAsync(
                userId,
                boardId,
                templateId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpPost("{templateId:guid}/instantiate")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> InstantiateCardTemplate(
        Guid boardId,
        Guid templateId,
        [FromBody] InstantiateCardTemplateRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await templateService.InstantiateCardTemplateAsync(
                userId,
                boardId,
                templateId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{dto.Id}", dto);
        });
}
