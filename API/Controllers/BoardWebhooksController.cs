using App.Core.Automations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/webhooks")]
[Authorize]
public sealed class BoardWebhooksController(IBoardWebhookService webhookService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BoardWebhookDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListWebhooks(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await webhookService.ListWebhooksAsync(userId, boardId, cancellationToken))
        );

    [HttpPost]
    [ProducesResponseType(typeof(BoardWebhookDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateWebhook(
        Guid boardId,
        [FromBody] CreateBoardWebhookRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await webhookService.CreateWebhookAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/webhooks/{dto.Id}", dto);
        });

    [HttpPut("{webhookId:guid}")]
    [ProducesResponseType(typeof(BoardWebhookDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateWebhook(
        Guid boardId,
        Guid webhookId,
        [FromBody] UpdateBoardWebhookRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await webhookService.UpdateWebhookAsync(
                    userId,
                    boardId,
                    webhookId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{webhookId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteWebhook(
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await webhookService.DeleteWebhookAsync(userId, boardId, webhookId, cancellationToken);
            return NoContent();
        });

    [HttpPost("{webhookId:guid}/test")]
    [ProducesResponseType(typeof(WebhookSendResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> SendTest(
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await webhookService.SendTestAsync(userId, boardId, webhookId, cancellationToken))
        );
}
