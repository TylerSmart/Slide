using App.Core.Workspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("focus")]
[Authorize]
public sealed class FocusController(IWorkspaceQueryService workspaceQueryService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(MyFocusResponseDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetMyFocus(
        [FromQuery] int tzOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workspaceQueryService.GetMyFocusAsync(
                    userId,
                    tzOffsetMinutes,
                    cancellationToken
                )
            )
        );

    [HttpPost("pins")]
    [ProducesResponseType(typeof(MyFocusResponseDto), StatusCodes.Status200OK)]
    public Task<IActionResult> PinFocusCard(
        [FromBody] PinFocusCardRequest request,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(await workspaceQueryService.PinFocusCardAsync(userId, request, cancellationToken))
        );

    [HttpDelete("pins/{cardId:guid}")]
    [ProducesResponseType(typeof(MyFocusResponseDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UnpinFocusCard(
        Guid cardId,
        [FromQuery] int tzOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workspaceQueryService.UnpinFocusCardAsync(
                    userId,
                    cardId,
                    tzOffsetMinutes,
                    cancellationToken
                )
            )
        );

    [HttpPut("pins/reorder")]
    [ProducesResponseType(typeof(MyFocusResponseDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ReorderFocusPins(
        [FromBody] ReorderFocusPinsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workspaceQueryService.ReorderFocusPinsAsync(
                    userId,
                    request,
                    cancellationToken
                )
            )
        );
}
