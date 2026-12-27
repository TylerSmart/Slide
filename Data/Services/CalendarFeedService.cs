using System.Security.Cryptography;
using App.Core.Boards;
using App.Core.Calendar;
using App.Core.Exceptions;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class CalendarFeedService(AppDbContext dbContext) : ICalendarFeedService
{
    public async Task<CalendarFeedTokenDto> GetFeedStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var entity = await dbContext
            .UserCalendarFeedTokens.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);

        return MapStatus(entity);
    }

    public async Task<CalendarFeedTokenDto> GenerateOrRotateTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var userExists = await dbContext
            .Users.AsNoTracking()
            .AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
        {
            throw new NotFoundException($"User '{userId}' was not found.");
        }

        var freshToken = GenerateUrlSafeToken();
        var entity = await dbContext.UserCalendarFeedTokens.FirstOrDefaultAsync(
            t => t.UserId == userId,
            cancellationToken
        );

        if (entity is null)
        {
            entity = new UserCalendarFeedToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Token = freshToken,
                IsActive = true,
            };
            dbContext.UserCalendarFeedTokens.Add(entity);
        }
        else
        {
            entity.Token = freshToken;
            entity.IsActive = true;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapStatus(entity);
    }

    public async Task RevokeTokenAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.UserCalendarFeedTokens.FirstOrDefaultAsync(
            t => t.UserId == userId,
            cancellationToken
        );
        if (existing is null)
        {
            return;
        }

        dbContext.UserCalendarFeedTokens.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> RenderIcsFeedByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new NotFoundException("Calendar feed token was not found.");
        }

        var normalized = token.Trim();
        var feedToken =
            await dbContext
                .UserCalendarFeedTokens.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Token == normalized && t.IsActive, cancellationToken)
            ?? throw new NotFoundException("Calendar feed token was not found or revoked.");

        var userId = feedToken.UserId;
        var accessibleBoards = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m => m.UserId == userId && !m.Board.IsArchived)
            .Select(m => new { m.BoardId, m.Board.FeatureSettingsJson })
            .ToListAsync(cancellationToken);

        var accessibleBoardIds = accessibleBoards.Select(b => b.BoardId).Distinct().ToList();
        if (accessibleBoardIds.Count == 0)
        {
            return IcsCalendarFormatter.Format([]);
        }

        var includeUnassignedBoardIds = accessibleBoards
            .Where(b =>
                BoardFeatureSettingsSerializer
                    .Deserialize(b.FeatureSettingsJson)
                    .IncludeUnassignedInFocus
            )
            .Select(b => b.BoardId)
            .ToHashSet();

        var memberCounts = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m => accessibleBoardIds.Contains(m.BoardId))
            .GroupBy(m => m.BoardId)
            .Select(g => new { BoardId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BoardId, x => x.Count, cancellationToken);

        var cards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Where(c =>
                accessibleBoardIds.Contains(c.BoardId)
                && !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.DueDate.HasValue
            )
            .ToListAsync(cancellationToken);

        var items = cards
            .Where(c =>
                c.Assignees.Any(a => a.UserId == userId)
                || memberCounts.GetValueOrDefault(c.BoardId) == 1
                || (includeUnassignedBoardIds.Contains(c.BoardId) && c.Assignees.Count == 0)
            )
            .Select(c => new CalendarFeedCardItem(
                c.Id,
                c.BoardId,
                c.Board.Title,
                c.CardKey,
                c.Title,
                c.Column.Title,
                c.Column.Stage,
                c.Priority,
                c.StartDate,
                c.DueDate!.Value,
                c.CompletedAt,
                c.ModifiedAt
            ))
            .ToList();

        return IcsCalendarFormatter.Format(items);
    }

    private static CalendarFeedTokenDto MapStatus(UserCalendarFeedToken? entity) =>
        entity is null
            ? new CalendarFeedTokenDto(false, false, null, null, null)
            : new CalendarFeedTokenDto(
                true,
                entity.IsActive,
                entity.Token,
                $"/api/calendar/{entity.Token}.ics",
                entity.ModifiedAt
            );

    private static string GenerateUrlSafeToken() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
}
