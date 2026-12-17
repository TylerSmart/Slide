using System.Text.Json;
using System.Text.RegularExpressions;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

internal static partial class KanbanAccessHelper
{
    private static readonly Regex KeyPrefixRegex = MyKeyPrefixRegex();

    [GeneratedRegex("^[A-Z0-9]{2,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex MyKeyPrefixRegex();

    public static async Task<(Board Board, BoardMember Membership)> RequireBoardAccessAsync(
        AppDbContext dbContext,
        Guid userId,
        Guid boardId,
        BoardRole requiredRole,
        bool asNoTracking = false,
        CancellationToken cancellationToken = default
    )
    {
        var boardQuery = asNoTracking ? dbContext.Boards.AsNoTracking() : dbContext.Boards;
        var board =
            await boardQuery.FirstOrDefaultAsync(b => b.Id == boardId, cancellationToken)
            ?? throw new NotFoundException($"Board '{boardId}' was not found.");

        var memberQuery = asNoTracking
            ? dbContext.BoardMembers.AsNoTracking()
            : dbContext.BoardMembers;
        var membership =
            await memberQuery.FirstOrDefaultAsync(
                m => m.BoardId == boardId && m.UserId == userId,
                cancellationToken
            ) ?? throw new ForbiddenException("You do not have access to this board.");

        if (membership.Role > requiredRole)
        {
            throw new ForbiddenException(
                "You do not have permission to perform this action on this board."
            );
        }

        return (board, membership);
    }

    public static string NormalizeOrDeriveKeyPrefix(string? requestedPrefix, string title)
    {
        if (!string.IsNullOrWhiteSpace(requestedPrefix))
        {
            var normalized = requestedPrefix.Trim().ToUpperInvariant();
            if (!KeyPrefixRegex.IsMatch(normalized))
            {
                throw new DomainValidationException(
                    "Board key prefix must be 2 to 10 uppercase letters or digits.",
                    "Invalid key prefix"
                );
            }

            return normalized;
        }

        var chars = new List<char>(4);
        foreach (var ch in title.ToUpperInvariant())
        {
            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                chars.Add(ch);
                if (chars.Count == 4)
                {
                    break;
                }
            }
        }

        if (chars.Count < 2)
        {
            return "SLD";
        }

        return new string(chars.ToArray());
    }

    public static string ResolvePositionBetween(
        IReadOnlyList<(Guid Id, string Position)> orderedSiblings,
        Guid? beforeId,
        Guid? afterId,
        string itemLabel
    )
    {
        if (beforeId.HasValue && afterId.HasValue && beforeId.Value == afterId.Value)
        {
            throw new DomainValidationException(
                $"Reference 'before' and 'after' {itemLabel}s cannot be the same.",
                "Invalid move target"
            );
        }

        var beforeIndex = -1;
        if (beforeId.HasValue)
        {
            beforeIndex = FindIndex(orderedSiblings, beforeId.Value);
            if (beforeIndex < 0)
            {
                throw new DomainValidationException(
                    $"Reference 'before' {itemLabel} '{beforeId.Value}' was not found in the target container.",
                    "Invalid move reference"
                );
            }
        }

        var afterIndex = -1;
        if (afterId.HasValue)
        {
            afterIndex = FindIndex(orderedSiblings, afterId.Value);
            if (afterIndex < 0)
            {
                throw new DomainValidationException(
                    $"Reference 'after' {itemLabel} '{afterId.Value}' was not found in the target container.",
                    "Invalid move reference"
                );
            }
        }

        string? beforeKey = null;
        string? afterKey = null;

        if (beforeIndex >= 0 && afterIndex >= 0)
        {
            if (beforeIndex >= afterIndex)
            {
                throw new DomainValidationException(
                    $"Reference 'before' {itemLabel} must precede 'after' {itemLabel}.",
                    "Invalid move order"
                );
            }

            beforeKey = orderedSiblings[beforeIndex].Position;
            afterKey = orderedSiblings[afterIndex].Position;
        }
        else if (beforeIndex >= 0)
        {
            beforeKey = orderedSiblings[beforeIndex].Position;
            afterKey =
                beforeIndex + 1 < orderedSiblings.Count
                    ? orderedSiblings[beforeIndex + 1].Position
                    : null;
        }
        else if (afterIndex >= 0)
        {
            afterKey = orderedSiblings[afterIndex].Position;
            beforeKey = afterIndex - 1 >= 0 ? orderedSiblings[afterIndex - 1].Position : null;
        }
        else if (orderedSiblings.Count > 0)
        {
            beforeKey = orderedSiblings[^1].Position;
        }

        return FractionalIndex.GenerateKeyBetween(beforeKey, afterKey);
    }

    public static async Task NotifyBoardEventAsync(
        AppDbContext dbContext,
        IBoardRealtimeNotifier notifier,
        Guid boardId,
        string eventType,
        Guid? entityId,
        Guid? actorUserId,
        bool includePublicShare = true,
        string? detail = null,
        CancellationToken cancellationToken = default
    )
    {
        string? username = null;
        if (actorUserId.HasValue)
        {
            username = await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == actorUserId.Value)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken);
        }

