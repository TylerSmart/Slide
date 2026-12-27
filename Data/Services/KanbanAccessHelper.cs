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
                CardLinkType.Duplicates => CardLinkDirection.Duplicates,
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
                CardLinkType.Duplicates => CardLinkDirection.DuplicatedBy,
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
            card.RecurrenceMonthlyDayType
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
            .Include(c => c.OutgoingLinks)
                .ThenInclude(l => l.TargetCard)
                    .ThenInclude(tc => tc.Column);
    }

    public static CardDetailDto MapCardDetail(Card card)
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

        var activities = card
            .Activities.OrderByDescending(a => a.OccurredAt)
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
                CardActivityChangeFormatter.DeserializeChanges(a.ChangesJson)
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

        var links = MapCardLinks(card);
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
            card.RecurrenceMonthlyDayType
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
        CancellationToken cancellationToken = default
    )
    {
        var card =
            await LoadCardDetailQuery(dbContext, asNoTracking: true)
                .FirstOrDefaultAsync(c => c.Id == cardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        return MapCardDetail(card);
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

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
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

        var mappedCards = BoardCardSort
            .OrderCards(cards, ToCardSortKey, effectiveSortField, effectiveSortDir)
            .Select(MapCardSummary)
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
        var workItemTypes = board
            .WorkItemTypes.OrderBy(t => t.Position, StringComparer.Ordinal)
            .Select(t => ProjectWorkflowDefaultsHelper.MapWorkItemType(t, activeStatusIds))
            .ToList();
        var projectBoards = board
            .ProjectBoards.OrderBy(pb => pb.Position, StringComparer.Ordinal)
            .Select(pb => ProjectWorkflowDefaultsHelper.MapProjectBoard(pb, activeStatusIds))
            .ToList();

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
            board.TimeZoneId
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
}
