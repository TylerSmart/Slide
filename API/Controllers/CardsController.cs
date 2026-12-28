using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/cards")]
[Authorize]
public sealed class CardsController(ICardService cardService) : KanbanControllerBase
{
    [HttpGet("{cardId:guid}")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetCard(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.GetCardAsync(userId, boardId, cardId, cancellationToken))
        );

    [HttpGet("by-key/{cardKey}")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetCardByKey(
        Guid boardId,
        string cardKey,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.GetCardByKeyAsync(userId, boardId, cardKey, cancellationToken))
        );

    [HttpGet("archived")]
    [ProducesResponseType(typeof(IReadOnlyList<CardSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListArchivedCards(
        Guid boardId,
        [FromQuery] int skip = 0,
        [FromQuery] int? take = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
        {
            if (take.HasValue)
            {
                var page = await cardService.ListArchivedCardsPageAsync(
                    userId,
                    boardId,
                    skip,
                    take.Value,
                    cancellationToken
                );
                Response.Headers["X-Total-Count"] = page.TotalCount.ToString();
                Response.Headers["X-Has-More"] = page.HasMore ? "true" : "false";
                return Ok(page.Items);
            }

            var all = await cardService.ListArchivedCardsAsync(userId, boardId, cancellationToken);
            Response.Headers["X-Total-Count"] = all.Count.ToString();
            Response.Headers["X-Has-More"] = "false";
            return Ok(all);
        });

    [HttpGet("{cardId:guid}/activities")]
    [ProducesResponseType(typeof(CardActivitiesPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListCardActivities(
        Guid boardId,
        Guid cardId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.ListCardActivitiesPageAsync(
                    userId,
                    boardId,
                    cardId,
                    skip,
                    take,
                    cancellationToken
                )
            )
        );

    [HttpGet]
    [ProducesResponseType(typeof(ColumnCardsPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListColumnCards(
        Guid boardId,
        [FromQuery] Guid[] columnIds,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] bool excludeExpiredDone = false,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.ListColumnCardsPageAsync(
                    userId,
                    boardId,
                    columnIds,
                    skip,
                    take,
                    sortBy,
                    sortDir,
                    excludeExpiredDone,
                    cancellationToken
                )
            )
        );

    [HttpPost("apply-sort")]
    [ProducesResponseType(typeof(ApplyBoardSortOrderResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ApplyBoardSortOrder(
        Guid boardId,
        [FromBody] ApplyBoardSortOrderRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.ApplyBoardSortOrderAsync(
                    userId,
                    boardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateCard(
        Guid boardId,
        [FromBody] CreateCardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var card = await cardService.CreateCardAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return CreatedAtAction(nameof(GetCard), new { boardId, cardId = card.Id }, card);
        });

    [HttpPut("{cardId:guid}")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateCard(
        Guid boardId,
        Guid cardId,
        [FromBody] UpdateCardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.UpdateCardAsync(
                    userId,
                    boardId,
                    cardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{cardId:guid}/move")]
    [ProducesResponseType(typeof(CardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> MoveCard(
        Guid boardId,
        Guid cardId,
        [FromBody] MoveCardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.MoveCardAsync(userId, boardId, cardId, request, cancellationToken))
        );

    [HttpPost("{cardId:guid}/requeue")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RequeueCardNow(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.RequeueCardNowAsync(userId, boardId, cardId, cancellationToken))
        );

    [HttpPost("{cardId:guid}/flag")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> SetCardFlag(
        Guid boardId,
        Guid cardId,
        [FromBody] SetCardFlagRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.SetCardFlagAsync(
                    userId,
                    boardId,
                    cardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{cardId:guid}/archive")]
    [ProducesResponseType(typeof(CardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ArchiveCard(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.ArchiveCardAsync(userId, boardId, cardId, cancellationToken))
        );

    [HttpPost("{cardId:guid}/restore")]
    [ProducesResponseType(typeof(CardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RestoreCard(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.RestoreCardAsync(userId, boardId, cardId, cancellationToken))
        );

    [HttpDelete("{cardId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteCard(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await cardService.DeleteCardPermanentlyAsync(
                userId,
                boardId,
                cardId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpPost("{cardId:guid}/checklists")]
    [ProducesResponseType(typeof(CardChecklistDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateChecklist(
        Guid boardId,
        Guid cardId,
        [FromBody] CreateChecklistRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var checklist = await cardService.CreateChecklistAsync(
                userId,
                boardId,
                cardId,
                request,
                cancellationToken
            );
            return Created(
                $"/api/boards/{boardId}/cards/{cardId}/checklists/{checklist.Id}",
                checklist
            );
        });

    [HttpPut("{cardId:guid}/checklists/{checklistId:guid}")]
    [ProducesResponseType(typeof(CardChecklistDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateChecklist(
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        [FromBody] UpdateChecklistRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.UpdateChecklistAsync(
                    userId,
                    boardId,
                    cardId,
                    checklistId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{cardId:guid}/checklists/{checklistId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteChecklist(
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await cardService.DeleteChecklistAsync(
                userId,
                boardId,
                cardId,
                checklistId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpPost("{cardId:guid}/checklists/{checklistId:guid}/items")]
    [ProducesResponseType(typeof(CardChecklistItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateChecklistItem(
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        [FromBody] CreateChecklistItemRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var item = await cardService.CreateChecklistItemAsync(
                userId,
                boardId,
                cardId,
                checklistId,
                request,
                cancellationToken
            );
            return Created(
                $"/api/boards/{boardId}/cards/{cardId}/checklists/{checklistId}/items/{item.Id}",
                item
            );
        });

    [HttpPut("{cardId:guid}/checklists/{checklistId:guid}/items/{itemId:guid}")]
    [ProducesResponseType(typeof(CardChecklistItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateChecklistItem(
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        [FromBody] UpdateChecklistItemRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.UpdateChecklistItemAsync(
                    userId,
                    boardId,
                    cardId,
                    checklistId,
                    itemId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{cardId:guid}/checklists/{checklistId:guid}/items/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteChecklistItem(
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await cardService.DeleteChecklistItemAsync(
                userId,
                boardId,
                cardId,
                checklistId,
                itemId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpPost("{cardId:guid}/comments")]
    [ProducesResponseType(typeof(CardCommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateComment(
        Guid boardId,
        Guid cardId,
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var comment = await cardService.CreateCommentAsync(
                userId,
                boardId,
                cardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{cardId}/comments/{comment.Id}", comment);
        });

    [HttpPut("{cardId:guid}/comments/{commentId:guid}")]
    [ProducesResponseType(typeof(CardCommentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateComment(
        Guid boardId,
        Guid cardId,
        Guid commentId,
        [FromBody] UpdateCommentRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await cardService.UpdateCommentAsync(
                    userId,
                    boardId,
                    cardId,
                    commentId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{cardId:guid}/comments/{commentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteComment(
        Guid boardId,
        Guid cardId,
        Guid commentId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await cardService.DeleteCommentAsync(
                userId,
                boardId,
                cardId,
                commentId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkCardActionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> BulkAction(
        Guid boardId,
        [FromBody] BulkCardActionRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.BulkActionAsync(userId, boardId, request, cancellationToken))
        );

    [HttpPost("bulk-edit")]
    [ProducesResponseType(typeof(BulkCardActionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> BulkEditCards(
        Guid boardId,
        [FromBody] BulkEditCardsRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await cardService.BulkEditCardsAsync(userId, boardId, request, cancellationToken))
        );
}
