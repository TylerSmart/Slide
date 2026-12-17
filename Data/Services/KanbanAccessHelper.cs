using System.Text.RegularExpressions;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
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

    public static CardSummaryDto MapCardSummary(Card card)
    {
        var checklists = card.Checklists ?? [];
        var checklistItemCount = checklists.Sum(cl => cl.Items.Count);
        var completedChecklistItemCount = checklists.Sum(cl => cl.Items.Count(i => i.IsCompleted));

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
            card.IsArchived,
            card.ArchivedAt,
            card.Labels.Select(l => l.LabelId).ToList(),
            card.Assignees.Select(a => new CardAssigneeDto(a.UserId, a.User?.Username ?? "Unknown"))
                .OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            checklistItemCount,
            completedChecklistItemCount,
            card.Comments.Count,
            card.CreatedAt,
            card.ModifiedAt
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
