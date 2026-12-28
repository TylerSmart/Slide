using System.Security.Cryptography;
using System.Text;
using App.Core.Calendar;
using App.Core.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("calendar")]
public sealed class CalendarFeedController(ICalendarFeedService calendarFeedService)
    : KanbanControllerBase
{
    [HttpGet("feed")]
    [Authorize]
    [ProducesResponseType(typeof(CalendarFeedTokenDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetFeedStatus(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await calendarFeedService.GetFeedStatusAsync(userId, cancellationToken))
        );

    [HttpPost("feed/token")]
    [Authorize]
    [ProducesResponseType(typeof(CalendarFeedTokenDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GenerateOrRotateToken(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await calendarFeedService.GenerateOrRotateTokenAsync(userId, cancellationToken))
        );

    [HttpDelete("feed/token")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RevokeToken(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await calendarFeedService.RevokeTokenAsync(userId, cancellationToken);
            return NoContent();
        });

    [HttpGet("{token}.ics")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIcsFeed(string token, CancellationToken cancellationToken)
    {
        try
        {
            var ics = await calendarFeedService.RenderIcsFeedByTokenAsync(token, cancellationToken);
            var etag =
                $"\"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ics)))}\"";
            Response.Headers.ETag = etag;
            Response.Headers.CacheControl = "private, max-age=60, must-revalidate";
            Response.Headers["Content-Disposition"] = "inline; filename=\"slide.ics\"";

            var ifNoneMatch = Request.Headers.IfNoneMatch.ToString();
            if (
                !string.IsNullOrWhiteSpace(ifNoneMatch)
                && string.Equals(ifNoneMatch.Trim(), etag, StringComparison.Ordinal)
            )
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            return Content(ics, "text/calendar", Encoding.UTF8);
        }
        catch (NotFoundException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Calendar feed unavailable",
                detail: ex.Message
            );
        }
    }
}
