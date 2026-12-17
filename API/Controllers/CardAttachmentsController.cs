using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/cards/{cardId:guid}/attachments")]
[Authorize]
public sealed class CardAttachmentsController(ICardCollaborationService collaborationService)
    : KanbanControllerBase
{
    [HttpPost]
    [RequestSizeLimit(26_214_400)]
    [ProducesResponseType(typeof(CardAttachmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UploadAttachment(
        Guid boardId,
        Guid cardId,
        IFormFile? file,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            if (file is null || file.Length == 0)
            {
                return Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Empty upload",
                    detail: "Please select a non-empty file to upload."
                );
            }

            await using var stream = file.OpenReadStream();
            var dto = await collaborationService.UploadAttachmentAsync(
                userId,
                boardId,
                cardId,
                file.FileName,
                file.ContentType,
                stream,
                cancellationToken
            );

            return CreatedAtAction(
                nameof(DownloadAttachment),
                new
                {
                    boardId,
                    cardId,
                    attachmentId = dto.Id,
                },
                dto
            );
        });

    [HttpGet("{attachmentId:guid}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DownloadAttachment(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var streamDto = await collaborationService.DownloadAttachmentAsync(
                userId,
                boardId,
                cardId,
                attachmentId,
                cancellationToken
            );
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(
                streamDto.Content,
                streamDto.ContentType,
                fileDownloadName: streamDto.FileName,
                enableRangeProcessing: true
            );
        });

    [HttpGet("{attachmentId:guid}/thumbnail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetThumbnail(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var streamDto = await collaborationService.GetAttachmentThumbnailAsync(
                userId,
                boardId,
                cardId,
                attachmentId,
                cancellationToken
            );
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, max-age=300";
            return File(streamDto.Content, streamDto.ContentType);
        });

    [HttpPut("{attachmentId:guid}/cover")]
    [ProducesResponseType(typeof(CardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> SetCardCover(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await collaborationService.SetCardCoverAsync(
                    userId,
                    boardId,
                    cardId,
                    attachmentId,
                    cancellationToken
                )
            )
        );

    [HttpDelete("cover")]
    [ProducesResponseType(typeof(CardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ClearCardCover(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await collaborationService.ClearCardCoverAsync(
                    userId,
                    boardId,
                    cardId,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{attachmentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteAttachment(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await collaborationService.DeleteAttachmentAsync(
                userId,
                boardId,
                cardId,
                attachmentId,
                cancellationToken
            );
            return NoContent();
        });
}
