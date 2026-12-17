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
}
