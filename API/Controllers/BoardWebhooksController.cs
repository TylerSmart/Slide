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

    [HttpGet("deliveries")]
    [ProducesResponseType(typeof(IReadOnlyList<BoardWebhookDeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListDeliveries(
        Guid boardId,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(await webhookService.ListDeliveriesAsync(userId, boardId, limit, cancellationToken))
        );

    [HttpPost("deliveries/{deliveryId:guid}/replay")]
    [ProducesResponseType(typeof(BoardWebhookDeliveryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ReplayDelivery(
        Guid boardId,
        Guid deliveryId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await webhookService.ReplayDeliveryAsync(
                    userId,
                    boardId,
                    deliveryId,
                    cancellationToken
                )
            )
        );

    [HttpGet("inbound")]
    [ProducesResponseType(typeof(IReadOnlyList<BoardInboundWebhookDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListInbound(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await webhookService.ListInboundWebhooksAsync(userId, boardId, cancellationToken))
        );

    [HttpPost("inbound")]
    [ProducesResponseType(typeof(CreatedBoardInboundWebhookDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateInbound(
        Guid boardId,
        [FromBody] CreateBoardInboundWebhookRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var created = await webhookService.CreateInboundWebhookAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/webhooks/inbound/{created.Webhook.Id}", created);
        });

    [HttpDelete("inbound/{inboundWebhookId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteInbound(
        Guid boardId,
        Guid inboundWebhookId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await webhookService.DeleteInboundWebhookAsync(
                userId,
                boardId,
                inboundWebhookId,
                cancellationToken
            );
            return NoContent();
        });
}
