using System.Collections.Concurrent;
using App.Core.Realtime;

namespace App.API.Hubs;

public sealed class BoardPresenceTracker
{
    private sealed record ConnectionEntry(Guid BoardId, Guid UserId, string Username);

    private readonly ConcurrentDictionary<string, ConnectionEntry> _connections = new(
        StringComparer.Ordinal
    );
    private readonly Lock _syncLock = new();

    public IReadOnlyList<BoardPresenceUserDto> JoinBoard(
        string connectionId,
        Guid boardId,
        Guid userId,
        string username
    )
    {
        lock (_syncLock)
        {
            _connections[connectionId] = new ConnectionEntry(boardId, userId, username);
            return BuildPresenceUnsafe(boardId);
        }
    }

    public IReadOnlyList<BoardPresenceUserDto>? LeaveBoard(string connectionId, Guid boardId)
    {
        lock (_syncLock)
        {
            if (!_connections.TryGetValue(connectionId, out var entry) || entry.BoardId != boardId)
            {
                return null;
            }

            _connections.TryRemove(connectionId, out _);
            return BuildPresenceUnsafe(boardId);
        }
    }

    public (Guid BoardId, IReadOnlyList<BoardPresenceUserDto> Users)? RemoveConnection(
        string connectionId
    )
    {
        lock (_syncLock)
        {
            if (!_connections.TryRemove(connectionId, out var entry))
            {
                return null;
            }

            return (entry.BoardId, BuildPresenceUnsafe(entry.BoardId));
        }
    }

    public IReadOnlyList<BoardPresenceUserDto> GetPresence(Guid boardId)
    {
        lock (_syncLock)
        {
            return BuildPresenceUnsafe(boardId);
        }
    }

    private IReadOnlyList<BoardPresenceUserDto> BuildPresenceUnsafe(Guid boardId)
    {
        return _connections
            .Values.Where(v => v.BoardId == boardId)
            .GroupBy(v => v.UserId)
            .Select(g => new BoardPresenceUserDto(g.Key, g.First().Username, g.Count()))
            .OrderBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
