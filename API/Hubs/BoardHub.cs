using System.Security.Claims;
using App.Core.Boards;
using App.Core.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace App.API.Hubs;

public sealed class BoardHub(
    IBoardSharingService boardSharingService,
    BoardPresenceTracker presenceTracker
) : Hub
{
    public static string BoardGroup(Guid boardId) => $"board:{boardId:D}";

    public static string ShareGroup(string token) => $"share:{token}";

    [Authorize]
    public async Task<IReadOnlyList<BoardPresenceUserDto>> JoinBoard(Guid boardId)
    {
        var userId = ResolveUserId();
        var canAccess = await boardSharingService.CanAccessBoardAsync(
            userId,
            boardId,
            Context.ConnectionAborted
        );
        if (!canAccess)
        {
            throw new HubException("You do not have access to this board.");
        }

        var username = ResolveUsername();
        await Groups.AddToGroupAsync(Context.ConnectionId, BoardGroup(boardId));

        var presence = presenceTracker.JoinBoard(Context.ConnectionId, boardId, userId, username);
        await Clients
            .Group(BoardGroup(boardId))
            .SendAsync(BoardRealtimeEvents.PresenceUpdated, presence, Context.ConnectionAborted);

        return presence;
    }

    [Authorize]
    public async Task LeaveBoard(Guid boardId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, BoardGroup(boardId));
        var updated = presenceTracker.LeaveBoard(Context.ConnectionId, boardId);
        if (updated is not null)
        {
            await Clients
                .Group(BoardGroup(boardId))
                .SendAsync(BoardRealtimeEvents.PresenceUpdated, updated, Context.ConnectionAborted);
        }
    }

    [AllowAnonymous]
    public async Task JoinShare(string shareToken)
    {
        if (string.IsNullOrWhiteSpace(shareToken))
        {
            throw new HubException("Share token is required.");
        }

        var trimmed = shareToken.Trim();
        var boardId = await boardSharingService.ResolvePublicShareBoardIdAsync(
            trimmed,
            Context.ConnectionAborted
        );
        if (!boardId.HasValue)
        {
            throw new HubException("This public share link is invalid, expired, or revoked.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ShareGroup(trimmed));
    }

    [AllowAnonymous]
    public Task LeaveShare(string shareToken)
    {
        if (string.IsNullOrWhiteSpace(shareToken))
        {
            return Task.CompletedTask;
        }

        return Groups.RemoveFromGroupAsync(Context.ConnectionId, ShareGroup(shareToken.Trim()));
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var left = presenceTracker.RemoveConnection(Context.ConnectionId);
        if (left.HasValue)
        {
            await Clients
                .Group(BoardGroup(left.Value.BoardId))
                .SendAsync(BoardRealtimeEvents.PresenceUpdated, left.Value.Users);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private Guid ResolveUserId()
    {
        var value =
            Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Context.User?.FindFirstValue("sub");
        if (!Guid.TryParse(value, out var userId))
        {
            throw new HubException("Authenticated user identity was not resolved.");
        }

        return userId;
    }

    private string ResolveUsername() =>
        Context.User?.FindFirstValue(ClaimTypes.Name)
        ?? Context.User?.FindFirstValue("unique_name")
        ?? Context.User?.FindFirstValue("preferred_username")
        ?? Context.User?.Identity?.Name
        ?? "Member";
}
