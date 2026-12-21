using App.Core.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("notifications")]
[Authorize]
public sealed class NotificationsController(INotificationService notificationService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(NotificationFeedDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetFeed(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int limit = 40,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(await notificationService.GetFeedAsync(userId, unreadOnly, limit, cancellationToken))
        );

    [HttpGet("unread-count")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var unreadCount = await notificationService.GetUnreadCountAsync(
                userId,
                cancellationToken
            );
            return Ok(new { unreadCount });
        });

    [HttpPost("{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> MarkRead(Guid notificationId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await notificationService.MarkReadAsync(userId, notificationId, cancellationToken);
            return NoContent();
        });

    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> MarkAllRead(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await notificationService.MarkAllReadAsync(userId, cancellationToken);
            return NoContent();
        });

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(UserNotificationPreferenceDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetPreferences(CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await notificationService.GetPreferencesAsync(userId, cancellationToken))
        );

    [HttpPut("preferences")]
    [ProducesResponseType(typeof(UserNotificationPreferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> UpdatePreferences(
        [FromBody] UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await notificationService.UpdatePreferencesAsync(userId, request, cancellationToken))
        );

    [HttpPost("timezone")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> SyncTimeZone(
        [FromBody] SyncTimeZoneRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await notificationService.SyncTimeZoneIfUnsetAsync(
                userId,
                request.TimeZoneId,
                cancellationToken
            );
            return NoContent();
        });
}
