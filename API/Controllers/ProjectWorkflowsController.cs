using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}")]
[Authorize]
public sealed class ProjectWorkflowsController(IProjectWorkflowService workflowService)
    : KanbanControllerBase
{
    [HttpGet("work-types")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkItemTypeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListWorkItemTypes(
        Guid boardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await workflowService.ListWorkItemTypesAsync(userId, boardId, cancellationToken))
        );

    [HttpPost("work-types")]
    [ProducesResponseType(typeof(WorkItemTypeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateWorkItemType(
        Guid boardId,
        [FromBody] CreateWorkItemTypeRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var created = await workflowService.CreateWorkItemTypeAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/work-types/{created.Id}", created);
        });

    [HttpPut("work-types/{typeId:guid}")]
    [ProducesResponseType(typeof(WorkItemTypeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateWorkItemType(
        Guid boardId,
        Guid typeId,
        [FromBody] UpdateWorkItemTypeRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workflowService.UpdateWorkItemTypeAsync(
                    userId,
                    boardId,
                    typeId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("work-types/{typeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteWorkItemType(
        Guid boardId,
        Guid typeId,
        [FromQuery] Guid? replacementTypeId = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
        {
            await workflowService.DeleteWorkItemTypeAsync(
                userId,
                boardId,
                typeId,
                replacementTypeId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpGet("sub-boards")]
    [ProducesResponseType(typeof(IReadOnlyList<ProjectBoardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListProjectBoards(
        Guid boardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await workflowService.ListProjectBoardsAsync(userId, boardId, cancellationToken))
        );

    [HttpPost("sub-boards")]
    [ProducesResponseType(typeof(ProjectBoardDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateProjectBoard(
        Guid boardId,
        [FromBody] CreateProjectBoardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var created = await workflowService.CreateProjectBoardAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/sub-boards/{created.Id}", created);
        });

    [HttpPut("sub-boards/{subBoardId:guid}")]
    [ProducesResponseType(typeof(ProjectBoardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateProjectBoard(
        Guid boardId,
        Guid subBoardId,
        [FromBody] UpdateProjectBoardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await workflowService.UpdateProjectBoardAsync(
                    userId,
                    boardId,
                    subBoardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("sub-boards/{subBoardId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteProjectBoard(
        Guid boardId,
        Guid subBoardId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await workflowService.DeleteProjectBoardAsync(
                userId,
                boardId,
                subBoardId,
                cancellationToken
            );
            return NoContent();
        });
}
