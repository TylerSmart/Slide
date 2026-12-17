using App.Core.Boards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers;

[ApiController]
[Route("boards/{boardId:guid}/sharing")]
[Authorize]
public sealed class BoardSharingController(IBoardSharingService sharingService)
    : KanbanControllerBase
{
    [HttpGet("members")]
    [ProducesResponseType(typeof(IReadOnlyList<BoardMemberDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> ListMembers(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await sharingService.ListMembersAsync(userId, boardId, cancellationToken))
        );

    [HttpPost("members")]
    [ProducesResponseType(typeof(BoardMemberDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> AddMember(
        Guid boardId,
        [FromBody] AddBoardMemberRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            var member = await sharingService.AddMemberAsync(
                userId,
                boardId,
                request,
                cancellationToken
            );
            return CreatedAtAction(nameof(ListMembers), new { boardId }, member);
        });

    [HttpPut("members/{targetUserId:guid}")]
    [ProducesResponseType(typeof(BoardMemberDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateMemberRole(
        Guid boardId,
        Guid targetUserId,
        [FromBody] UpdateBoardMemberRoleRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await sharingService.UpdateMemberRoleAsync(
                    userId,
                    boardId,
                    targetUserId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpDelete("members/{targetUserId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RemoveMember(
        Guid boardId,
        Guid targetUserId,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
        {
            await sharingService.RemoveMemberAsync(
                userId,
                boardId,
                targetUserId,
                cancellationToken
            );
            return NoContent();
        });

    [HttpGet("link")]
    [ProducesResponseType(typeof(BoardShareLinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetShareLink(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            var link = await sharingService.GetShareLinkAsync(userId, boardId, cancellationToken);
            return link is null ? NoContent() : Ok(link);
        });

    [HttpPut("link")]
    [ProducesResponseType(typeof(BoardShareLinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpsertShareLink(
        Guid boardId,
        [FromBody] UpsertBoardShareLinkRequest request,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(async userId =>
            Ok(
                await sharingService.UpsertShareLinkAsync(
                    userId,
                    boardId,
                    request,
                    cancellationToken
                )
            )
        );

    [HttpPost("link/rotate")]
    [ProducesResponseType(typeof(BoardShareLinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RotateShareLink(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
            Ok(await sharingService.RotateShareLinkAsync(userId, boardId, cancellationToken))
        );

    [HttpDelete("link")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RevokeShareLink(Guid boardId, CancellationToken cancellationToken) =>
        ExecuteAsync(async userId =>
        {
            await sharingService.RevokeShareLinkAsync(userId, boardId, cancellationToken);
            return NoContent();
        });
}