        await notifier.NotifyBoardAsync(
            new BoardEventEnvelope(
                boardId,
                eventType,
                entityId,
                actorUserId,
                username,
                DateTimeOffset.UtcNow,
                detail
            ),
            includePublicShare,
            cancellationToken
        );
    }

    public static (bool IsBlocked, int ActiveBlockerCount) ComputeBlockedMetrics(Card card)
    {
        var activeBlockers = (card.IncomingLinks ?? []).Count(link =>
            link.LinkType == CardLinkType.Blocks
            && link.SourceCard is not null
            && !link.SourceCard.IsArchived
            && (
                link.SourceCard.Column is null
                || (
                    !link.SourceCard.Column.IsArchived
                    && link.SourceCard.Column.Stage != ColumnStage.Done
                )
            )
        );

        return (activeBlockers > 0, activeBlockers);
    }

    public static IReadOnlyList<CardLinkViewDto> MapCardLinks(Card card)
    {
        var list = new List<CardLinkViewDto>();

        foreach (var link in card.OutgoingLinks ?? [])
        {
            if (link.TargetCard is null)
            {
                continue;
            }

            var direction = link.LinkType switch
            {
                CardLinkType.Blocks => CardLinkDirection.Blocks,
                CardLinkType.RelatedTo => CardLinkDirection.RelatedTo,
                CardLinkType.ParentOf => CardLinkDirection.ParentOf,
                _ => CardLinkDirection.RelatedTo,
            };

            list.Add(
                new CardLinkViewDto(
                    link.Id,
                    link.TargetCardId,
                    link.TargetCard.CardKey,
                    link.TargetCard.Title,
                    link.TargetCard.Column?.Stage ?? ColumnStage.Active,
                    link.TargetCard.IsArchived,
                    direction,
                    link.CreatedAt
                )
            );
        }

        foreach (var link in card.IncomingLinks ?? [])
        {
            if (link.SourceCard is null)
            {
                continue;
            }

            var direction = link.LinkType switch
            {
                CardLinkType.Blocks => CardLinkDirection.BlockedBy,
                CardLinkType.RelatedTo => CardLinkDirection.RelatedTo,
                CardLinkType.ParentOf => CardLinkDirection.SubCardOf,
                _ => CardLinkDirection.RelatedTo,
            };

            list.Add(
                new CardLinkViewDto(
                    link.Id,
                    link.SourceCardId,
                    link.SourceCard.CardKey,
                    link.SourceCard.Title,
                    link.SourceCard.Column?.Stage ?? ColumnStage.Active,
                    link.SourceCard.IsArchived,
                    direction,
                    link.CreatedAt
                )
            );
        }

        return list.OrderBy(l => l.Direction)
            .ThenBy(l => l.OtherCardKey, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<string> DeserializeFieldOptions(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
        {
            return [];
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(optionsJson);
            return parsed is null
                ? []
                : parsed
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static IReadOnlyList<CardCustomFieldValueDto> MapCustomFieldValues(Card card) =>
        (card.CustomFieldValues ?? [])
            .OrderBy(v => v.CustomFieldId)
            .Select(v => new CardCustomFieldValueDto(
                v.CustomFieldId,
                v.TextValue,
                v.NumberValue,
                v.DateValue,
                v.BoolValue
            ))
            .ToList();

    public static int ComputeTotalTrackedSeconds(Card card)
    {
        var entries = card.TimeEntries ?? [];
        if (entries.Count == 0)
        {
            return 0;
        }

        var now = DateTimeOffset.UtcNow;
        var total = 0;
        foreach (var entry in entries)
        {
            if (entry.EndedAt.HasValue)
            {
                total += Math.Max(0, entry.DurationSeconds);
            }
            else
            {
                total += Math.Max(0, (int)Math.Round((now - entry.StartedAt).TotalSeconds));
            }
        }

        return total;
    }

    public static CardSummaryDto MapCardSummary(Card card)
    {
        var checklists = card.Checklists ?? [];
        var checklistItemCount = checklists.Sum(cl => cl.Items.Count);
        var completedChecklistItemCount = checklists.Sum(cl => cl.Items.Count(i => i.IsCompleted));
        var (isBlocked, activeBlockerCount) = ComputeBlockedMetrics(card);
        var linkCount = (card.OutgoingLinks?.Count ?? 0) + (card.IncomingLinks?.Count ?? 0);

        return new CardSummaryDto(
            card.Id,
            card.BoardId,
            card.ColumnId,
            card.SwimlaneId,
            card.CardNumber,
            card.CardKey,
            card.Title,
            card.Position,
            card.Priority,
            card.StartDate,
            card.DueDate,
            card.CompletedAt,
            card.StoryPoints,
            card.CoverColor,
            card.CoverAttachmentId,
            card.IsArchived,
            card.ArchivedAt,
            card.Labels.Select(l => l.LabelId).ToList(),
            card.Assignees.Select(a => new CardAssigneeDto(a.UserId, a.User?.Username ?? "Unknown"))
                .OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            checklistItemCount,
            completedChecklistItemCount,
            card.Comments.Count,
            card.Attachments?.Count ?? 0,
            linkCount,
            isBlocked,
            activeBlockerCount,
            card.CreatedAt,
            card.ModifiedAt,
            MapCustomFieldValues(card),
            ComputeTotalTrackedSeconds(card)
        );
    }

    private static int FindIndex(IReadOnlyList<(Guid Id, string Position)> siblings, Guid id)
    {
        for (var i = 0; i < siblings.Count; i++)
        {
            if (siblings[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
