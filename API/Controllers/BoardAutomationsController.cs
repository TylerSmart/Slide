using App.Core.Automations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/automations")]
[Authorize]
public sealed class BoardAutomationsController(IBoardAutomationService automationService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BoardAutomationRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListRules(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await automationService.ListRulesAsync(userId, boardId, cancellationToken))
        );

    [HttpGet("executions")]
    [ProducesResponseType(
        typeof(IReadOnlyList<BoardAutomationExecutionDto>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListExecutions(
        Guid boardId,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await automationService.ListExecutionsAsync(
                    userId,
                    boardId,
                    limit,
                    cancellationToken
                )
            )
        );

    [HttpPost]
    [ProducesResponseType(typeof(BoardAutomationRuleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateRule(
        Guid boardId,
        [FromBody] CreateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await automationService.CreateRuleAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/automations/{dto.Id}", dto);
        });

    [HttpPut("{ruleId:guid}")]
    [ProducesResponseType(typeof(BoardAutomationRuleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateRule(
        Guid boardId,
        Guid ruleId,
        [FromBody] UpdateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await automationService.UpdateRuleAsync(
                    userId,
                    boardId,
                    ruleId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("{ruleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteRule(
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await automationService.DeleteRuleAsync(userId, boardId, ruleId, cancellationToken);
            return NoContent();
        });
}
