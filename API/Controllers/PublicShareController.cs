using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("share")]
[AllowAnonymous]
public sealed class PublicShareController(
    IBoardSharingService sharingService,
    ICardCollaborationService cardCollaborationService
) : ControllerBase
{
    [HttpGet("{token}")]
    [ProducesResponseType(typeof(PublicBoardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicBoard(
        string token,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var board = await sharingService.GetPublicBoardAsync(token, cancellationToken);
            var payload = JsonSerializer.SerializeToUtf8Bytes(
                board,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
            );
            var etag = $"\"{Convert.ToHexStringLower(SHA256.HashData(payload))}\"";
            Response.Headers.ETag = etag;
            Response.Headers.CacheControl = "private, max-age=60, must-revalidate";

            var ifNoneMatch = Request.Headers.IfNoneMatch.ToString();
            if (
                !string.IsNullOrWhiteSpace(ifNoneMatch)
                && string.Equals(ifNoneMatch.Trim(), etag, StringComparison.Ordinal)
            )
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            return File(payload, "application/json");
        }
        catch (NotFoundException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Share link unavailable",
                detail: ex.Message
            );
        }
    }

    [HttpGet("{token}/cards/{cardId:guid}/attachments/{attachmentId:guid}/thumbnail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicCoverThumbnail(
        string token,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var streamDto = await cardCollaborationService.GetPublicCoverThumbnailAsync(
                token,
                cardId,
                attachmentId,
                cancellationToken
            );
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, max-age=300";
            return File(streamDto.Content, streamDto.ContentType);
        }
        catch (NotFoundException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Resource not found",
                detail: ex.Message
            );
        }
    }
}
