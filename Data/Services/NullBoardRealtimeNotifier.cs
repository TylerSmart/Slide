using App.Core.Realtime;

namespace App.Data.Services;

public sealed class NullBoardRealtimeNotifier : IBoardRealtimeNotifier
{
    public Task NotifyBoardAsync(
        BoardEventEnvelope boardEvent,
        bool includePublicShare = true,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task NotifyShareRevokedAsync(
        string shareToken,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;
}
