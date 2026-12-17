using App.Core.Realtime;
using App.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace App.API.Hubs;

public sealed class SignalRBoardRealtimeNotifier(
    IHubContext<BoardHub> hubContext,
    IServiceScopeFactory scopeFactory
) : IBoardRealtimeNotifier
{
    public const string ReceiveBoardEventMethod = "ReceiveBoardEvent";

    public async Task NotifyBoardAsync(
        BoardEventEnvelope boardEvent,
        bool includePublicShare = true,
        CancellationToken cancellationToken = default
    )
    {
        await hubContext
            .Clients.Group(BoardHub.BoardGroup(boardEvent.BoardId))
            .SendAsync(ReceiveBoardEventMethod, boardEvent, cancellationToken);

        if (!includePublicShare)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var activeTokens = await dbContext
            .BoardShareLinks.AsNoTracking()
            .Where(s =>
                s.BoardId == boardEvent.BoardId
                && s.IsActive
                && (!s.ExpiresAt.HasValue || s.ExpiresAt.Value > now)
            )
            .Select(s => s.Token)
            .ToListAsync(cancellationToken);

        if (activeTokens.Count == 0)
        {
            return;
        }

        var sanitizedEnvelope = boardEvent with { ActorUserId = null, ActorUsername = null };
        foreach (var token in activeTokens)
        {
            await hubContext
                .Clients.Group(BoardHub.ShareGroup(token))
                .SendAsync(ReceiveBoardEventMethod, sanitizedEnvelope, cancellationToken);
        }
    }

    public Task NotifyShareRevokedAsync(
        string shareToken,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(shareToken))
        {
            return Task.CompletedTask;
        }

        return hubContext
            .Clients.Group(BoardHub.ShareGroup(shareToken))
            .SendAsync(BoardRealtimeEvents.ShareRevoked, shareToken, cancellationToken);
    }
}
