using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards")]
[Authorize]
public sealed class BoardsController(IBoardService boardService) : KanbanControllerBase
{
    [HttpGet("hub")]
    [ProducesResponseType(typeof(BoardHubSummaryDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetHub(
        [FromQuery] int tzOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.GetHubAsync(userId, tzOffsetMinutes, cancellationToken))
        );

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BoardSummaryDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListBoards(
        [FromQuery] bool includeArchived = false,
        [FromQuery] int tzOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.ListBoardsAsync(
                    userId,
                    includeArchived,
                    tzOffsetMinutes,
                    cancellationToken
                )
            )
        );

    [HttpGet("{boardId:guid}")]
    [ProducesResponseType(typeof(BoardDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetBoard(
        Guid boardId,
        [FromQuery] bool includeArchivedCards = false,
        [FromQuery] bool applyStageCardLimit = false,
        [FromQuery] int? stageCardLimit = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.GetBoardAsync(
                    userId,
                    boardId,
                    includeArchivedCards,
                    applyStageCardLimit,
                    stageCardLimit,
                    sortBy,
                    sortDir,
                    cancellationToken
                )
            )
        );

    [HttpPost]
    [ProducesResponseType(typeof(BoardDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<IActionResult> CreateBoard(
        [FromBody] CreateBoardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var board = await boardService.CreateBoardAsync(userId, request, cancellationToken);
            return CreatedAtAction(nameof(GetBoard), new { boardId = board.Id }, board);
        });

    [HttpPut("{boardId:guid}")]
    [ProducesResponseType(typeof(BoardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateBoard(
        Guid boardId,
        [FromBody] UpdateBoardRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.UpdateBoardAsync(userId, boardId, request, cancellationToken))
        );

    [HttpPut("{boardId:guid}/preferences")]
    [ProducesResponseType(typeof(BoardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdatePreferences(
        Guid boardId,
        [FromBody] UpdateBoardMembershipPreferencesRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await boardService.UpdateBoardPreferencesAsync(
                    userId,
                    boardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("{boardId:guid}/archive")]
    [ProducesResponseType(typeof(BoardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ArchiveBoard(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.ArchiveBoardAsync(userId, boardId, cancellationToken))
        );

    [HttpPost("{boardId:guid}/restore")]
    [ProducesResponseType(typeof(BoardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RestoreBoard(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await boardService.RestoreBoardAsync(userId, boardId, cancellationToken))
        );

    [HttpDelete("{boardId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteBoard(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await boardService.DeleteBoardPermanentlyAsync(userId, boardId, cancellationToken);
            return NoContent();
        });
}
