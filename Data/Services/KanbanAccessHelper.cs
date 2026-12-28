using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Core.Templates;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace App.Data.Services;

internal static partial class KanbanAccessHelper
{
    private static readonly Regex KeyPrefixRegex = MyKeyPrefixRegex();
    private static readonly Regex MentionRegex = MyMentionRegex();

    [GeneratedRegex("^[A-Z0-9]{2,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex MyKeyPrefixRegex();

    [GeneratedRegex("(?<![A-Za-z0-9_])@([A-Za-z0-9_.-]{2,50})", RegexOptions.CultureInvariant)]
    private static partial Regex MyMentionRegex();

    public static string? ValidateOptionalTimeZoneId(string? rawTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(rawTimeZoneId))
        {
            return null;
        }

        var candidate = rawTimeZoneId.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out _))
        {
            throw new DomainValidationException(
                $"Time zone '{candidate}' is not recognized.",
                "Invalid time zone"
            );
        }

        return candidate;
    }

    public static async Task<string?> ResolveInitialBoardTimeZoneIdAsync(
        AppDbContext dbContext,
        Guid userId,
        string? requestedTimeZoneId,
        CancellationToken cancellationToken = default
    )
    {
        var explicitTz = ValidateOptionalTimeZoneId(requestedTimeZoneId);
        if (explicitTz is not null)
        {
            return explicitTz;
        }

        var ownerTz = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);

        if (
            !string.IsNullOrWhiteSpace(ownerTz)
            && TimeZoneInfo.TryFindSystemTimeZoneById(ownerTz.Trim(), out _)
        )
        {
            return ownerTz.Trim();
        }

        return null;
    }

    public static async Task<TimeZoneInfo> ResolveBoardTimeZoneAsync(
        AppDbContext dbContext,
        Board board,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !string.IsNullOrWhiteSpace(board.TimeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(board.TimeZoneId.Trim(), out var boardTz)
        )
        {
            return boardTz;
        }

        var ownerTz = await dbContext
            .UserNotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == board.OwnerId)
            .Select(p => p.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);

        return CardRecurrenceHelper.ResolveTimeZone(board.TimeZoneId, ownerTz);
    }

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

    public static async Task<HashSet<Guid>> LoadAccessibleBoardIdsAsync(
        AppDbContext dbContext,
        Guid userId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await dbContext
                .BoardMembers.AsNoTracking()
                .Where(m => m.UserId == userId)
                .Select(m => m.BoardId)
                .ToListAsync(cancellationToken)
        ).ToHashSet();

    internal sealed record ChildCardRollup(
        int TotalCount,
        int CompletedCount,
        decimal TotalStoryPoints,
        decimal CompletedStoryPoints
    );

    public static async Task<Dictionary<Guid, ChildCardRollup>> ComputeChildRollupsAsync(
        AppDbContext dbContext,
        IReadOnlyCollection<Guid> parentCardIds,
        CancellationToken cancellationToken = default
    )
    {
        var distinctIds = parentCardIds.Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return [];
        }

        var rows = await dbContext
            .Cards.AsNoTracking()
            .Where(c =>
                c.ParentCardId.HasValue
                && distinctIds.Contains(c.ParentCardId.Value)
                && !c.IsArchived
            )
            .GroupBy(c => new
            {
                ParentId = c.ParentCardId!.Value,
                IsDone = c.Column.Stage == ColumnStage.Done,
            })
            .Select(g => new
            {
                g.Key.ParentId,
                g.Key.IsDone,
                Count = g.Count(),
                Points = g.Sum(c => c.StoryPoints ?? 0m),
            })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, ChildCardRollup>();
        foreach (var group in rows.GroupBy(r => r.ParentId))
        {
            var totalCount = group.Sum(r => r.Count);
            var doneCount = group.Where(r => r.IsDone).Sum(r => r.Count);
            var totalPoints = group.Sum(r => r.Points);
            var donePoints = group.Where(r => r.IsDone).Sum(r => r.Points);
            result[group.Key] = new ChildCardRollup(totalCount, doneCount, totalPoints, donePoints);
        }

        return result;
    }

    public static async Task<string?> ValidateParentAssignmentAsync(
        AppDbContext dbContext,
        Guid boardId,
        IReadOnlyCollection<Guid> childCardIds,
        Guid? parentCardId,
        IReadOnlyCollection<Guid?> childWorkItemTypeIds,
        BoardFeatureSettingsDto features,
        CancellationToken cancellationToken = default
    )
    {
        if (!parentCardId.HasValue)
        {
            return null;
        }

        var childSet = childCardIds.ToHashSet();
        if (childSet.Contains(parentCardId.Value))
        {
            throw new DomainValidationException(
                "A work item cannot be its own parent.",
                "Invalid parent card"
            );
        }

        var boardCards = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived)
            .Select(c => new
            {
                c.Id,
                c.ParentCardId,
                c.CardKey,
                c.WorkItemTypeId,
            })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        if (!boardCards.TryGetValue(parentCardId.Value, out var parentInfo))
        {
            throw new DomainValidationException(
                $"Parent card '{parentCardId.Value}' was not found on this project.",
                "Invalid parent card"
            );
        }

        if (features.StrictHierarchyLevels)
        {
            var workTypes = await dbContext
                .WorkItemTypes.AsNoTracking()
                .Where(t => t.BoardId == boardId)
                .Select(t => new
                {
                    t.Id,
                    t.Name,
                    t.HierarchyLevel,
                })
                .ToDictionaryAsync(t => t.Id, cancellationToken);

            var parentLevel =
                parentInfo.WorkItemTypeId.HasValue
                && workTypes.TryGetValue(parentInfo.WorkItemTypeId.Value, out var parentType)
                    ? parentType.HierarchyLevel
                    : 0;

            foreach (var childTypeId in childWorkItemTypeIds)
            {
                var childLevel = 0;
                var childName = "Work item";
                if (childTypeId.HasValue && workTypes.TryGetValue(childTypeId.Value, out var ct))
                {
                    childLevel = ct.HierarchyLevel;
                    childName = ct.Name;
                }

                if (parentLevel <= childLevel)
                {
                    throw new DomainValidationException(
                        $"Strict hierarchy rules require a higher-level parent for '{childName}' (cannot nest under '{parentInfo.CardKey}').",
                        "Hierarchy level violation"
                    );
                }
            }
        }

        var visited = new HashSet<Guid> { parentCardId.Value };
        var cursor = parentInfo.ParentCardId;
        while (cursor.HasValue && boardCards.TryGetValue(cursor.Value, out var nextInfo))
        {
            if (childSet.Contains(cursor.Value))
            {
                throw new DomainValidationException(
                    "Cannot set a circular parent work item hierarchy.",
                    "Invalid parent card"
                );
            }

            if (!visited.Add(cursor.Value))
            {
                break;
            }

            cursor = nextInfo.ParentCardId;
        }

        return parentInfo.CardKey;
    }

    public static async Task ValidateStrictTypeHierarchyForChildrenAsync(
        AppDbContext dbContext,
        Guid boardId,
        Guid cardId,
        Guid newWorkItemTypeId,
        BoardFeatureSettingsDto features,
        CancellationToken cancellationToken = default
    )
    {
        if (!features.StrictHierarchyLevels)
        {
            return;
        }

        var workTypes = await dbContext
            .WorkItemTypes.AsNoTracking()
            .Where(t => t.BoardId == boardId)
            .Select(t => new
            {
                t.Id,
                t.Name,
                t.HierarchyLevel,
            })
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        var newLevel = workTypes.TryGetValue(newWorkItemTypeId, out var newType)
            ? newType.HierarchyLevel
            : 0;
        var newName = newType?.Name ?? "Work item";

        var children = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && c.ParentCardId == cardId && !c.IsArchived)
            .Select(c => new { c.CardKey, c.WorkItemTypeId })
            .ToListAsync(cancellationToken);

        foreach (var child in children)
        {
            var childLevel =
                child.WorkItemTypeId.HasValue
                && workTypes.TryGetValue(child.WorkItemTypeId.Value, out var childType)
                    ? childType.HierarchyLevel
                    : 0;
            if (newLevel <= childLevel)
            {
                throw new DomainValidationException(
                    $"Strict hierarchy rules do not allow changing to '{newName}' while child '{child.CardKey}' has the same or higher level.",
                    "Hierarchy level violation"
                );
            }
        }
    }

    public static async Task EnforceColumnWipLimitsAsync(
        AppDbContext dbContext,
        Guid boardId,
        BoardColumn targetColumn,
        IReadOnlyCollection<(
            Guid CardId,
            Guid? CurrentColumnId,
            Guid? WorkItemTypeId,
            bool IsNewOrRestored
        )> incomingCards,
        CancellationToken cancellationToken = default
    )
    {
        if (incomingCards.Count == 0)
        {
            return;
        }

        var enteringBoardCol = incomingCards
            .Where(c => c.IsNewOrRestored || c.CurrentColumnId != targetColumn.Id)
            .ToList();

        if (
            targetColumn.EnforceWipLimit
            && targetColumn.WipLimit.HasValue
            && enteringBoardCol.Count > 0
        )
        {
            var enteringIds = enteringBoardCol.Select(c => c.CardId).ToHashSet();
            var existingCount = await dbContext.Cards.CountAsync(
                c =>
                    c.BoardId == boardId
                    && c.ColumnId == targetColumn.Id
                    && !c.IsArchived
                    && !enteringIds.Contains(c.Id),
                cancellationToken
            );

            if (existingCount + enteringBoardCol.Count > targetColumn.WipLimit.Value)
            {
                if (incomingCards.Count == 1)
                {
                    throw new DomainValidationException(
                        $"Column '{targetColumn.Title}' has reached its WIP limit of {targetColumn.WipLimit.Value}.",
                        "WIP limit reached"
                    );
                }

                throw new DomainValidationException(
                    $"Moving {enteringBoardCol.Count} card(s) would exceed '{targetColumn.Title}' WIP limit of {targetColumn.WipLimit.Value}.",
                    "WIP limit exceeded"
                );
            }
        }

        var projectBoards = await dbContext
            .ProjectBoards.AsNoTracking()
            .Include(pb => pb.FilteredWorkItemTypes)
            .Include(pb => pb.Columns)
                .ThenInclude(c => c.MappedStatuses)
            .Where(pb => pb.BoardId == boardId)
            .ToListAsync(cancellationToken);

        foreach (var pb in projectBoards)
        {
            var typeFilter = pb.FilteredWorkItemTypes.Select(t => t.WorkItemTypeId).ToHashSet();
            foreach (var pbCol in pb.Columns)
            {
                if (
                    !pbCol.EnforceWipLimit
                    || !pbCol.WipLimit.HasValue
                    || pbCol.MappedStatuses.All(ms => ms.StatusColumnId != targetColumn.Id)
                )
                {
                    continue;
                }

                var mappedStatusIds = pbCol
                    .MappedStatuses.Select(ms => ms.StatusColumnId)
                    .ToHashSet();
                var enteringPbCards = incomingCards
                    .Where(c =>
                        (
                            typeFilter.Count == 0
                            || (
                                c.WorkItemTypeId.HasValue
                                && typeFilter.Contains(c.WorkItemTypeId.Value)
                            )
                        )
                        && (
                            c.IsNewOrRestored
                            || !c.CurrentColumnId.HasValue
                            || !mappedStatusIds.Contains(c.CurrentColumnId.Value)
                        )
                    )
                    .ToList();

                if (enteringPbCards.Count == 0)
                {
                    continue;
                }

                var enteringIds = enteringPbCards.Select(c => c.CardId).ToHashSet();
                var existingInPbQuery = dbContext
                    .Cards.AsNoTracking()
                    .Where(c =>
                        c.BoardId == boardId
                        && !c.IsArchived
                        && mappedStatusIds.Contains(c.ColumnId)
                        && !enteringIds.Contains(c.Id)
                    );

                if (typeFilter.Count > 0)
                {
                    existingInPbQuery = existingInPbQuery.Where(c =>
                        c.WorkItemTypeId.HasValue && typeFilter.Contains(c.WorkItemTypeId.Value)
                    );
                }

                var existingInPb = await existingInPbQuery.CountAsync(cancellationToken);
                if (existingInPb + enteringPbCards.Count > pbCol.WipLimit.Value)
                {
                    throw new DomainValidationException(
                        $"Column '{pbCol.Title}' on '{pb.Name}' has reached its WIP limit of {pbCol.WipLimit.Value}.",
                        "WIP limit reached"
                    );
                }
            }
        }
    }

    public static IReadOnlyList<CardLinkViewDto> MapCardLinks(
        Card card,
        IReadOnlySet<Guid>? accessibleBoardIds = null
    )
    {
        var list = new List<CardLinkViewDto>();

        foreach (var link in card.OutgoingLinks ?? [])
        {
            if (link.TargetCard is null)
            {
                continue;
            }

            var other = link.TargetCard;
            var isCrossBoard = other.BoardId != card.BoardId;
            var restricted =
                isCrossBoard
                && accessibleBoardIds is not null
                && !accessibleBoardIds.Contains(other.BoardId);

            var direction = link.LinkType switch
            {
                CardLinkType.Blocks => CardLinkDirection.Blocks,
                CardLinkType.RelatedTo => CardLinkDirection.RelatedTo,
                CardLinkType.ParentOf => CardLinkDirection.ParentOf,
                CardLinkType.Duplicates => CardLinkDirection.Duplicates,
                _ => CardLinkDirection.RelatedTo,
            };

            list.Add(
                new CardLinkViewDto(
                    link.Id,
                    link.TargetCardId,
                    restricted ? "RESTRICTED" : other.CardKey,
                    restricted ? "Restricted item (no board access)" : other.Title,
                    other.Column?.Stage ?? ColumnStage.Active,
                    other.IsArchived,
                    direction,
                    link.CreatedAt,
                    OtherBoardId: restricted ? null : other.BoardId,
                    OtherBoardTitle: restricted
                        ? "Restricted project"
                        : (isCrossBoard ? other.Board?.Title : null),
                    IsRestricted: restricted
                )
            );
        }

        foreach (var link in card.IncomingLinks ?? [])
        {
            if (link.SourceCard is null)
            {
                continue;
            }

            var other = link.SourceCard;
            var isCrossBoard = other.BoardId != card.BoardId;
            var restricted =
                isCrossBoard
                && accessibleBoardIds is not null
                && !accessibleBoardIds.Contains(other.BoardId);

            var direction = link.LinkType switch
            {
                CardLinkType.Blocks => CardLinkDirection.BlockedBy,
                CardLinkType.RelatedTo => CardLinkDirection.RelatedTo,
                CardLinkType.ParentOf => CardLinkDirection.SubCardOf,
                CardLinkType.Duplicates => CardLinkDirection.DuplicatedBy,
                _ => CardLinkDirection.RelatedTo,
            };

            list.Add(
                new CardLinkViewDto(
                    link.Id,
                    link.SourceCardId,
                    restricted ? "RESTRICTED" : other.CardKey,
                    restricted ? "Restricted item (no board access)" : other.Title,
                    other.Column?.Stage ?? ColumnStage.Active,
                    other.IsArchived,
                    direction,
                    link.CreatedAt,
                    OtherBoardId: restricted ? null : other.BoardId,
                    OtherBoardTitle: restricted
                        ? "Restricted project"
                        : (isCrossBoard ? other.Board?.Title : null),
                    IsRestricted: restricted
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

    public static CardSummaryDto MapCardSummary(Card card) => MapCardSummary(card, null);

    public static CardSummaryDto MapCardSummary(
        Card card,
        IReadOnlyDictionary<Guid, ChildCardRollup>? rollups
    )
    {
        var checklists = card.Checklists ?? [];
        var checklistItemCount = checklists.Sum(cl => cl.Items.Count);
        var completedChecklistItemCount = checklists.Sum(cl => cl.Items.Count(i => i.IsCompleted));
        var (isBlocked, activeBlockerCount) = ComputeBlockedMetrics(card);
        var linkCount = (card.OutgoingLinks?.Count ?? 0) + (card.IncomingLinks?.Count ?? 0);
        ChildCardRollup? rollup = null;
        rollups?.TryGetValue(card.Id, out rollup);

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
            ComputeTotalTrackedSeconds(card),
            card.WorkItemTypeId,
            card.WorkItemType?.Name ?? "Task",
            card.WorkItemType?.Icon ?? "check_box",
            card.WorkItemType?.Color ?? "#2563eb",
            card.WorkItemType?.HierarchyLevel ?? 0,
            card.ParentCardId,
            card.ParentCard?.CardKey,
            card.ParentCard?.Title,
            card.ParentCard?.WorkItemType?.Color ?? (card.ParentCardId.HasValue ? "#9333ea" : null),
            card.ColumnEnteredAt == default ? card.CreatedAt : card.ColumnEnteredAt,
            card.RecurrenceFrequency,
            card.RecurrenceIntervalDays,
            card.RecurrenceMode,
            card.RecurrenceTargetColumnId,
            card.NextRequeueAt,
            card.LastRequeuedAt,
            card.RecurrenceResetChecklists,
            card.Resolution,
            card.RecurrenceIntervalUnit,
            card.RecurrenceIntervalValue,
            card.RecurrenceDaysOfWeek,
            card.RecurrenceDayOfMonth,
            card.RecurrenceRequeueImmediately,
            card.IsFlagged,
            card.FlagNote,
            card.FlaggedAt,
            card.RecurrenceMonthlyPattern,
            card.RecurrenceMonthlyOrdinal,
            card.RecurrenceMonthlyDayType,
            card.EstimatedMinutes,
            rollup?.TotalCount ?? 0,
            rollup?.CompletedCount ?? 0,
            rollup?.TotalStoryPoints ?? 0m,
            rollup?.CompletedStoryPoints ?? 0m
        );
    }

    public static IQueryable<Card> LoadCardSummaryQuery(
        AppDbContext dbContext,
        bool asNoTracking = true
    )
    {
        var query = asNoTracking ? dbContext.Cards.AsNoTracking() : dbContext.Cards;
        return query
            .AsSplitQuery()
            .Include(c => c.WorkItemType)
            .Include(c => c.ParentCard)
                .ThenInclude(p => p!.WorkItemType)
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
                .ThenInclude(a => a.User)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Include(c => c.Comments)
            .Include(c => c.Attachments)
            .Include(c => c.CustomFieldValues)
            .Include(c => c.TimeEntries)
            .Include(c => c.OutgoingLinks)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column);
    }

    public static IQueryable<Card> LoadCardDetailQuery(
        AppDbContext dbContext,
        bool asNoTracking = true
    )
    {
        return LoadCardSummaryQuery(dbContext, asNoTracking)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
                    .ThenInclude(i => i.Assignee)
            .Include(c => c.Comments)
                .ThenInclude(cm => cm.Author)
            .Include(c => c.Activities)
                .ThenInclude(a => a.ActorUser)
            .Include(c => c.Attachments)
                .ThenInclude(a => a.UploadedByUser)
            .Include(c => c.TimeEntries)
                .ThenInclude(t => t.User)
            .Include(c => c.ChildCards)
                .ThenInclude(ch => ch.Column)
            .Include(c => c.ChildCards)
                .ThenInclude(ch => ch.WorkItemType)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Board)
            .Include(c => c.OutgoingLinks)
                .ThenInclude(l => l.TargetCard)
                    .ThenInclude(tc => tc.Column)
            .Include(c => c.OutgoingLinks)
                .ThenInclude(l => l.TargetCard)
                    .ThenInclude(tc => tc.Board);
    }

    public static CardDetailDto MapCardDetail(
        Card card,
        IReadOnlySet<Guid>? accessibleBoardIds = null
    )
    {
        var checklists = card
            .Checklists.OrderBy(cl => cl.Position, StringComparer.Ordinal)
            .Select(MapChecklist)
            .ToList();

        var comments = card
            .Comments.OrderBy(cm => cm.CreatedAt)
            .Select(cm => new CardCommentDto(
                cm.Id,
                cm.CardId,
                cm.AuthorId,
                cm.Author?.Username ?? "Unknown",
                cm.BodyMarkdown,
                cm.IsEdited,
                cm.CreatedAt,
                cm.ModifiedAt
            ))
            .ToList();

        var allActivities = card.Activities.OrderByDescending(a => a.OccurredAt).ToList();
        var totalActivityCount = allActivities.Count;
        var activities = allActivities
            .Take(50)
            .Select(a => new CardActivityDto(
                a.Id,
                a.BoardId,
                a.CardId,
                a.ActorUserId,
                a.ActorUser?.Username ?? "System",
                a.EventType,
                a.FromColumnId,
                a.ToColumnId,
                a.FromStage,
                a.ToStage,
                a.Summary,
                a.OccurredAt,
                CardActivityChangeFormatter.DeserializeChanges(a.ChangesJson),
                a.ClientAttribution
            ))
            .ToList();

        var attachments = card
            .Attachments.OrderByDescending(a => a.CreatedAt)
            .Select(a => new CardAttachmentDto(
                a.Id,
                a.CardId,
                a.BoardId,
                a.UploadedByUserId,
                a.UploadedByUser?.Username ?? "Unknown",
                a.OriginalFileName,
                a.ContentType,
                a.ByteSize,
                a.IsImage,
                !string.IsNullOrEmpty(a.ThumbnailStorageKey),
                card.CoverAttachmentId == a.Id,
                a.CreatedAt
            ))
            .ToList();

        var links = MapCardLinks(card, accessibleBoardIds);
        var (isBlocked, activeBlockerCount) = ComputeBlockedMetrics(card);
        var customFieldValues = MapCustomFieldValues(card);
        var timeEntries = card
            .TimeEntries.OrderByDescending(t => t.StartedAt)
            .Select(t => new CardTimeEntryDto(
                t.Id,
                t.BoardId,
                t.CardId,
                t.UserId,
                t.User?.Username ?? "Unknown",
                t.StartedAt,
                t.EndedAt,
                t.EndedAt.HasValue
                    ? Math.Max(0, t.DurationSeconds)
                    : Math.Max(
                        0,
                        (int)Math.Round((DateTimeOffset.UtcNow - t.StartedAt).TotalSeconds)
                    ),
                t.Note,
                t.IsManual,
                t.CreatedAt
            ))
            .ToList();
        var totalTrackedSeconds = ComputeTotalTrackedSeconds(card);
        var childCards = (card.ChildCards ?? [])
            .Where(ch => !ch.IsArchived)
            .OrderBy(ch => ch.CardNumber)
            .Select(ch => new ChildCardSummaryDto(
                ch.Id,
                ch.CardKey,
                ch.Title,
                ch.ColumnId,
                ch.Column?.Title ?? "Unknown",
                ch.Column?.Stage ?? ColumnStage.Active,
                ch.WorkItemType?.Name ?? "Task",
                ch.WorkItemType?.Icon ?? "check_box",
                ch.WorkItemType?.Color ?? "#2563eb",
                ch.Priority
            ))
            .ToList();

        return new CardDetailDto(
            card.Id,
            card.BoardId,
            card.ColumnId,
            card.SwimlaneId,
            card.CardNumber,
            card.CardKey,
            card.Title,
            card.DescriptionMarkdown,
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
            isBlocked,
            activeBlockerCount,
            card.Labels.Select(l => l.LabelId).ToList(),
            card.Assignees.Select(a => new CardAssigneeDto(a.UserId, a.User?.Username ?? "Unknown"))
                .OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            checklists,
            comments,
            activities,
            attachments,
            links,
            card.CreatedAt,
            card.ModifiedAt,
            customFieldValues,
            timeEntries,
            totalTrackedSeconds,
            card.WorkItemTypeId,
            card.WorkItemType?.Name ?? "Task",
            card.WorkItemType?.Icon ?? "check_box",
            card.WorkItemType?.Color ?? "#2563eb",
            card.WorkItemType?.HierarchyLevel ?? 0,
            card.ParentCardId,
            card.ParentCard?.CardKey,
            card.ParentCard?.Title,
            card.ParentCard?.WorkItemType?.Color ?? (card.ParentCardId.HasValue ? "#9333ea" : null),
            childCards,
            card.ColumnEnteredAt == default ? card.CreatedAt : card.ColumnEnteredAt,
            card.RecurrenceFrequency,
            card.RecurrenceIntervalDays,
            card.RecurrenceMode,
            card.RecurrenceTargetColumnId,
            card.NextRequeueAt,
            card.LastRequeuedAt,
            card.RecurrenceResetChecklists,
            card.Resolution,
            card.RecurrenceIntervalUnit,
            card.RecurrenceIntervalValue,
            card.RecurrenceDaysOfWeek,
            card.RecurrenceDayOfMonth,
            card.RecurrenceRequeueImmediately,
            card.IsFlagged,
            card.FlagNote,
            card.FlaggedAt,
            card.RecurrenceMonthlyPattern,
            card.RecurrenceMonthlyOrdinal,
            card.RecurrenceMonthlyDayType,
            card.EstimatedMinutes,
            totalActivityCount
        );
    }

    public static CardChecklistDto MapChecklist(CardChecklist checklist) =>
        new(
            checklist.Id,
            checklist.CardId,
            checklist.Title,
            checklist.Position,
            checklist
                .Items.OrderBy(i => i.Position, StringComparer.Ordinal)
                .Select(i => MapChecklistItem(i, i.Assignee?.Username))
                .ToList()
        );

    public static CardChecklistItemDto MapChecklistItem(
        CardChecklistItem item,
        string? assigneeUsername
    ) =>
        new(
            item.Id,
            item.ChecklistId,
            item.Title,
            item.IsCompleted,
            item.Position,
            item.DueDate,
            item.AssigneeId,
            assigneeUsername
        );

    public static async Task<CardDetailDto> LoadCardDetailAsync(
        AppDbContext dbContext,
        Guid cardId,
        CancellationToken cancellationToken = default,
        Guid? viewerUserId = null
    )
    {
        var card =
            await LoadCardDetailQuery(dbContext, asNoTracking: true)
                .FirstOrDefaultAsync(c => c.Id == cardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var accessibleBoardIds = viewerUserId.HasValue
            ? await LoadAccessibleBoardIdsAsync(dbContext, viewerUserId.Value, cancellationToken)
            : null;
        return MapCardDetail(card, accessibleBoardIds);
    }

    public static CardSortKey ToCardSortKey(Card card) =>
        new(
            card.Id,
            card.ColumnId,
            card.SwimlaneId,
            card.Position,
            card.CardNumber,
            card.Title,
            card.Priority,
            card.DueDate,
            card.StoryPoints,
            card.CreatedAt,
            card.ModifiedAt,
            card.ColumnEnteredAt,
            card.IsArchived
        );

    public static Task<BoardDetailDto> LoadBoardDetailAsync(
        AppDbContext dbContext,
        Guid userId,
        Guid boardId,
        bool includeArchivedCards = false,
        CancellationToken cancellationToken = default
    ) =>
        LoadBoardDetailAsync(
            dbContext,
            userId,
            boardId,
            includeArchivedCards,
            applyStageCardLimit: false,
            stageCardLimitOverride: null,
            sortBy: null,
            sortDir: null,
            cancellationToken
        );

    public static Task<BoardDetailDto> LoadBoardDetailAsync(
        AppDbContext dbContext,
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride = null,
        CancellationToken cancellationToken = default
    ) =>
        LoadBoardDetailAsync(
            dbContext,
            userId,
            boardId,
            includeArchivedCards,
            applyStageCardLimit,
            stageCardLimitOverride,
            sortBy: null,
            sortDir: null,
            cancellationToken
        );

    public static async Task<BoardDetailDto> LoadBoardDetailAsync(
        AppDbContext dbContext,
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride,
        string? sortBy,
        string? sortDir,
        CancellationToken cancellationToken = default
    )
    {
        var (_, membership) = await RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var board =
            await dbContext
                .Boards.AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Members)
                    .ThenInclude(m => m.User)
                .Include(b => b.Columns)
                .Include(b => b.Swimlanes)
                .Include(b => b.Labels)
                .Include(b => b.CustomFields)
                .Include(b => b.WorkItemTypes)
                    .ThenInclude(t => t.AllowedStatuses)
                .Include(b => b.ProjectBoards)
                    .ThenInclude(pb => pb.FilteredWorkItemTypes)
                .Include(b => b.ProjectBoards)
                    .ThenInclude(pb => pb.Columns)
                        .ThenInclude(c => c.MappedStatuses)
                .FirstOrDefaultAsync(b => b.Id == boardId, cancellationToken)
            ?? throw new NotFoundException($"Board '{boardId}' was not found.");

        var featureSettings = BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson);
        var rawSortField = !string.IsNullOrWhiteSpace(sortBy)
            ? sortBy
            : featureSettings.DefaultCardSortField;
        var rawSortDir = !string.IsNullOrWhiteSpace(sortBy)
            ? sortDir
            : featureSettings.DefaultCardSortDirection;
        var effectiveSortField = BoardCardSort.NormalizeField(rawSortField);
        var effectiveSortDir = BoardCardSort.NormalizeDirection(effectiveSortField, rawSortDir);

        var activeColumns = board
            .Columns.Where(c => !c.IsArchived)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ToList();

        var projectedCardsQuery = dbContext.Cards.AsNoTracking().Where(c => c.BoardId == boardId);

        if (!includeArchivedCards)
        {
            projectedCardsQuery = projectedCardsQuery.Where(c =>
                !c.IsArchived && !c.Column.IsArchived
            );
        }

        var rawProjectedCards = await projectedCardsQuery
            .Select(c => new
            {
                c.Id,
                c.ColumnId,
                c.SwimlaneId,
                c.Position,
                c.CardNumber,
                c.Title,
                c.Priority,
                c.DueDate,
                c.StoryPoints,
                c.CreatedAt,
                c.ModifiedAt,
                c.ColumnEnteredAt,
                c.CompletedAt,
                c.IsArchived,
            })
            .ToListAsync(cancellationToken);

        var completedAtById = rawProjectedCards.ToDictionary(c => c.Id, c => c.CompletedAt);

        var projectedCards = rawProjectedCards
            .Select(c => new CardSortKey(
                c.Id,
                c.ColumnId,
                c.SwimlaneId,
                c.Position,
                c.CardNumber,
                c.Title,
                c.Priority,
                c.DueDate,
                c.StoryPoints,
                c.CreatedAt,
                c.ModifiedAt,
                c.ColumnEnteredAt,
                c.IsArchived
            ))
            .ToList();

        var columnStageById = activeColumns.ToDictionary(c => c.Id, c => c.Stage);
        var doneRetentionDays = BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(
            featureSettings.DoneCardRetentionDays
        );
        DateTimeOffset? doneRetentionCutoff =
            doneRetentionDays > 0 ? DateTimeOffset.UtcNow.AddDays(-doneRetentionDays) : null;

        bool IsExpiredDone(CardSortKey item)
        {
            if (
                !doneRetentionCutoff.HasValue
                || item.IsArchived
                || !columnStageById.TryGetValue(item.ColumnId, out var stage)
                || stage != ColumnStage.Done
            )
            {
                return false;
            }

            var referenceAt = completedAtById.GetValueOrDefault(item.Id) ?? item.ColumnEnteredAt;
            return referenceAt < doneRetentionCutoff.Value;
        }

        var hiddenDoneColumnCardCounts = new Dictionary<Guid, int>();
        var columnCardCounts = activeColumns.ToDictionary(col => col.Id, _ => 0);
        foreach (var item in projectedCards)
        {
            if (item.IsArchived)
            {
                continue;
            }

            var expiredDone = IsExpiredDone(item);
            if (expiredDone)
            {
                hiddenDoneColumnCardCounts[item.ColumnId] =
                    hiddenDoneColumnCardCounts.GetValueOrDefault(item.ColumnId) + 1;
            }

            if (
                !(applyStageCardLimit && expiredDone)
                && columnCardCounts.TryGetValue(item.ColumnId, out var currentCount)
            )
            {
                columnCardCounts[item.ColumnId] = currentCount + 1;
            }
        }

        var effectiveLimit = applyStageCardLimit
            ? BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(
                stageCardLimitOverride ?? featureSettings.InitialColumnCardLimit
            )
            : 0;

        List<Guid> selectedCardIds;
        if (!applyStageCardLimit)
        {
            selectedCardIds = projectedCards.Select(c => c.Id).ToList();
        }
        else if (effectiveLimit <= 0)
        {
            selectedCardIds = projectedCards
                .Where(c => !IsExpiredDone(c))
                .Select(c => c.Id)
                .ToList();
        }
        else
        {
            selectedCardIds = [];
            foreach (var group in projectedCards.GroupBy(c => c.ColumnId))
            {
                var isLimitedStage =
                    columnStageById.TryGetValue(group.Key, out var stage)
                    && (stage == ColumnStage.Backlog || stage == ColumnStage.Done);

                if (!isLimitedStage)
                {
                    selectedCardIds.AddRange(group.Select(c => c.Id));
                    continue;
                }

                var activeInGroup = BoardCardSort
                    .OrderCards(
                        group.Where(c => !c.IsArchived && !IsExpiredDone(c)),
                        c => c,
                        effectiveSortField,
                        effectiveSortDir
                    )
                    .Take(effectiveLimit)
                    .Select(c => c.Id);
                selectedCardIds.AddRange(activeInGroup);

                if (includeArchivedCards)
                {
                    selectedCardIds.AddRange(group.Where(c => c.IsArchived).Select(c => c.Id));
                }
            }
        }

        var cards =
            selectedCardIds.Count == 0
                ? []
                : await LoadCardSummaryQuery(dbContext, asNoTracking: true)
                    .Where(c => selectedCardIds.Contains(c.Id))
                    .ToListAsync(cancellationToken);

        var columns = activeColumns
            .Select(col => new BoardColumnDto(
                col.Id,
                col.BoardId,
                col.Title,
                col.Position,
                col.Color,
                col.Icon,
                col.WipLimit,
                col.EnforceWipLimit,
                col.Stage,
                col.IsCollapsed,
                col.IsArchived,
                col.ArchivedAt
            ))
            .ToList();

        var swimlanes = board
            .Swimlanes.Where(s => !s.IsArchived)
            .OrderBy(s => s.Position, StringComparer.Ordinal)
            .Select(lane => new BoardSwimlaneDto(
                lane.Id,
                lane.BoardId,
                lane.Title,
                lane.Position,
                lane.Color,
                lane.IsCollapsed,
                lane.IsArchived,
                lane.ArchivedAt
            ))
            .ToList();

        var labels = board
            .Labels.OrderBy(l => l.Position)
            .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(label => new BoardLabelDto(
                label.Id,
                label.BoardId,
                label.Name,
                label.Color,
                label.Position
            ))
            .ToList();

        var members = board
            .Members.OrderBy(m => m.Role)
            .ThenBy(m => m.User.Username, StringComparer.OrdinalIgnoreCase)
            .Select(m => new BoardMemberSummaryDto(
                m.UserId,
                m.User.Username,
                m.Role,
                m.IsFavorite,
                m.FolderId
            ))
            .ToList();

        var cardRollups = await ComputeChildRollupsAsync(
            dbContext,
            cards.Select(c => c.Id).ToList(),
            cancellationToken
        );

        var mappedCards = BoardCardSort
            .OrderCards(cards, ToCardSortKey, effectiveSortField, effectiveSortDir)
            .Select(c => MapCardSummary(c, cardRollups))
            .ToList();

        var customFields = board
            .CustomFields.OrderBy(f => f.Position, StringComparer.Ordinal)
            .Select(f => new BoardCustomFieldDto(
                f.Id,
                f.BoardId,
                f.Name,
                f.FieldType,
                DeserializeFieldOptions(f.OptionsJson),
                f.ShowOnCardFace,
                f.Position,
                f.CreatedAt,
                f.ModifiedAt
            ))
            .ToList();

        var rawSavedViews = await dbContext
            .SavedBoardViews.AsNoTracking()
            .Include(v => v.CreatedByUser)
            .Where(v => v.BoardId == boardId && (v.IsShared || v.CreatedByUserId == userId))
            .ToListAsync(cancellationToken);

        var savedViews = rawSavedViews
            .OrderByDescending(v => v.IsDefault)
            .ThenByDescending(v => v.IsShared)
            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new SavedBoardViewDto(
                v.Id,
                v.BoardId,
                v.CreatedByUserId,
                v.CreatedByUser.Username,
                v.Name,
                v.ViewMode,
                v.FilterJson,
                v.IsShared,
                v.CreatedAt,
                v.ModifiedAt,
                v.IsDefault
            ))
            .ToList();

        var activeStatusIds = board.Columns.Where(c => !c.IsArchived).Select(c => c.Id).ToHashSet();
        var workItemTypes =
            board.WorkItemTypes.Count > 0
                ? board
                    .WorkItemTypes.OrderBy(t => t.Position, StringComparer.Ordinal)
                    .Select(t => ProjectWorkflowDefaultsHelper.MapWorkItemType(t, activeStatusIds))
                    .ToList()
                : ProjectWorkflowDefaultsHelper
                    .BuildDefaultWorkItemTypes(boardId)
                    .OrderBy(t => t.Position, StringComparer.Ordinal)
                    .Select(t => ProjectWorkflowDefaultsHelper.MapWorkItemType(t, activeStatusIds))
                    .ToList();

        var projectBoards =
            board.ProjectBoards.Count > 0
                ? board
                    .ProjectBoards.OrderBy(pb => pb.Position, StringComparer.Ordinal)
                    .Select(pb =>
                        ProjectWorkflowDefaultsHelper.MapProjectBoard(pb, activeStatusIds)
                    )
                    .ToList()
                :
                [
                    ProjectWorkflowDefaultsHelper.MapProjectBoard(
                        ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(
                            boardId,
                            activeColumns
                        ),
                        activeStatusIds
                    ),
                ];

        var loadedCardIds = cards.Select(c => c.Id).ToHashSet();
        var dependencyEdges =
            loadedCardIds.Count == 0
                ? []
                : await dbContext
                    .CardLinks.AsNoTracking()
                    .Where(l =>
                        l.LinkType == CardLinkType.Blocks
                        && loadedCardIds.Contains(l.SourceCardId)
                        && loadedCardIds.Contains(l.TargetCardId)
                    )
                    .Select(l => new BoardDependencyEdgeDto(l.Id, l.SourceCardId, l.TargetCardId))
                    .ToListAsync(cancellationToken);

        return new BoardDetailDto(
            board.Id,
            board.Title,
            board.Description,
            board.KeyPrefix,
            board.Icon,
            board.AccentColor,
            board.BackgroundType,
            board.BackgroundValue,
            board.DefaultCardDensity,
            membership.Role,
            membership.IsFavorite,
            membership.FolderId,
            board.IsArchived,
            board.ArchivedAt,
            board.CreatedAt,
            board.ModifiedAt,
            members,
            columns,
            swimlanes,
            labels,
            mappedCards,
            customFields,
            savedViews,
            workItemTypes,
            projectBoards,
            featureSettings,
            columnCardCounts,
            hiddenDoneColumnCardCounts.Count > 0 ? hiddenDoneColumnCardCounts : null,
            board.TimeZoneId,
            dependencyEdges
        );
    }

    public static async Task<string> NextCardPositionInColumnAsync(
        AppDbContext dbContext,
        Guid boardId,
        Guid columnId,
        Guid? swimlaneId,
        CancellationToken cancellationToken = default
    )
    {
        var positions = (
            await dbContext
                .Cards.AsNoTracking()
                .Where(c =>
                    c.BoardId == boardId
                    && c.ColumnId == columnId
                    && c.SwimlaneId == swimlaneId
                    && !c.IsArchived
                )
                .Select(c => c.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        return FractionalIndex.GenerateKeyBetween(positions.LastOrDefault(), null);
    }

    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> CardNumberLocks = new();

    public static async Task<int> AllocateCardNumbersAsync(
        AppDbContext dbContext,
        Guid boardId,
        int count = 1,
        CancellationToken cancellationToken = default
    )
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Count must be at least 1.");
        }

        var localBoard = dbContext.Boards.Local.FirstOrDefault(b => b.Id == boardId);
        if (localBoard is not null && dbContext.Entry(localBoard).State == EntityState.Added)
        {
            var localStart = localBoard.NextCardNumber;
            localBoard.NextCardNumber = localStart + count;
            return localStart;
        }

        if (!dbContext.Database.IsRelational())
        {
            var gate = CardNumberLocks.GetOrAdd(boardId, static _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            try
            {
                var board = localBoard;
                if (board is null)
                {
                    board =
                        await dbContext.Boards.FirstOrDefaultAsync(
                            b => b.Id == boardId,
                            cancellationToken
                        ) ?? throw new NotFoundException($"Board '{boardId}' was not found.");
                }
                else if (dbContext.Entry(board).State == EntityState.Unchanged)
                {
                    await dbContext.Entry(board).ReloadAsync(cancellationToken);
                }

                var allocatedStart = board.NextCardNumber;
                board.NextCardNumber = allocatedStart + count;
                await dbContext.SaveChangesAsync(cancellationToken);
                return allocatedStart;
            }
            finally
            {
                gate.Release();
            }
        }

        var connection = dbContext.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandText = """
                UPDATE Boards
                SET NextCardNumber = NextCardNumber + @count
                OUTPUT INSERTED.NextCardNumber
                WHERE Id = @boardId;
                """;
            var pCount = cmd.CreateParameter();
            pCount.ParameterName = "@count";
            pCount.Value = count;
            cmd.Parameters.Add(pCount);

            var pBoardId = cmd.CreateParameter();
            pBoardId.ParameterName = "@boardId";
            pBoardId.Value = boardId;
            cmd.Parameters.Add(pBoardId);

            var scalar = await cmd.ExecuteScalarAsync(cancellationToken);
            if (scalar is null || scalar == DBNull.Value)
            {
                throw new NotFoundException($"Board '{boardId}' was not found.");
            }

            var insertedNext = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
            if (localBoard is not null)
            {
                var prop = dbContext.Entry(localBoard).Property(b => b.NextCardNumber);
                prop.CurrentValue = insertedNext;
                prop.OriginalValue = insertedNext;
                prop.IsModified = false;
            }

            return insertedNext - count;
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    public static async Task<bool> RebalanceContainerPositionsIfNeededAsync(
        AppDbContext dbContext,
        Guid boardId,
        Guid columnId,
        Guid? swimlaneId,
        string? candidatePosition,
        CancellationToken cancellationToken = default
    )
    {
        if (!FractionalIndex.NeedsRebalance(candidatePosition))
        {
            return false;
        }

        var cardsInContainer = await dbContext
            .Cards.Where(c =>
                c.BoardId == boardId
                && c.ColumnId == columnId
                && c.SwimlaneId == swimlaneId
                && !c.IsArchived
            )
            .ToListAsync(cancellationToken);

        var localExtras = dbContext
            .Cards.Local.Where(c =>
                dbContext.Entry(c).State != EntityState.Deleted
                && c.BoardId == boardId
                && c.ColumnId == columnId
                && c.SwimlaneId == swimlaneId
                && !c.IsArchived
                && cardsInContainer.All(existing => existing.Id != c.Id)
            )
            .ToList();

        cardsInContainer.AddRange(localExtras);
        if (cardsInContainer.Count == 0)
        {
            return false;
        }

        var ordered = cardsInContainer
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .ThenBy(c => c.CardNumber)
            .ToList();

        var freshKeys = FractionalIndex.GenerateNKeysBetween(null, null, ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Position = freshKeys[i];
        }

        return true;
    }

    public static string ExpandTitleTokens(string pattern, DateTimeOffset utcNow)
    {
        var expanded = pattern
            .Replace("{{date}}", utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Replace("{{weekday}}", utcNow.ToString("dddd", CultureInfo.InvariantCulture))
            .Replace("{{month}}", utcNow.ToString("MMMM", CultureInfo.InvariantCulture))
            .Replace("{{year}}", utcNow.ToString("yyyy", CultureInfo.InvariantCulture))
            .Trim();

        if (string.IsNullOrWhiteSpace(expanded))
        {
            expanded = "Untitled Card";
        }

        return expanded.Length > 300 ? expanded[..300] : expanded;
    }

    public static async Task ApplyTemplateLabelsAndChecklistsAsync(
        AppDbContext dbContext,
        Guid boardId,
        Guid cardId,
        IReadOnlyList<Guid> labelIds,
        IReadOnlyList<CardTemplateChecklistDef> checklists,
        CancellationToken cancellationToken = default
    )
    {
        if (labelIds.Count > 0)
        {
            var existingLabelIds = await dbContext
                .BoardLabels.AsNoTracking()
                .Where(l => l.BoardId == boardId)
                .Select(l => l.Id)
                .ToListAsync(cancellationToken);
            var labelSet = existingLabelIds.ToHashSet();

            foreach (var labelId in labelIds.Distinct())
            {
                if (labelSet.Contains(labelId))
                {
                    dbContext.CardLabels.Add(new CardLabel { CardId = cardId, LabelId = labelId });
                }
            }
        }

        if (checklists.Count > 0)
        {
            var clKeys = FractionalIndex.GenerateNKeysBetween(null, null, checklists.Count);
            for (var i = 0; i < checklists.Count; i++)
            {
                var def = checklists[i];
                var checklist = new CardChecklist
                {
                    Id = Guid.NewGuid(),
                    CardId = cardId,
                    Title = def.Title,
                    Position = clKeys[i],
                };
                dbContext.CardChecklists.Add(checklist);

                if (def.Items.Count > 0)
                {
                    var itemKeys = FractionalIndex.GenerateNKeysBetween(
                        null,
                        null,
                        def.Items.Count
                    );
                    for (var j = 0; j < def.Items.Count; j++)
                    {
                        dbContext.CardChecklistItems.Add(
                            new CardChecklistItem
                            {
                                Id = Guid.NewGuid(),
                                ChecklistId = checklist.Id,
                                Title = def.Items[j],
                                Position = itemKeys[j],
                            }
                        );
                    }
                }
            }
        }
    }

    public static IReadOnlyList<string> ExtractMentions(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return MentionRegex
            .Matches(text)
            .Select(m => m.Groups[1].Value)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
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

    public static async Task<(
        List<(string StorageKey, string? ThumbnailStorageKey)> FileKeys,
        List<string> RevokedShareTokens
    )> StageBoardDeletionAsync(
        AppDbContext dbContext,
        Board board,
        CancellationToken cancellationToken = default
    )
    {
        var boardId = board.Id;
        var cardIds = await dbContext
            .Cards.Where(c => c.BoardId == boardId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var attachments = await dbContext
            .CardAttachments.Where(a => a.BoardId == boardId)
            .ToListAsync(cancellationToken);
        var fileKeysToDelete = attachments
            .Select(a => (a.StorageKey, a.ThumbnailStorageKey))
            .ToList();
        dbContext.CardAttachments.RemoveRange(attachments);

        var links = await dbContext
            .CardLinks.Where(l =>
                l.BoardId == boardId
                || cardIds.Contains(l.SourceCardId)
                || cardIds.Contains(l.TargetCardId)
            )
            .ToListAsync(cancellationToken);
        dbContext.CardLinks.RemoveRange(links);

        var shareLinks = await dbContext
            .BoardShareLinks.Where(s => s.BoardId == boardId)
            .ToListAsync(cancellationToken);
        var revokedShareTokens = shareLinks.Where(s => s.IsActive).Select(s => s.Token).ToList();
        dbContext.BoardShareLinks.RemoveRange(shareLinks);

        var activities = await dbContext
            .CardActivities.Where(a => a.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.CardActivities.RemoveRange(activities);

        var customFieldValues = await dbContext
            .CardCustomFieldValues.Where(v => v.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.CardCustomFieldValues.RemoveRange(customFieldValues);

        var timeEntries = await dbContext
            .CardTimeEntries.Where(t => t.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.CardTimeEntries.RemoveRange(timeEntries);

        var customFields = await dbContext
            .BoardCustomFields.Where(f => f.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardCustomFields.RemoveRange(customFields);

        var savedViews = await dbContext
            .SavedBoardViews.Where(v => v.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.SavedBoardViews.RemoveRange(savedViews);

        var recurringRules = await dbContext
            .RecurringCardRules.Where(r => r.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.RecurringCardRules.RemoveRange(recurringRules);

        var cardTemplates = await dbContext
            .CardTemplates.Where(t => t.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.CardTemplates.RemoveRange(cardTemplates);

        var automationRules = await dbContext
            .BoardAutomationRules.Where(a => a.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardAutomationRules.RemoveRange(automationRules);

        var webhooks = await dbContext
            .BoardWebhooks.Where(w => w.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardWebhooks.RemoveRange(webhooks);

        var boardNotifications = await dbContext
            .UserNotifications.Where(n =>
                n.BoardId == boardId || (n.CardId.HasValue && cardIds.Contains(n.CardId.Value))
            )
            .ToListAsync(cancellationToken);
        dbContext.UserNotifications.RemoveRange(boardNotifications);

        if (cardIds.Count > 0)
        {
            var cardLabels = await dbContext
                .CardLabels.Where(cl => cardIds.Contains(cl.CardId))
                .ToListAsync(cancellationToken);
            dbContext.CardLabels.RemoveRange(cardLabels);

            var cardAssignees = await dbContext
                .CardAssignees.Where(ca => cardIds.Contains(ca.CardId))
                .ToListAsync(cancellationToken);
            dbContext.CardAssignees.RemoveRange(cardAssignees);

            var focusPins = await dbContext
                .UserFocusPins.Where(p => cardIds.Contains(p.CardId))
                .ToListAsync(cancellationToken);
            dbContext.UserFocusPins.RemoveRange(focusPins);

            var comments = await dbContext
                .CardComments.Where(cm => cardIds.Contains(cm.CardId))
                .ToListAsync(cancellationToken);
            dbContext.CardComments.RemoveRange(comments);

            var checklists = await dbContext
                .CardChecklists.Include(cl => cl.Items)
                .Where(cl => cardIds.Contains(cl.CardId))
                .ToListAsync(cancellationToken);
            foreach (var checklist in checklists)
            {
                dbContext.CardChecklistItems.RemoveRange(checklist.Items);
            }
            dbContext.CardChecklists.RemoveRange(checklists);

            var cards = await dbContext
                .Cards.Where(c => c.BoardId == boardId)
                .ToListAsync(cancellationToken);
            foreach (var c in cards)
            {
                c.ParentCardId = null;
                c.WorkItemTypeId = null;
            }
            dbContext.Cards.RemoveRange(cards);
        }

        var subBoardColStatuses = await dbContext
            .ProjectBoardColumnStatuses.Where(x =>
                x.ProjectBoardColumn.ProjectBoard.BoardId == boardId
            )
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoardColumnStatuses.RemoveRange(subBoardColStatuses);

        var subBoardCols = await dbContext
            .ProjectBoardColumns.Where(x => x.ProjectBoard.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoardColumns.RemoveRange(subBoardCols);

        var subBoardTypes = await dbContext
            .ProjectBoardWorkItemTypes.Where(x => x.ProjectBoard.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoardWorkItemTypes.RemoveRange(subBoardTypes);

        var subBoards = await dbContext
            .ProjectBoards.Where(x => x.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.ProjectBoards.RemoveRange(subBoards);

        var typeStatuses = await dbContext
            .WorkItemTypeStatuses.Where(x => x.WorkItemType.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.WorkItemTypeStatuses.RemoveRange(typeStatuses);

        var workTypes = await dbContext
            .WorkItemTypes.Where(x => x.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.WorkItemTypes.RemoveRange(workTypes);

        var columns = await dbContext
            .BoardColumns.Where(c => c.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardColumns.RemoveRange(columns);

        var swimlanes = await dbContext
            .BoardSwimlanes.Where(s => s.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardSwimlanes.RemoveRange(swimlanes);

        var labels = await dbContext
            .BoardLabels.Where(l => l.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardLabels.RemoveRange(labels);

        var members = await dbContext
            .BoardMembers.Where(m => m.BoardId == boardId)
            .ToListAsync(cancellationToken);
        dbContext.BoardMembers.RemoveRange(members);

        dbContext.Boards.Remove(board);

        return (fileKeysToDelete, revokedShareTokens);
    }
}
