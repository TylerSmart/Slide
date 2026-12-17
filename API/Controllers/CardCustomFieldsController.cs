using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/cards/{cardId:guid}/custom-fields")]
[Authorize]
public sealed class CardCustomFieldsController(ICustomFieldService customFieldService)
    : KanbanControllerBase
{
    [HttpPut]
    [ProducesResponseType(typeof(IReadOnlyList<CardCustomFieldValueDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> SetCardValues(
        Guid boardId,
        Guid cardId,
        [FromBody] SetCardCustomFieldValuesRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await customFieldService.SetCardValuesAsync(
                    userId,
                    boardId,
                    cardId,
                    request,
                    cancellationToken
                )
            )
        );
}
