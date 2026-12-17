using App.Core.Workspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("search")]
[Authorize]
public sealed class SearchController(IWorkspaceQueryService workspaceQueryService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GlobalSearchResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> Search(
        [FromQuery] string? q = null,
        [FromQuery] Guid? boardId = null,
        [FromQuery] int limit = 30,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workspaceQueryService.SearchAsync(
                    userId,
                    q,
                    boardId,
                    limit,
                    cancellationToken
                )
            )
        );
}
