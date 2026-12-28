using App.Core.Boards;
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
        [FromQuery] int skip = 0,
        [FromQuery] CardPriority? priority = null,
        [FromQuery] Guid? assigneeId = null,
        [FromQuery] Guid? labelId = null,
        [FromQuery] ColumnStage? stage = null,
        [FromQuery] bool? isOverdue = null,
        [FromQuery] bool? isFlagged = null,
        [FromQuery] Guid? workItemTypeId = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
        {
            var hasFacets =
                priority.HasValue
                || assigneeId.HasValue
                || labelId.HasValue
                || stage.HasValue
                || isOverdue.HasValue
                || isFlagged.HasValue
                || workItemTypeId.HasValue;
            var filter = hasFacets
                ? new SearchCardsFilter(
                    priority,
                    assigneeId,
                    labelId,
                    stage,
                    isOverdue,
                    isFlagged,
                    workItemTypeId
                )
                : null;
            return Ok(
                await workspaceQueryService.SearchAsync(
                    userId,
                    q,
                    boardId,
                    filter,
                    skip,
                    limit,
                    cancellationToken
                )
            );
        });
}
