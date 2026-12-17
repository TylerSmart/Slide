using App.Core.Boards;
using App.Core.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("templates")]
[Authorize]
public sealed class TemplatesController(ITemplateService templateService) : KanbanControllerBase
{
    [HttpGet("boards")]
    [ProducesResponseType(typeof(IReadOnlyList<BoardTemplateDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListBoardTemplates(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await templateService.ListBoardTemplatesAsync(userId, cancellationToken))
        );

    [HttpPost("boards/from-board/{boardId:guid}")]
    [ProducesResponseType(typeof(BoardTemplateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> SaveBoardAsTemplate(
        Guid boardId,
        [FromBody] SaveBoardAsTemplateRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await templateService.SaveBoardAsTemplateAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/templates/boards/{dto.Id}", dto);
        });

    [HttpPost("boards/instantiate")]
    [ProducesResponseType(typeof(BoardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateBoardFromTemplate(
        [FromBody] CreateBoardFromTemplateRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await templateService.CreateBoardFromTemplateAsync(
                userId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{dto.Id}", dto);
        });

    [HttpDelete("boards/{templateId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteBoardTemplate(
        Guid templateId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await templateService.DeleteBoardTemplateAsync(userId, templateId, cancellationToken);
            return NoContent();
        });
}
