using System.Text;
using App.Core.Boards;
using App.Core.Portability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards")]
[Authorize]
public sealed class BoardPortabilityController(IBoardPortabilityService portabilityService)
    : KanbanControllerBase
{
    [HttpGet("{boardId:guid}/export/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ExportJson(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var file = await portabilityService.ExportJsonAsync(userId, boardId, cancellationToken);
            return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
        });

    [HttpGet("{boardId:guid}/export/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ExportCsv(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var file = await portabilityService.ExportCsvAsync(userId, boardId, cancellationToken);
            return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
        });

    [HttpGet("{boardId:guid}/export/markdown")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ExportMarkdown(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var file = await portabilityService.ExportMarkdownAsync(
                userId,
                boardId,
                cancellationToken
            );
            return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
        });

    [HttpPost("import/json")]
    [ProducesResponseType(typeof(BoardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ImportJson(
        [FromBody] ImportBoardJsonRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await portabilityService.ImportJsonAsync(userId, request, cancellationToken);
            return Created($"/api/boards/{dto.Id}", dto);
        });

    [HttpPost("{boardId:guid}/import/csv")]
    [ProducesResponseType(typeof(CsvImportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ImportCsv(
        Guid boardId,
        [FromBody] ImportBoardCsvRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await portabilityService.ImportCsvAsync(userId, boardId, request, cancellationToken))
        );
}
