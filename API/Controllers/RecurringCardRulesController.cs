using App.Core.Automations;
using App.Core.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/recurring-rules")]
[Authorize]
public sealed class RecurringCardRulesController(IRecurringCardService recurringCardService)
    : KanbanControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RecurringCardRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListRules(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await recurringCardService.ListRulesAsync(userId, boardId, cancellationToken))
        );

    [HttpPost]
    [ProducesResponseType(typeof(RecurringCardRuleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CreateRule(
        Guid boardId,
        [FromBody] CreateRecurringCardRuleRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await recurringCardService.CreateRuleAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/recurring-rules/{dto.Id}", dto);
        });

    [HttpPut("{ruleId:guid}")]
    [ProducesResponseType(typeof(RecurringCardRuleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateRule(
        Guid boardId,
        Guid ruleId,
        [FromBody] UpdateRecurringCardRuleRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await recurringCardService.UpdateRuleAsync(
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
            await recurringCardService.DeleteRuleAsync(userId, boardId, ruleId, cancellationToken);
            return NoContent();
        });

    [HttpPost("{ruleId:guid}/run-now")]
    [ProducesResponseType(typeof(CardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RunRuleNow(
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var dto = await recurringCardService.RunRuleNowAsync(
                userId,
                boardId,
                ruleId,
                cancellationToken
            );
            return Created($"/api/boards/{boardId}/cards/{dto.Id}", dto);
        });
}
