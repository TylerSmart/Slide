namespace App.Core.Realtime;

public static class BoardRealtimeEvents
{
    public const string BoardUpdated = "BoardUpdated";
    public const string ColumnChanged = "ColumnChanged";
    public const string SwimlaneChanged = "SwimlaneChanged";
    public const string LabelChanged = "LabelChanged";
    public const string CardCreated = "CardCreated";
    public const string CardUpdated = "CardUpdated";
    public const string CardMoved = "CardMoved";
    public const string CardArchived = "CardArchived";
    public const string CardDeleted = "CardDeleted";
    public const string CommentChanged = "CommentChanged";
    public const string ChecklistChanged = "ChecklistChanged";
    public const string AttachmentChanged = "AttachmentChanged";
    public const string LinkChanged = "LinkChanged";
    public const string PresenceUpdated = "PresenceUpdated";
    public const string ShareRevoked = "ShareRevoked";
}

public sealed record BoardEventEnvelope(
    Guid BoardId,
    string EventType,
    Guid? EntityId,
    Guid? ActorUserId,
    string? ActorUsername,
    DateTimeOffset OccurredAt,
    string? Detail = null
);

public sealed record BoardPresenceUserDto(Guid UserId, string Username, int ConnectionCount);

public interface IBoardRealtimeNotifier
{
    Task NotifyBoardAsync(
        BoardEventEnvelope boardEvent,
        bool includePublicShare = true,
        CancellationToken cancellationToken = default
    );

    Task NotifyShareRevokedAsync(string shareToken, CancellationToken cancellationToken = default);
}
