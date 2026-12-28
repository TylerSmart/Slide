using System.Globalization;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Core.Storage;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class CardService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    IFileStorageService fileStorage,
    IAutomationRuleEngine automationRuleEngine,
    IRecurringCardService recurringCardService,
    INotificationService notificationService,
    IBoardWebhookService boardWebhookService
) : ICardService
{
    public async Task<CardDetailDto> GetCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await LoadCardDetailQuery(asNoTracking: true)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var accessibleBoardIds = await KanbanAccessHelper.LoadAccessibleBoardIdsAsync(
            dbContext,
            userId,
            cancellationToken
        );
        return MapCardDetail(card, accessibleBoardIds);
    }

    public async Task<CardDetailDto> GetCardByKeyAsync(
        Guid userId,
        Guid boardId,
        string cardKey,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var normalizedKey = cardKey.Trim().ToUpperInvariant();
        var card =
            await LoadCardDetailQuery(asNoTracking: true)
                .FirstOrDefaultAsync(
                    c => c.BoardId == boardId && c.CardKey == normalizedKey,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Card '{normalizedKey}' was not found.");

        var accessibleBoardIds = await KanbanAccessHelper.LoadAccessibleBoardIdsAsync(
            dbContext,
            userId,
            cancellationToken
        );
        return MapCardDetail(card, accessibleBoardIds);
    }

    public async Task<IReadOnlyList<CardSummaryDto>> ListArchivedCardsAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var archived = await LoadCardSummaryQuery(asNoTracking: true)
            .Where(c => c.BoardId == boardId && c.IsArchived)
            .ToListAsync(cancellationToken);

        var rollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            archived.Select(c => c.Id).ToList(),
            cancellationToken
        );

        return archived
            .OrderByDescending(c => c.ArchivedAt ?? c.ModifiedAt)
            .Select(c => KanbanAccessHelper.MapCardSummary(c, rollups))
            .ToList();
    }

    public async Task<ArchivedCardsPageDto> ListArchivedCardsPageAsync(
        Guid userId,
        Guid boardId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var normalizedSkip = Math.Max(0, skip);
        var normalizedTake = Math.Clamp(take, 1, 200);

        var archivedQuery = dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && c.IsArchived);

        var totalCount = await archivedQuery.CountAsync(cancellationToken);
        if (totalCount == 0 || normalizedSkip >= totalCount)
        {
            return new ArchivedCardsPageDto([], totalCount, normalizedSkip, normalizedTake, false);
        }

        var pageIds = await archivedQuery
            .OrderByDescending(c => c.ArchivedAt ?? c.ModifiedAt)
            .ThenBy(c => c.CardNumber)
            .Skip(normalizedSkip)
            .Take(normalizedTake)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var loaded = await LoadCardSummaryQuery(asNoTracking: true)
            .Where(c => pageIds.Contains(c.Id))
            .ToListAsync(cancellationToken);

        var orderIndex = pageIds.Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => x.idx);

        var rollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            pageIds,
            cancellationToken
        );

        var items = loaded
            .OrderBy(c => orderIndex.GetValueOrDefault(c.Id, int.MaxValue))
            .Select(c => KanbanAccessHelper.MapCardSummary(c, rollups))
            .ToList();

        var hasMore = normalizedSkip + items.Count < totalCount;
        return new ArchivedCardsPageDto(items, totalCount, normalizedSkip, normalizedTake, hasMore);
    }

    public async Task<CardActivitiesPageDto> ListCardActivitiesPageAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var cardExists = await dbContext
            .Cards.AsNoTracking()
            .AnyAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken);
        if (!cardExists)
        {
            throw new NotFoundException($"Card '{cardId}' was not found.");
        }

        var normalizedSkip = Math.Max(0, skip);
        var normalizedTake = Math.Clamp(take, 1, 200);

        var query = dbContext
            .CardActivities.AsNoTracking()
            .Include(a => a.ActorUser)
            .Where(a => a.BoardId == boardId && a.CardId == cardId);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(a => a.OccurredAt)
            .ThenByDescending(a => a.Id)
            .Skip(normalizedSkip)
            .Take(normalizedTake)
            .ToListAsync(cancellationToken);

        var items = rows.Select(a => new CardActivityDto(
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

        var hasMore = normalizedSkip + items.Count < totalCount;
        return new CardActivitiesPageDto(
            items,
            totalCount,
            normalizedSkip,
            normalizedTake,
            hasMore
        );
    }

    public Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default
    ) =>
        ListColumnCardsPageAsync(
            userId,
            boardId,
            columnIds,
            skip,
            take,
            sortBy: null,
            sortDir: null,
            cancellationToken
        );

    public Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip,
        int take,
        string? sortBy,
        string? sortDir,
        CancellationToken cancellationToken = default
    ) =>
        ListColumnCardsPageAsync(
            userId,
            boardId,
            columnIds,
            skip,
            take,
            sortBy,
            sortDir,
            excludeExpiredDone: false,
            cancellationToken
        );

    public async Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip,
        int take,
        string? sortBy,
        string? sortDir,
        bool excludeExpiredDone,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var distinctColIds = (columnIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctColIds.Count == 0)
        {
            throw new DomainValidationException(
                "At least one column ID must be provided.",
                "Invalid column filter"
            );
        }

        var validColCount = await dbContext.BoardColumns.CountAsync(
            c => c.BoardId == boardId && !c.IsArchived && distinctColIds.Contains(c.Id),
            cancellationToken
        );
        if (validColCount != distinctColIds.Count)
        {
            throw new DomainValidationException(
                "One or more columns were not found on this board.",
                "Invalid column filter"
            );
        }

        var normalizedSkip = Math.Max(0, skip);
        var normalizedTake = Math.Clamp(take, 1, 200);

        DateTimeOffset? doneRetentionCutoff = null;
        if (excludeExpiredDone)
        {
            var featureJson = await dbContext
                .Boards.AsNoTracking()
                .Where(b => b.Id == boardId)
                .Select(b => b.FeatureSettingsJson)
                .FirstOrDefaultAsync(cancellationToken);
            var settings = BoardFeatureSettingsSerializer.Deserialize(featureJson);
            var retentionDays = BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(
                settings.DoneCardRetentionDays
            );
            if (retentionDays > 0)
            {
                doneRetentionCutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
            }
        }

        var rawMeta = await dbContext
            .Cards.AsNoTracking()
            .Where(c =>
                c.BoardId == boardId && !c.IsArchived && distinctColIds.Contains(c.ColumnId)
            )
            .Select(c => new
            {
                c.Id,
                c.ColumnId,
                ColumnStage = c.Column.Stage,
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

        if (doneRetentionCutoff.HasValue)
        {
            var cutoff = doneRetentionCutoff.Value;
            rawMeta = rawMeta
                .Where(c =>
                    c.ColumnStage != ColumnStage.Done
                    || (c.CompletedAt ?? c.ColumnEnteredAt) >= cutoff
                )
                .ToList();
        }

        var normField = BoardCardSort.NormalizeField(sortBy);
        var normDir = BoardCardSort.NormalizeDirection(normField, sortDir);

        var orderedMeta = BoardCardSort.OrderCards(
            rawMeta,
            c => new CardSortKey(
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
            ),
            normField,
            normDir
        );

        var totalCount = orderedMeta.Count;
        var pageIds = orderedMeta
            .Skip(normalizedSkip)
            .Take(normalizedTake)
            .Select(c => c.Id)
            .ToList();

        var loadedCards =
            pageIds.Count == 0
                ? []
                : await LoadCardSummaryQuery(asNoTracking: true)
                    .Where(c => pageIds.Contains(c.Id))
                    .ToListAsync(cancellationToken);

        var rollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            pageIds,
            cancellationToken
        );

        var pageCards = BoardCardSort
            .OrderCards(loadedCards, KanbanAccessHelper.ToCardSortKey, normField, normDir)
            .Select(c => KanbanAccessHelper.MapCardSummary(c, rollups))
            .ToList();

        var hasMore = normalizedSkip + pageCards.Count < totalCount;
        return new ColumnCardsPageDto(
            pageCards,
            totalCount,
            normalizedSkip,
            normalizedTake,
            hasMore
        );
    }

    public async Task<ApplyBoardSortOrderResultDto> ApplyBoardSortOrderAsync(
        Guid userId,
        Guid boardId,
        ApplyBoardSortOrderRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var normField = BoardCardSort.NormalizeField(request.SortField);
        var normDir = BoardCardSort.NormalizeDirection(normField, request.SortDirection);
        if (normField == BoardCardSort.Manual)
        {
            throw new DomainValidationException(
                "Select a sort field other than manual to apply as manual order.",
                "Invalid sort field"
            );
        }

        List<Guid> targetColIds;
        if (request.ColumnIds is { Count: > 0 })
        {
            targetColIds = request.ColumnIds.Where(id => id != Guid.Empty).Distinct().ToList();
            if (targetColIds.Count == 0)
            {
                throw new DomainValidationException(
                    "At least one column ID must be provided.",
                    "Invalid column filter"
                );
            }

            var validCount = await dbContext.BoardColumns.CountAsync(
                c => c.BoardId == boardId && !c.IsArchived && targetColIds.Contains(c.Id),
                cancellationToken
            );
            if (validCount != targetColIds.Count)
            {
                throw new DomainValidationException(
                    "One or more columns were not found on this board.",
                    "Invalid column filter"
                );
            }
        }
        else
        {
            targetColIds = await dbContext
                .BoardColumns.AsNoTracking()
                .Where(c => c.BoardId == boardId && !c.IsArchived)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);
        }

        var cards =
            targetColIds.Count == 0
                ? []
                : await dbContext
                    .Cards.Where(c =>
                        c.BoardId == boardId && !c.IsArchived && targetColIds.Contains(c.ColumnId)
                    )
                    .ToListAsync(cancellationToken);

        var updatedCardCount = 0;
        var updatedColumnIds = new HashSet<Guid>();

        foreach (var group in cards.GroupBy(c => (c.ColumnId, c.SwimlaneId)))
        {
            var sorted = BoardCardSort.OrderCards(
                group,
                KanbanAccessHelper.ToCardSortKey,
                normField,
                normDir
            );
            if (sorted.Count == 0)
            {
                continue;
            }

            var keys = FractionalIndex.GenerateNKeysBetween(null, null, sorted.Count);
            for (var i = 0; i < sorted.Count; i++)
            {
                sorted[i].Position = keys[i];
            }

            updatedCardCount += sorted.Count;
            updatedColumnIds.Add(group.Key.ColumnId);
        }

        if (updatedCardCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                boardId,
                userId,
                includePublicShare: true,
                detail: $"Sorted by {normField} ({normDir})",
                cancellationToken
            );
        }

        return new ApplyBoardSortOrderResultDto(
            updatedCardCount,
            updatedColumnIds.Count,
            normField,
            normDir
        );
    }

    public async Task<CardDetailDto> CreateCardAsync(
        Guid userId,
        Guid boardId,
        CreateCardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Card title cannot be empty.",
                "Invalid card title"
            );
        }

        if (
            request.StartDate.HasValue
            && request.DueDate.HasValue
            && request.StartDate > request.DueDate
        )
        {
            throw new DomainValidationException(
                "Start date cannot be later than due date.",
                "Invalid date range"
            );
        }

        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == request.ColumnId && c.BoardId == boardId && !c.IsArchived,
                cancellationToken
            )
            ?? throw new DomainValidationException(
                $"Column '{request.ColumnId}' was not found on this board.",
                "Invalid column"
            );

        if (request.SwimlaneId.HasValue)
        {
            var swimlaneExists = await dbContext.BoardSwimlanes.AnyAsync(
                s => s.Id == request.SwimlaneId.Value && s.BoardId == boardId && !s.IsArchived,
                cancellationToken
            );
            if (!swimlaneExists)
            {
                throw new DomainValidationException(
                    $"Swimlane '{request.SwimlaneId.Value}' was not found on this board.",
                    "Invalid swimlane"
                );
            }
        }

        var labelIds = await ValidateBoardLabelsAsync(boardId, request.LabelIds, cancellationToken);
        var assigneeIds = await ValidateBoardMembersAsync(
            boardId,
            request.AssigneeIds,
            cancellationToken
        );
        var recurrenceTargetColumnId = await ValidateRequeueTargetColumnAsync(
            boardId,
            request.RecurrenceTargetColumnId,
            cancellationToken
        );

        await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        WorkItemType workItemType;
        if (request.WorkItemTypeId.HasValue)
        {
            workItemType =
                await dbContext
                    .WorkItemTypes.AsNoTracking()
                    .Include(t => t.AllowedStatuses)
                    .FirstOrDefaultAsync(
                        t => t.Id == request.WorkItemTypeId.Value && t.BoardId == boardId,
                        cancellationToken
                    )
                ?? throw new DomainValidationException(
                    $"Work item type '{request.WorkItemTypeId.Value}' was not found on this project.",
                    "Invalid work item type"
                );
        }
        else
        {
            workItemType = await dbContext
                .WorkItemTypes.AsNoTracking()
                .Include(t => t.AllowedStatuses)
                .Where(t => t.BoardId == boardId)
                .OrderByDescending(t => t.IsDefault)
                .ThenBy(t => t.Position)
                .FirstAsync(cancellationToken);
        }

        if (
            workItemType.AllowedStatuses.Count > 0
            && !workItemType.AllowedStatuses.Any(s => s.StatusColumnId == column.Id)
        )
        {
            throw new DomainValidationException(
                $"Work item type '{workItemType.Name}' cannot be created in status '{column.Title}'.",
                "Workflow status not allowed"
            );
        }

        await KanbanAccessHelper.EnforceColumnWipLimitsAsync(
            dbContext,
            boardId,
            column,
            [(Guid.Empty, null, workItemType.Id, true)],
            cancellationToken
        );

        var boardFeatures = BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson);
        await KanbanAccessHelper.ValidateParentAssignmentAsync(
            dbContext,
            boardId,
            [],
            request.ParentCardId,
            [workItemType.Id],
            boardFeatures,
            cancellationToken
        );
        Guid? parentCardId = request.ParentCardId;

        var siblingPositions = (
            await dbContext
                .Cards.AsNoTracking()
                .Where(c =>
                    c.BoardId == boardId
                    && c.ColumnId == column.Id
                    && c.SwimlaneId == request.SwimlaneId
                    && !c.IsArchived
                )
                .Select(c => c.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var position = request.InsertAtTop
            ? FractionalIndex.GenerateKeyBetween(null, siblingPositions.FirstOrDefault())
            : FractionalIndex.GenerateKeyBetween(siblingPositions.LastOrDefault(), null);

        var cardNumber = await KanbanAccessHelper.AllocateCardNumbersAsync(
            dbContext,
            boardId,
            1,
            cancellationToken
        );
        var cardKey = $"{board.KeyPrefix}-{cardNumber}";

        var now = DateTimeOffset.UtcNow;
        var recurrenceSchedule = CardRecurrenceHelper.NormalizeSchedule(
            request.RecurrenceFrequency,
            request.RecurrenceIntervalDays,
            request.RecurrenceIntervalUnit,
            request.RecurrenceIntervalValue,
            request.RecurrenceDaysOfWeek,
            request.RecurrenceDayOfMonth,
            request.RecurrenceMonthlyPattern,
            request.RecurrenceMonthlyOrdinal,
            request.RecurrenceMonthlyDayType
        );
        var recurrenceIntervalDays = CardRecurrenceHelper.EstimateIntervalDays(
            request.RecurrenceFrequency,
            request.RecurrenceIntervalDays,
            request.RecurrenceIntervalUnit,
            request.RecurrenceIntervalValue,
            request.RecurrenceDaysOfWeek,
            request.RecurrenceDayOfMonth,
            request.RecurrenceMonthlyPattern,
            request.RecurrenceMonthlyOrdinal,
            request.RecurrenceMonthlyDayType
        );
        var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
            dbContext,
            board,
            cancellationToken
        );
        var initialNextRequeueAt =
            request.RecurrenceFrequency == CardRecurrenceFrequency.None
            || request.RecurrenceRequeueImmediately
                ? null
                : (
                    request.RecurrenceMode == CardRecurrenceMode.AfterCompletion
                        ? (
                            column.Stage == ColumnStage.Done
                                ? CardRecurrenceHelper.CalculateNextRequeueAt(
                                    request.RecurrenceFrequency,
                                    recurrenceIntervalDays,
                                    recurrenceSchedule.Unit,
                                    recurrenceSchedule.Interval,
                                    recurrenceSchedule.DaysOfWeekMask,
                                    recurrenceSchedule.DayOfMonth,
                                    now,
                                    explicitAnchor: null,
                                    mode: CardRecurrenceMode.AfterCompletion,
                                    timeZone: boardTimeZone,
                                    monthlyPattern: recurrenceSchedule.MonthlyPattern,
                                    monthlyOrdinal: recurrenceSchedule.MonthlyOrdinal,
                                    monthlyDayType: recurrenceSchedule.MonthlyDayType
                                )
                                : null
                        )
                        : CardRecurrenceHelper.CalculateNextRequeueAt(
                            request.RecurrenceFrequency,
                            recurrenceIntervalDays,
                            recurrenceSchedule.Unit,
                            recurrenceSchedule.Interval,
                            recurrenceSchedule.DaysOfWeekMask,
                            recurrenceSchedule.DayOfMonth,
                            now,
                            request.DueDate,
                            CardRecurrenceMode.FixedSchedule,
                            boardTimeZone,
                            recurrenceSchedule.MonthlyPattern,
                            recurrenceSchedule.MonthlyOrdinal,
                            recurrenceSchedule.MonthlyDayType
                        )
                );

        var card = new Card
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            ColumnId = column.Id,
            SwimlaneId = request.SwimlaneId,
            WorkItemTypeId = workItemType.Id,
            ParentCardId = parentCardId,
            CardNumber = cardNumber,
            CardKey = cardKey,
            Title = request.Title.Trim(),
            DescriptionMarkdown = NormalizeOptional(request.DescriptionMarkdown),
            Position = position,
            Priority = request.Priority,
            StartDate = request.StartDate,
            DueDate = request.DueDate,
            CompletedAt = column.Stage == ColumnStage.Done ? now : null,
            ColumnEnteredAt = now,
            StoryPoints = request.StoryPoints,
            EstimatedMinutes = request.EstimatedMinutes,
            CoverColor = NormalizeOptional(request.CoverColor),
            Resolution =
                column.Stage == ColumnStage.Done ? NormalizeOptional(request.Resolution) : null,
            RecurrenceFrequency = request.RecurrenceFrequency,
            RecurrenceIntervalDays = recurrenceIntervalDays,
            RecurrenceIntervalUnit = recurrenceSchedule.Unit,
            RecurrenceIntervalValue = recurrenceSchedule.Interval,
            RecurrenceDaysOfWeek = recurrenceSchedule.DaysOfWeekMask,
            RecurrenceDayOfMonth = recurrenceSchedule.DayOfMonth,
            RecurrenceMonthlyPattern = recurrenceSchedule.MonthlyPattern,
            RecurrenceMonthlyOrdinal = recurrenceSchedule.MonthlyOrdinal,
            RecurrenceMonthlyDayType = recurrenceSchedule.MonthlyDayType,
            RecurrenceMode = request.RecurrenceMode,
            RecurrenceRequeueImmediately = request.RecurrenceRequeueImmediately,
            RecurrenceTargetColumnId = recurrenceTargetColumnId,
            NextRequeueAt = initialNextRequeueAt,
            RecurrenceResetChecklists = request.RecurrenceResetChecklists,
        };

        dbContext.Cards.Add(card);

        await KanbanAccessHelper.RebalanceContainerPositionsIfNeededAsync(
            dbContext,
            boardId,
            column.Id,
            request.SwimlaneId,
            position,
            cancellationToken
        );

        foreach (var labelId in labelIds)
        {
            dbContext.CardLabels.Add(new CardLabel { CardId = card.Id, LabelId = labelId });
        }

        foreach (var assigneeId in assigneeIds)
        {
            dbContext.CardAssignees.Add(
                new CardAssignee
                {
                    CardId = card.Id,
                    UserId = assigneeId,
                    AssignedAt = now,
                }
            );
        }

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = card.Id,
                ActorUserId = userId,
                EventType = CardActivityType.Created,
                ToColumnId = column.Id,
                ToStage = column.Stage,
                Summary = $"Created {card.CardKey} in {column.Title}",
                OccurredAt = now,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var assigneeId in assigneeIds.Where(id => id != userId))
        {
            await notificationService.NotifyAsync(
                new CreateNotificationInput(
                    assigneeId,
                    NotificationType.CardAssigned,
                    $"Assigned to {card.CardKey}",
                    $"You were assigned to {card.Title}.",
                    $"/boards/{boardId}/cards/{card.CardKey}",
                    boardId,
                    card.Id,
                    $"assign-create:{card.Id}:{assigneeId}",
                    GroupKey: $"assign:{boardId}",
                    GroupContextLabel: board.Title,
                    GroupItemLabel: $"{card.CardKey} {card.Title}",
                    GroupActionUrl: $"/boards/{boardId}"
                ),
                cancellationToken
            );
        }

        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                boardId,
                card.Id,
                userId,
                AutomationTriggerType.CardCreated,
                column.Id,
                column.Stage
            ),
            depth: 0,
            cancellationToken
        );

        foreach (var labelId in labelIds)
        {
            await automationRuleEngine.EvaluateAsync(
                new AutomationTriggerContext(
                    boardId,
                    card.Id,
                    userId,
                    AutomationTriggerType.LabelAdded,
                    column.Id,
                    column.Stage,
                    LabelId: labelId
                ),
                depth: 0,
                cancellationToken
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardCreated,
            card.Id,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CardCreated,
            $"Card {card.CardKey} created: {card.Title}",
            new
            {
                cardId = card.Id,
                cardKey = card.CardKey,
                title = card.Title,
            },
            cancellationToken
        );

        return await GetCardAsync(userId, boardId, card.Id, cancellationToken);
    }

    public async Task<CardDetailDto> UpdateCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        UpdateCardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Card title cannot be empty.",
                "Invalid card title"
            );
        }

        if (
            request.StartDate.HasValue
            && request.DueDate.HasValue
            && request.StartDate > request.DueDate
        )
        {
            throw new DomainValidationException(
                "Start date cannot be later than due date.",
                "Invalid date range"
            );
        }

        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext
                .Cards.AsSplitQuery()
                .Include(c => c.Column)
                .Include(c => c.WorkItemType)
                .Include(c => c.ParentCard)
                .Include(c => c.Labels)
                    .ThenInclude(l => l.Label)
                .Include(c => c.Assignees)
                    .ThenInclude(a => a.User)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var oldTitle = card.Title;
        var oldDescription = card.DescriptionMarkdown;
        var oldPriority = card.Priority;
        var oldStartDate = card.StartDate;
        var oldDueDate = card.DueDate;
        var oldStoryPoints = card.StoryPoints;
        var oldEstimatedMinutes = card.EstimatedMinutes;
        var oldCoverColor = card.CoverColor;
        var oldResolution = card.Resolution;
        var oldWorkItemTypeId = card.WorkItemTypeId;
        var oldWorkItemTypeName = card.WorkItemType?.Name;
        var oldParentCardId = card.ParentCardId;
        var oldParentCardKey = card.ParentCard?.CardKey;
        var oldRecurrenceFrequency = card.RecurrenceFrequency;
        var oldRecurrenceIntervalDays = card.RecurrenceIntervalDays;
        var oldRecurrenceIntervalUnit = card.RecurrenceIntervalUnit;
        var oldRecurrenceIntervalValue = card.RecurrenceIntervalValue;
        var oldRecurrenceDaysOfWeek = card.RecurrenceDaysOfWeek;
        var oldRecurrenceDayOfMonth = card.RecurrenceDayOfMonth;
        var oldRecurrenceMonthlyPattern = card.RecurrenceMonthlyPattern;
        var oldRecurrenceMonthlyOrdinal = card.RecurrenceMonthlyOrdinal;
        var oldRecurrenceMonthlyDayType = card.RecurrenceMonthlyDayType;
        var oldRecurrenceMode = card.RecurrenceMode;
        var oldRecurrenceRequeueImmediately = card.RecurrenceRequeueImmediately;
        var oldRecurrenceTargetColumnId = card.RecurrenceTargetColumnId;
        var oldRecurrenceResetChecklists = card.RecurrenceResetChecklists;

        var recurrenceTargetColumnId = await ValidateRequeueTargetColumnAsync(
            boardId,
            request.RecurrenceTargetColumnId,
            cancellationToken
        );
        var normalizedSchedule = CardRecurrenceHelper.NormalizeSchedule(
            request.RecurrenceFrequency,
            request.RecurrenceIntervalDays,
            request.RecurrenceIntervalUnit,
            request.RecurrenceIntervalValue,
            request.RecurrenceDaysOfWeek,
            request.RecurrenceDayOfMonth,
            request.RecurrenceMonthlyPattern,
            request.RecurrenceMonthlyOrdinal,
            request.RecurrenceMonthlyDayType
        );
        var normalizedIntervalDays = CardRecurrenceHelper.EstimateIntervalDays(
            request.RecurrenceFrequency,
            request.RecurrenceIntervalDays,
            request.RecurrenceIntervalUnit,
            request.RecurrenceIntervalValue,
            request.RecurrenceDaysOfWeek,
            request.RecurrenceDayOfMonth,
            request.RecurrenceMonthlyPattern,
            request.RecurrenceMonthlyOrdinal,
            request.RecurrenceMonthlyDayType
        );
        var recurrenceChanged =
            card.RecurrenceFrequency != request.RecurrenceFrequency
            || card.RecurrenceIntervalDays != normalizedIntervalDays
            || card.RecurrenceIntervalUnit != normalizedSchedule.Unit
            || card.RecurrenceIntervalValue != normalizedSchedule.Interval
            || card.RecurrenceDaysOfWeek != normalizedSchedule.DaysOfWeekMask
            || card.RecurrenceDayOfMonth != normalizedSchedule.DayOfMonth
            || card.RecurrenceMonthlyPattern != normalizedSchedule.MonthlyPattern
            || card.RecurrenceMonthlyOrdinal != normalizedSchedule.MonthlyOrdinal
            || card.RecurrenceMonthlyDayType != normalizedSchedule.MonthlyDayType
            || card.RecurrenceMode != request.RecurrenceMode
            || card.RecurrenceRequeueImmediately != request.RecurrenceRequeueImmediately
            || card.RecurrenceTargetColumnId != recurrenceTargetColumnId;

        var dueDateChanged = card.DueDate != request.DueDate;
        var alreadyRequeuedInDone =
            card.Column.Stage == ColumnStage.Done
            && card.LastRequeuedAt.HasValue
            && !card.NextRequeueAt.HasValue;

        var now = DateTimeOffset.UtcNow;

        card.Title = request.Title.Trim();
        card.DescriptionMarkdown = NormalizeOptional(request.DescriptionMarkdown);
        card.Priority = request.Priority;
        card.StartDate = request.StartDate;
        card.DueDate = request.DueDate;
        card.StoryPoints = request.StoryPoints;
        if (request.UpdateEstimatedMinutes)
        {
            card.EstimatedMinutes = request.EstimatedMinutes;
        }
        card.CoverColor = NormalizeOptional(request.CoverColor);
        if (request.UpdateResolution)
        {
            card.Resolution =
                card.Column.Stage == ColumnStage.Done
                    ? NormalizeOptional(request.Resolution)
                    : null;
        }
        card.RecurrenceFrequency = request.RecurrenceFrequency;
        card.RecurrenceIntervalDays = normalizedIntervalDays;
        card.RecurrenceIntervalUnit = normalizedSchedule.Unit;
        card.RecurrenceIntervalValue = normalizedSchedule.Interval;
        card.RecurrenceDaysOfWeek = normalizedSchedule.DaysOfWeekMask;
        card.RecurrenceDayOfMonth = normalizedSchedule.DayOfMonth;
        card.RecurrenceMonthlyPattern = normalizedSchedule.MonthlyPattern;
        card.RecurrenceMonthlyOrdinal = normalizedSchedule.MonthlyOrdinal;
        card.RecurrenceMonthlyDayType = normalizedSchedule.MonthlyDayType;
        card.RecurrenceMode = request.RecurrenceMode;
        card.RecurrenceRequeueImmediately = request.RecurrenceRequeueImmediately;
        card.RecurrenceTargetColumnId = recurrenceTargetColumnId;
        card.RecurrenceResetChecklists = request.RecurrenceResetChecklists;

        if (
            card.RecurrenceFrequency == CardRecurrenceFrequency.None
            || card.RecurrenceRequeueImmediately
        )
        {
            card.NextRequeueAt = null;
        }
        else if (
            recurrenceChanged
            || (!alreadyRequeuedInDone && (dueDateChanged || !card.NextRequeueAt.HasValue))
        )
        {
            var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                board,
                cancellationToken
            );
            card.NextRequeueAt =
                card.RecurrenceMode == CardRecurrenceMode.AfterCompletion
                    ? (
                        card.Column.Stage == ColumnStage.Done
                            ? CardRecurrenceHelper.CalculateNextRequeueAt(
                                card.RecurrenceFrequency,
                                card.RecurrenceIntervalDays,
                                card.RecurrenceIntervalUnit,
                                card.RecurrenceIntervalValue,
                                card.RecurrenceDaysOfWeek,
                                card.RecurrenceDayOfMonth,
                                card.CompletedAt ?? now,
                                explicitAnchor: null,
                                mode: CardRecurrenceMode.AfterCompletion,
                                timeZone: boardTimeZone,
                                monthlyPattern: card.RecurrenceMonthlyPattern,
                                monthlyOrdinal: card.RecurrenceMonthlyOrdinal,
                                monthlyDayType: card.RecurrenceMonthlyDayType
                            )
                            : null
                    )
                    : CardRecurrenceHelper.CalculateNextRequeueAt(
                        card.RecurrenceFrequency,
                        card.RecurrenceIntervalDays,
                        card.RecurrenceIntervalUnit,
                        card.RecurrenceIntervalValue,
                        card.RecurrenceDaysOfWeek,
                        card.RecurrenceDayOfMonth,
                        now,
                        card.DueDate,
                        CardRecurrenceMode.FixedSchedule,
                        boardTimeZone,
                        card.RecurrenceMonthlyPattern,
                        card.RecurrenceMonthlyOrdinal,
                        card.RecurrenceMonthlyDayType
                    );
        }

        var features = BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson);
        var newWorkItemTypeName = oldWorkItemTypeName;
        if (request.WorkItemTypeId.HasValue && request.WorkItemTypeId.Value != card.WorkItemTypeId)
        {
            var targetType =
                await dbContext
                    .WorkItemTypes.AsNoTracking()
                    .Include(t => t.AllowedStatuses)
                    .FirstOrDefaultAsync(
                        t => t.Id == request.WorkItemTypeId.Value && t.BoardId == boardId,
                        cancellationToken
                    )
                ?? throw new DomainValidationException(
                    $"Work item type '{request.WorkItemTypeId.Value}' was not found on this project.",
                    "Invalid work item type"
                );

            if (
                targetType.AllowedStatuses.Count > 0
                && !targetType.AllowedStatuses.Any(s => s.StatusColumnId == card.ColumnId)
            )
            {
                throw new DomainValidationException(
                    $"Move card to an allowed workflow status before changing type to '{targetType.Name}'.",
                    "Workflow status not allowed"
                );
            }

            await KanbanAccessHelper.ValidateStrictTypeHierarchyForChildrenAsync(
                dbContext,
                boardId,
                card.Id,
                targetType.Id,
                features,
                cancellationToken
            );

            card.WorkItemTypeId = targetType.Id;
            newWorkItemTypeName = targetType.Name;
        }

        var newParentCardKey = oldParentCardKey;
        if (request.ClearParentCard)
        {
            card.ParentCardId = null;
            newParentCardKey = null;
        }
        else if (request.ParentCardId.HasValue && request.ParentCardId.Value != card.ParentCardId)
        {
            var desiredParentId = request.ParentCardId.Value;
            newParentCardKey = await KanbanAccessHelper.ValidateParentAssignmentAsync(
                dbContext,
                boardId,
                [card.Id],
                desiredParentId,
                [card.WorkItemTypeId],
                features,
                cancellationToken
            );
            card.ParentCardId = desiredParentId;
        }

        if (card.ParentCardId != oldParentCardId)
        {
            var staleParentLinks = await dbContext
                .CardLinks.Where(l =>
                    l.BoardId == boardId
                    && l.TargetCardId == card.Id
                    && l.LinkType == CardLinkType.ParentOf
                    && (!card.ParentCardId.HasValue || l.SourceCardId != card.ParentCardId.Value)
                )
                .ToListAsync(cancellationToken);
            if (staleParentLinks.Count > 0)
            {
                dbContext.CardLinks.RemoveRange(staleParentLinks);
            }
        }

        var newlyAddedLabelIds = new List<Guid>();
        var addedLabelNames = new List<string>();
        var removedLabelNames = new List<string>();
        if (request.LabelIds is not null)
        {
            var desiredLabels = await ValidateBoardLabelsAsync(
                boardId,
                request.LabelIds,
                cancellationToken
            );
            var existingLabels = card.Labels.Select(l => l.LabelId).ToHashSet();

            var toRemove = card.Labels.Where(l => !desiredLabels.Contains(l.LabelId)).ToList();
            removedLabelNames = toRemove
                .Select(l => l.Label?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            dbContext.CardLabels.RemoveRange(toRemove);

            var addedLabelIds = desiredLabels.Where(id => !existingLabels.Contains(id)).ToList();
            newlyAddedLabelIds.AddRange(addedLabelIds);
            if (addedLabelIds.Count > 0)
            {
                addedLabelNames = await dbContext
                    .BoardLabels.AsNoTracking()
                    .Where(l => l.BoardId == boardId && addedLabelIds.Contains(l.Id))
                    .OrderBy(l => l.Name)
                    .Select(l => l.Name)
                    .ToListAsync(cancellationToken);
            }

            foreach (var labelId in addedLabelIds)
            {
                dbContext.CardLabels.Add(new CardLabel { CardId = card.Id, LabelId = labelId });
            }
        }

        var newlyAddedAssignees = new List<Guid>();
        var addedAssigneeNames = new List<string>();
        var removedAssigneeNames = new List<string>();
        if (request.AssigneeIds is not null)
        {
            var desiredAssignees = await ValidateBoardMembersAsync(
                boardId,
                request.AssigneeIds,
                cancellationToken
            );
            var existingAssignees = card.Assignees.Select(a => a.UserId).ToHashSet();

            var toRemove = card.Assignees.Where(a => !desiredAssignees.Contains(a.UserId)).ToList();
            removedAssigneeNames = toRemove
                .Select(a => a.User?.Username)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            dbContext.CardAssignees.RemoveRange(toRemove);

            var addedAssigneeIds = desiredAssignees
                .Where(id => !existingAssignees.Contains(id))
                .ToList();
            if (addedAssigneeIds.Count > 0)
            {
                addedAssigneeNames = await dbContext
                    .Users.AsNoTracking()
                    .Where(u => addedAssigneeIds.Contains(u.Id))
                    .OrderBy(u => u.Username)
                    .Select(u => u.Username)
                    .ToListAsync(cancellationToken);
            }

            foreach (var assigneeId in addedAssigneeIds)
            {
                dbContext.CardAssignees.Add(
                    new CardAssignee
                    {
                        CardId = card.Id,
                        UserId = assigneeId,
                        AssignedAt = now,
                    }
                );
                if (assigneeId != userId)
                {
                    newlyAddedAssignees.Add(assigneeId);
                }
            }
        }

        var changes = new List<string>();
        var structuredChanges = new List<CardActivityChangeDto>();
        var hasOtherFieldChanges = false;

        void RecordChange(string? change, CardActivityChangeDto? structured)
        {
            if (change is not null)
            {
                hasOtherFieldChanges = true;
                changes.Add(change);
            }

            if (structured is not null)
            {
                structuredChanges.Add(structured);
            }
        }

        RecordChange(
            CardActivityChangeFormatter.FormatTitleChange(oldTitle, card.Title),
            CardActivityChangeFormatter.CreateTitleChange(oldTitle, card.Title)
        );
        RecordChange(
            CardActivityChangeFormatter.FormatDescriptionChange(
                oldDescription,
                card.DescriptionMarkdown
            ),
            CardActivityChangeFormatter.CreateDescriptionChange(
                oldDescription,
                card.DescriptionMarkdown
            )
        );
        RecordChange(
            CardActivityChangeFormatter.FormatPriorityChange(oldPriority, card.Priority),
            CardActivityChangeFormatter.CreatePriorityChange(oldPriority, card.Priority)
        );
        if (card.WorkItemTypeId != oldWorkItemTypeId)
        {
            RecordChange(
                CardActivityChangeFormatter.FormatOptionalTextChange(
                    "Work item type",
                    oldWorkItemTypeName,
                    newWorkItemTypeName
                ),
                CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Work item type",
                    oldWorkItemTypeName,
                    newWorkItemTypeName
                )
            );
        }
        if (card.ParentCardId != oldParentCardId)
        {
            var oldParentDisplay = oldParentCardKey ?? oldParentCardId?.ToString();
            var newParentDisplay = newParentCardKey ?? card.ParentCardId?.ToString();
            RecordChange(
                CardActivityChangeFormatter.FormatOptionalTextChange(
                    "Parent",
                    oldParentDisplay,
                    newParentDisplay
                ),
                CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Parent",
                    oldParentDisplay,
                    newParentDisplay
                )
            );
        }
        RecordChange(
            CardActivityChangeFormatter.FormatDateChange(
                "Start date",
                oldStartDate,
                card.StartDate
            ),
            CardActivityChangeFormatter.CreateDateChange("Start date", oldStartDate, card.StartDate)
        );
        RecordChange(
            CardActivityChangeFormatter.FormatDateChange("Due date", oldDueDate, card.DueDate),
            CardActivityChangeFormatter.CreateDateChange("Due date", oldDueDate, card.DueDate)
        );
        RecordChange(
            CardActivityChangeFormatter.FormatStoryPointsChange(oldStoryPoints, card.StoryPoints),
            CardActivityChangeFormatter.CreateStoryPointsChange(oldStoryPoints, card.StoryPoints)
        );
        if (request.UpdateEstimatedMinutes && oldEstimatedMinutes != card.EstimatedMinutes)
        {
            var oldEstimateText = oldEstimatedMinutes.HasValue
                ? $"{oldEstimatedMinutes.Value} min"
                : null;
            var newEstimateText = card.EstimatedMinutes.HasValue
                ? $"{card.EstimatedMinutes.Value} min"
                : null;
            RecordChange(
                CardActivityChangeFormatter.FormatOptionalTextChange(
                    "Estimate",
                    oldEstimateText,
                    newEstimateText
                ),
                CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Estimate",
                    oldEstimateText,
                    newEstimateText
                )
            );
        }
        if (request.UpdateResolution)
        {
            RecordChange(
                CardActivityChangeFormatter.FormatOptionalTextChange(
                    "Resolution",
                    oldResolution,
                    card.Resolution
                ),
                CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Resolution",
                    oldResolution,
                    card.Resolution
                )
            );
        }
        RecordChange(
            CardActivityChangeFormatter.FormatOptionalTextChange(
                "Cover color",
                oldCoverColor,
                card.CoverColor
            ),
            CardActivityChangeFormatter.CreateOptionalTextChange(
                "Cover color",
                oldCoverColor,
                card.CoverColor,
                "color"
            )
        );
        RecordChange(
            CardActivityChangeFormatter.FormatRecurrenceChange(
                oldRecurrenceFrequency,
                oldRecurrenceIntervalDays,
                oldRecurrenceIntervalUnit,
                oldRecurrenceIntervalValue,
                oldRecurrenceDaysOfWeek,
                oldRecurrenceDayOfMonth,
                oldRecurrenceMode,
                oldRecurrenceRequeueImmediately,
                oldRecurrenceTargetColumnId,
                oldRecurrenceResetChecklists,
                card.RecurrenceFrequency,
                card.RecurrenceIntervalDays,
                card.RecurrenceIntervalUnit,
                card.RecurrenceIntervalValue,
                card.RecurrenceDaysOfWeek,
                card.RecurrenceDayOfMonth,
                card.RecurrenceMode,
                card.RecurrenceRequeueImmediately,
                card.RecurrenceTargetColumnId,
                card.RecurrenceResetChecklists,
                oldRecurrenceMonthlyPattern,
                oldRecurrenceMonthlyOrdinal,
                oldRecurrenceMonthlyDayType,
                card.RecurrenceMonthlyPattern,
                card.RecurrenceMonthlyOrdinal,
                card.RecurrenceMonthlyDayType
            ),
            CardActivityChangeFormatter.CreateRecurrenceChange(
                oldRecurrenceFrequency,
                oldRecurrenceIntervalDays,
                oldRecurrenceIntervalUnit,
                oldRecurrenceIntervalValue,
                oldRecurrenceDaysOfWeek,
                oldRecurrenceDayOfMonth,
                oldRecurrenceMode,
                oldRecurrenceRequeueImmediately,
                oldRecurrenceTargetColumnId,
                oldRecurrenceResetChecklists,
                card.RecurrenceFrequency,
                card.RecurrenceIntervalDays,
                card.RecurrenceIntervalUnit,
                card.RecurrenceIntervalValue,
                card.RecurrenceDaysOfWeek,
                card.RecurrenceDayOfMonth,
                card.RecurrenceMode,
                card.RecurrenceRequeueImmediately,
                card.RecurrenceTargetColumnId,
                card.RecurrenceResetChecklists,
                oldRecurrenceMonthlyPattern,
                oldRecurrenceMonthlyOrdinal,
                oldRecurrenceMonthlyDayType,
                card.RecurrenceMonthlyPattern,
                card.RecurrenceMonthlyOrdinal,
                card.RecurrenceMonthlyDayType
            )
        );

        var labelChanges = CardActivityChangeFormatter.FormatAddedRemovedList(
            "Added label",
            "Added labels:",
            "Removed label",
            "Removed labels:",
            addedLabelNames,
            removedLabelNames
        );
        var assigneeChanges = CardActivityChangeFormatter.FormatAddedRemovedList(
            "Assigned",
            "Assigned",
            "Unassigned",
            "Unassigned",
            addedAssigneeNames,
            removedAssigneeNames
        );
        changes.AddRange(labelChanges);
        changes.AddRange(assigneeChanges);

        if (
            CardActivityChangeFormatter.CreateListChange(
                "Labels",
                addedLabelNames,
                removedLabelNames
            ) is
            { } structuredLabelChange
        )
        {
            structuredChanges.Add(structuredLabelChange);
        }
        if (
            CardActivityChangeFormatter.CreateListChange(
                "Assignees",
                addedAssigneeNames,
                removedAssigneeNames
            ) is
            { } structuredAssigneeChange
        )
        {
            structuredChanges.Add(structuredAssigneeChange);
        }

        var activitySummary = CardActivityChangeFormatter.BuildSummary(changes);
        if (!string.IsNullOrEmpty(activitySummary))
        {
            var hasLabelChange = labelChanges.Count > 0;
            var hasAssigneeAdded = addedAssigneeNames.Count > 0;
            var hasAssigneeRemoved = removedAssigneeNames.Count > 0;

            var eventType =
                !hasOtherFieldChanges && !hasLabelChange && hasAssigneeAdded && !hasAssigneeRemoved
                    ? CardActivityType.Assigned
                : !hasOtherFieldChanges
                && !hasLabelChange
                && !hasAssigneeAdded
                && hasAssigneeRemoved
                    ? CardActivityType.Unassigned
                : !hasOtherFieldChanges
                && hasLabelChange
                && !hasAssigneeAdded
                && !hasAssigneeRemoved
                    ? CardActivityType.LabelChanged
                : CardActivityType.Updated;

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = eventType,
                    Summary = activitySummary,
                    ChangesJson = CardActivityChangeFormatter.SerializeChanges(structuredChanges),
                    OccurredAt = DateTimeOffset.UtcNow,
                }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var labelId in newlyAddedLabelIds)
        {
            await automationRuleEngine.EvaluateAsync(
                new AutomationTriggerContext(
                    boardId,
                    card.Id,
                    userId,
                    AutomationTriggerType.LabelAdded,
                    card.ColumnId,
                    card.Column.Stage,
                    LabelId: labelId
                ),
                depth: 0,
                cancellationToken
            );
        }

        var assignStamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var assigneeId in newlyAddedAssignees)
        {
            await notificationService.NotifyAsync(
                new CreateNotificationInput(
                    assigneeId,
                    NotificationType.CardAssigned,
                    $"Assigned to {card.CardKey}",
                    $"You were assigned to {card.Title}.",
                    $"/boards/{boardId}/cards/{card.CardKey}",
                    boardId,
                    card.Id,
                    $"assign-upd:{card.Id}:{assigneeId}:{assignStamp}",
                    GroupKey: $"assign:{boardId}",
                    GroupContextLabel: board.Title,
                    GroupItemLabel: $"{card.CardKey} {card.Title}",
                    GroupActionUrl: $"/boards/{boardId}"
                ),
                cancellationToken
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            card.Id,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        var webhookSummary = string.IsNullOrEmpty(activitySummary)
            ? $"Card {card.CardKey} updated"
            : $"Card {card.CardKey} updated: {activitySummary.Replace("\n", "; ")}";

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CardUpdated,
            webhookSummary,
            new
            {
                cardId = card.Id,
                cardKey = card.CardKey,
                title = card.Title,
            },
            cancellationToken
        );

        return await GetCardAsync(userId, boardId, card.Id, cancellationToken);
    }

    public async Task<CardSummaryDto> MoveCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        MoveCardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext
                .Cards.AsSplitQuery()
                .Include(c => c.Column)
                .Include(c => c.WorkItemType)
                    .ThenInclude(t => t!.AllowedStatuses)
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
                        .ThenInclude(sc => sc.Column)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var sourceColumn = card.Column;
        var targetColumn =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == request.TargetColumnId && c.BoardId == boardId && !c.IsArchived,
                cancellationToken
            )
            ?? throw new DomainValidationException(
                $"Target column '{request.TargetColumnId}' was not found on this board.",
                "Invalid target column"
            );

        if (request.TargetSwimlaneId.HasValue)
        {
            var swimlaneExists = await dbContext.BoardSwimlanes.AnyAsync(
                s =>
                    s.Id == request.TargetSwimlaneId.Value && s.BoardId == boardId && !s.IsArchived,
                cancellationToken
            );
            if (!swimlaneExists)
            {
                throw new DomainValidationException(
                    $"Target swimlane '{request.TargetSwimlaneId.Value}' was not found on this board.",
                    "Invalid target swimlane"
                );
            }
        }

        if (
            card.WorkItemType is { AllowedStatuses.Count: > 0 }
            && !card.WorkItemType.AllowedStatuses.Any(s => s.StatusColumnId == targetColumn.Id)
        )
        {
            throw new DomainValidationException(
                $"Work item type '{card.WorkItemType.Name}' cannot move into status '{targetColumn.Title}'.",
                "Workflow status not allowed"
            );
        }

        await KanbanAccessHelper.EnforceColumnWipLimitsAsync(
            dbContext,
            boardId,
            targetColumn,
            [(card.Id, sourceColumn.Id, card.WorkItemTypeId, false)],
            cancellationToken
        );

        var siblingCards = await dbContext
            .Cards.AsNoTracking()
            .Where(c =>
                c.BoardId == boardId
                && c.ColumnId == targetColumn.Id
                && c.SwimlaneId == request.TargetSwimlaneId
                && !c.IsArchived
                && c.Id != cardId
            )
            .Select(c => new { c.Id, c.Position })
            .ToListAsync(cancellationToken);

        var orderedSiblings = siblingCards
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c => (c.Id, c.Position))
            .ToList();

        var newPosition =
            sourceColumn.Stage != ColumnStage.Done
            && targetColumn.Stage == ColumnStage.Done
            && !request.BeforeCardId.HasValue
            && !request.AfterCardId.HasValue
                ? FractionalIndex.GenerateKeyBetween(
                    null,
                    orderedSiblings.Count > 0 ? orderedSiblings[0].Position : null
                )
                : KanbanAccessHelper.ResolvePositionBetween(
                    orderedSiblings,
                    request.BeforeCardId,
                    request.AfterCardId,
                    "card"
                );

        var now = DateTimeOffset.UtcNow;
        var columnChanged = sourceColumn.Id != targetColumn.Id;
        var swimlaneChanged = card.SwimlaneId != request.TargetSwimlaneId;
        var previousResolution = card.Resolution;

        card.ColumnId = targetColumn.Id;
        if (columnChanged)
        {
            card.ColumnEnteredAt = now;
        }
        card.SwimlaneId = request.TargetSwimlaneId;
        card.Position = newPosition;

        if (targetColumn.Stage == ColumnStage.Done)
        {
            card.CompletedAt ??= now;
            if (request.Resolution is not null)
            {
                card.Resolution = NormalizeOptional(request.Resolution);
            }

            if (!string.IsNullOrWhiteSpace(request.ClosingCommentMarkdown))
            {
                AddClosingComment(boardId, card, userId, request.ClosingCommentMarkdown, now);
            }

            if (request.DuplicateOfCardId.HasValue)
            {
                if (request.DuplicateOfCardId.Value == card.Id)
                {
                    throw new DomainValidationException(
                        "A card cannot be marked as a duplicate of itself.",
                        "Invalid duplicate link"
                    );
                }

                var dupCard =
                    await dbContext
                        .Cards.AsNoTracking()
                        .FirstOrDefaultAsync(
                            c => c.Id == request.DuplicateOfCardId.Value && c.BoardId == boardId,
                            cancellationToken
                        )
                    ?? throw new DomainValidationException(
                        "Duplicate target card was not found on this board.",
                        "Invalid duplicate card"
                    );

                var dupLinkExists = await dbContext.CardLinks.AnyAsync(
                    l =>
                        l.SourceCardId == card.Id
                        && l.TargetCardId == dupCard.Id
                        && l.LinkType == CardLinkType.Duplicates,
                    cancellationToken
                );
                if (!dupLinkExists)
                {
                    dbContext.CardLinks.Add(
                        new CardLink
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            SourceCardId = card.Id,
                            TargetCardId = dupCard.Id,
                            LinkType = CardLinkType.Duplicates,
                            CreatedByUserId = userId,
                        }
                    );
                    dbContext.CardActivities.Add(
                        new CardActivity
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            CardId = card.Id,
                            ActorUserId = userId,
                            EventType = CardActivityType.LinkAdded,
                            Summary = $"Linked {card.CardKey} (Duplicates) {dupCard.CardKey}",
                            OccurredAt = now,
                        }
                    );
                }
            }
        }
        else
        {
            card.CompletedAt = null;
            card.Resolution = null;
        }

        if (columnChanged)
        {
            var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                board,
                cancellationToken
            );
            ApplyCardMoveRecurrenceState(
                card,
                sourceColumn.Stage,
                targetColumn.Stage,
                now,
                boardTimeZone
            );
        }

        if (columnChanged || swimlaneChanged)
        {
            var moveSummary =
                !columnChanged ? $"Moved {card.CardKey} to another swimlane in {targetColumn.Title}"
                : sourceColumn.Stage != ColumnStage.Done
                && targetColumn.Stage == ColumnStage.Done
                && !string.IsNullOrWhiteSpace(card.Resolution)
                    ? $"Moved {card.CardKey} from {sourceColumn.Title} to {targetColumn.Title} (Resolution: {card.Resolution})"
                : sourceColumn.Stage == ColumnStage.Done
                && targetColumn.Stage != ColumnStage.Done
                && !string.IsNullOrWhiteSpace(previousResolution)
                    ? $"Reopened {card.CardKey} from {sourceColumn.Title} to {targetColumn.Title} (cleared resolution: {previousResolution})"
                : $"Moved {card.CardKey} from {sourceColumn.Title} to {targetColumn.Title}";

            List<CardActivityChangeDto>? moveStructured = null;
            if (columnChanged)
            {
                moveStructured =
                [
                    new CardActivityChangeDto("Status", sourceColumn.Title, targetColumn.Title),
                ];
                if (
                    CardActivityChangeFormatter.CreateOptionalTextChange(
                        "Resolution",
                        previousResolution,
                        card.Resolution
                    ) is
                    { } resChange
                )
                {
                    moveStructured.Add(resChange);
                }
            }

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = CardActivityType.Moved,
                    FromColumnId = sourceColumn.Id,
                    ToColumnId = targetColumn.Id,
                    FromStage = sourceColumn.Stage,
                    ToStage = targetColumn.Stage,
                    Summary = moveSummary,
                    ChangesJson = CardActivityChangeFormatter.SerializeChanges(moveStructured),
                    OccurredAt = now,
                }
            );
        }

        var enteredDone =
            columnChanged
            && sourceColumn.Stage != ColumnStage.Done
            && targetColumn.Stage == ColumnStage.Done;
        if (
            enteredDone
            && BoardFeatureSettingsSerializer
                .Deserialize(board.FeatureSettingsJson)
                .AutoStopTimersOnDone
        )
        {
            await StopRunningTimersForCardsAsync([card.Id], now, cancellationToken);
        }

        await KanbanAccessHelper.RebalanceContainerPositionsIfNeededAsync(
            dbContext,
            boardId,
            targetColumn.Id,
            request.TargetSwimlaneId,
            newPosition,
            cancellationToken
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        if (columnChanged)
        {
            await TriggerColumnMoveHooksAsync(
                boardId,
                card.Id,
                userId,
                targetColumn.Id,
                targetColumn.Stage,
                enteredDone,
                cancellationToken
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardMoved,
            card.Id,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CardMoved,
            $"Moved {card.CardKey} to {targetColumn.Title}",
            new
            {
                cardId = card.Id,
                cardKey = card.CardKey,
                fromColumnId = sourceColumn.Id,
                toColumnId = targetColumn.Id,
            },
            cancellationToken
        );

        var refreshed = await LoadCardSummaryQuery(asNoTracking: true)
            .FirstAsync(c => c.Id == card.Id, cancellationToken);
        var moveRollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            [refreshed.Id],
            cancellationToken
        );
        return KanbanAccessHelper.MapCardSummary(refreshed, moveRollups);
    }

    public async Task<CardDetailDto> SetCardFlagAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        SetCardFlagRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext
                .Cards.Include(c => c.Column)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (card.IsArchived && request.IsFlagged)
        {
            throw new DomainValidationException(
                "Archived cards cannot be flagged. Restore the card first.",
                "Card archived"
            );
        }

        var noteMarkdown = string.IsNullOrWhiteSpace(request.NoteMarkdown)
            ? null
            : request.NoteMarkdown.Trim();
        var flagNoteSnippet = noteMarkdown is { Length: > 1000 }
            ? string.Concat(noteMarkdown.AsSpan(0, 997), "...")
            : noteMarkdown;
        var wasFlagged = card.IsFlagged;
        var previousFlagNote = card.FlagNote;
        var now = DateTimeOffset.UtcNow;

        if (request.IsFlagged)
        {
            card.IsFlagged = true;
            card.FlagNote = flagNoteSnippet;
            card.FlaggedAt = wasFlagged && card.FlaggedAt.HasValue ? card.FlaggedAt : now;

            var changes = new List<CardActivityChangeDto>();
            if (!wasFlagged)
            {
                changes.Add(new CardActivityChangeDto("Flag", "Not flagged", "Flagged", "field"));
            }

            var noteChange = CardActivityChangeFormatter.CreateOptionalTextChange(
                "Flag note",
                previousFlagNote,
                card.FlagNote
            );
            if (noteChange is not null)
            {
                changes.Add(noteChange);
            }

            var summaryBase = wasFlagged
                ? $"Updated flag note on {card.CardKey}"
                : $"Flagged {card.CardKey}";
            var summary = BuildFlagActivitySummary(summaryBase, flagNoteSnippet);

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = CardActivityType.Flagged,
                    Summary = summary,
                    ChangesJson = CardActivityChangeFormatter.SerializeChanges(changes),
                    OccurredAt = now,
                }
            );

            if (noteMarkdown is not null)
            {
                var commentBody = wasFlagged
                    ? $"🚩 **Flag updated:**\n\n{noteMarkdown}"
                    : $"🚩 **Flag added:**\n\n{noteMarkdown}";
                AddClosingComment(boardId, card, userId, commentBody, now);
            }
        }
        else
        {
            card.IsFlagged = false;
            card.FlagNote = null;
            card.FlaggedAt = null;

            var changes = new List<CardActivityChangeDto>();
            if (wasFlagged)
            {
                changes.Add(new CardActivityChangeDto("Flag", "Flagged", "Not flagged", "field"));
            }

            if (previousFlagNote is not null)
            {
                var clearedNote = CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Flag note",
                    previousFlagNote,
                    null
                );
                if (clearedNote is not null)
                {
                    changes.Add(clearedNote);
                }
            }

            if (noteMarkdown is not null)
            {
                var removalNote = CardActivityChangeFormatter.CreateOptionalTextChange(
                    "Removal note",
                    null,
                    noteMarkdown
                );
                if (removalNote is not null)
                {
                    changes.Add(removalNote);
                }
            }

            if (wasFlagged || noteMarkdown is not null)
            {
                var summary = BuildFlagActivitySummary(
                    $"Removed flag from {card.CardKey}",
                    noteMarkdown
                );
                dbContext.CardActivities.Add(
                    new CardActivity
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        CardId = card.Id,
                        ActorUserId = userId,
                        EventType = CardActivityType.Unflagged,
                        Summary = summary,
                        ChangesJson = CardActivityChangeFormatter.SerializeChanges(changes),
                        OccurredAt = now,
                    }
                );
            }

            if (noteMarkdown is not null)
            {
                AddClosingComment(
                    boardId,
                    card,
                    userId,
                    $"🏁 **Flag removed:**\n\n{noteMarkdown}",
                    now
                );
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (card.IsFlagged && !wasFlagged)
        {
            await automationRuleEngine.EvaluateAsync(
                new AutomationTriggerContext(
                    boardId,
                    card.Id,
                    userId,
                    AutomationTriggerType.CardFlagged,
                    card.ColumnId,
                    card.Column.Stage,
                    IsFlagged: true
                ),
                depth: 0,
                cancellationToken
            );
        }

        if (card.IsFlagged != wasFlagged)
        {
            await boardWebhookService.DispatchBoardEventAsync(
                boardId,
                "CardFlagged",
                card.IsFlagged ? $"Flagged {card.CardKey}" : $"Unflagged {card.CardKey}",
                new
                {
                    cardId = card.Id,
                    cardKey = card.CardKey,
                    isFlagged = card.IsFlagged,
                    flagNote = card.FlagNote,
                },
                cancellationToken
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            card.Id,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        var reloaded = await KanbanAccessHelper
            .LoadCardDetailQuery(dbContext, asNoTracking: true)
            .FirstAsync(c => c.Id == card.Id, cancellationToken);
        var flagAccessibleBoards = await KanbanAccessHelper.LoadAccessibleBoardIdsAsync(
            dbContext,
            userId,
            cancellationToken
        );
        return KanbanAccessHelper.MapCardDetail(reloaded, flagAccessibleBoards);
    }

    private static string BuildFlagActivitySummary(string prefix, string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return prefix;
        }

        var singleLine = note.ReplaceLineEndings(" ").Trim();
        var combined = $"{prefix}: {singleLine}";
        return combined.Length <= CardActivityChangeFormatter.MaxSummaryLength
            ? combined
            : string.Concat(
                combined.AsSpan(0, CardActivityChangeFormatter.MaxSummaryLength - 3),
                "..."
            );
    }

    public async Task<CardSummaryDto> ArchiveCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await LoadCardSummaryQuery(asNoTracking: false)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (!card.IsArchived)
        {
            var now = DateTimeOffset.UtcNow;
            card.IsArchived = true;
            card.ArchivedAt = now;

            await StopRunningTimersForCardsAsync([card.Id], now, cancellationToken);

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = CardActivityType.Archived,
                    Summary = $"Archived {card.CardKey}",
                    OccurredAt = now,
                }
            );

            await dbContext.SaveChangesAsync(cancellationToken);

            await NotifyUnblockedDependentsAsync(userId, [card.Id], cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.CardArchived,
                card.Id,
                userId,
                includePublicShare: true,
                detail: card.CardKey,
                cancellationToken
            );

            await boardWebhookService.DispatchBoardEventAsync(
                boardId,
                BoardRealtimeEvents.CardArchived,
                $"Archived {card.CardKey}",
                new
                {
                    cardId = card.Id,
                    cardKey = card.CardKey,
                    title = card.Title,
                },
                cancellationToken
            );
        }

        var archiveRollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            [card.Id],
            cancellationToken
        );
        return KanbanAccessHelper.MapCardSummary(card, archiveRollups);
    }

    public async Task<CardSummaryDto> RestoreCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await LoadCardSummaryQuery(asNoTracking: false)
                .Include(c => c.Column)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (card.IsArchived)
        {
            if (card.Column.IsArchived)
            {
                throw new DomainValidationException(
                    $"Restore column '{card.Column.Title}' before restoring {card.CardKey}.",
                    "Parent column archived"
                );
            }

            await KanbanAccessHelper.EnforceColumnWipLimitsAsync(
                dbContext,
                boardId,
                card.Column,
                [(card.Id, card.ColumnId, card.WorkItemTypeId, true)],
                cancellationToken
            );

            var lastPos = (
                await dbContext
                    .Cards.AsNoTracking()
                    .Where(c =>
                        c.BoardId == boardId
                        && c.ColumnId == card.ColumnId
                        && c.SwimlaneId == card.SwimlaneId
                        && !c.IsArchived
                    )
                    .Select(c => c.Position)
                    .ToListAsync(cancellationToken)
            )
                .OrderBy(p => p, StringComparer.Ordinal)
                .LastOrDefault();

            var now = DateTimeOffset.UtcNow;
            card.IsArchived = false;
            card.ArchivedAt = null;
            card.Position = FractionalIndex.GenerateKeyBetween(lastPos, null);

            await KanbanAccessHelper.RebalanceContainerPositionsIfNeededAsync(
                dbContext,
                boardId,
                card.ColumnId,
                card.SwimlaneId,
                card.Position,
                cancellationToken
            );

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = CardActivityType.Restored,
                    Summary = $"Restored {card.CardKey}",
                    OccurredAt = now,
                }
            );

            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.CardArchived,
                card.Id,
                userId,
                includePublicShare: true,
                detail: $"Restored {card.CardKey}",
                cancellationToken
            );
        }

        var restoreRollups = await KanbanAccessHelper.ComputeChildRollupsAsync(
            dbContext,
            [card.Id],
            cancellationToken
        );
        return KanbanAccessHelper.MapCardSummary(card, restoreRollups);
    }

    public async Task DeleteCardPermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext
                .Cards.AsSplitQuery()
                .Include(c => c.Labels)
                .Include(c => c.Assignees)
                .Include(c => c.Comments)
                .Include(c => c.Checklists)
                    .ThenInclude(cl => cl.Items)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var activities = await dbContext
            .CardActivities.Where(a => a.CardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.CardActivities.RemoveRange(activities);

        var attachments = await dbContext
            .CardAttachments.Where(a => a.CardId == cardId)
            .ToListAsync(cancellationToken);
        var fileKeysToDelete = attachments
            .Select(a => (a.StorageKey, a.ThumbnailStorageKey))
            .ToList();
        dbContext.CardAttachments.RemoveRange(attachments);

        var cardLinks = await dbContext
            .CardLinks.Where(l => l.SourceCardId == cardId || l.TargetCardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.CardLinks.RemoveRange(cardLinks);

        var customFieldValues = await dbContext
            .CardCustomFieldValues.Where(v => v.CardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.CardCustomFieldValues.RemoveRange(customFieldValues);

        var timeEntries = await dbContext
            .CardTimeEntries.Where(t => t.CardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.CardTimeEntries.RemoveRange(timeEntries);

        var recurringRefs = await dbContext
            .RecurringCardRules.Where(r => r.SourceCardId == cardId)
            .ToListAsync(cancellationToken);
        foreach (var rule in recurringRefs)
        {
            rule.SourceCardId = null;
        }

        var notifications = await dbContext
            .UserNotifications.Where(n => n.CardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.UserNotifications.RemoveRange(notifications);

        var focusPins = await dbContext
            .UserFocusPins.Where(p => p.CardId == cardId)
            .ToListAsync(cancellationToken);
        dbContext.UserFocusPins.RemoveRange(focusPins);

        var childCards = await dbContext
            .Cards.Where(c => c.ParentCardId == cardId)
            .ToListAsync(cancellationToken);
        foreach (var child in childCards)
        {
            child.ParentCardId = null;
        }

        foreach (var checklist in card.Checklists)
        {
            dbContext.CardChecklistItems.RemoveRange(checklist.Items);
        }
        dbContext.CardChecklists.RemoveRange(card.Checklists);
        dbContext.CardComments.RemoveRange(card.Comments);
        dbContext.CardAssignees.RemoveRange(card.Assignees);
        dbContext.CardLabels.RemoveRange(card.Labels);
        dbContext.Cards.Remove(card);

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var fileKey in fileKeysToDelete)
        {
            await fileStorage.DeleteAsync(
                fileKey.StorageKey,
                fileKey.ThumbnailStorageKey,
                CancellationToken.None
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardDeleted,
            cardId,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CardDeleted,
            $"Deleted {card.CardKey}",
            new
            {
                cardId,
                cardKey = card.CardKey,
                title = card.Title,
            },
            cancellationToken
        );
    }

    public async Task<CardChecklistDto> CreateChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateChecklistRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Checklist title cannot be empty.",
                "Invalid checklist title"
            );
        }

        await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var lastPos = (
            await dbContext
                .CardChecklists.AsNoTracking()
                .Where(cl => cl.CardId == cardId)
                .Select(cl => cl.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault();

        var checklist = new CardChecklist
        {
            Id = Guid.NewGuid(),
            CardId = cardId,
            Title = request.Title.Trim(),
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
        };

        dbContext.CardChecklists.Add(checklist);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: checklist.Title,
            cancellationToken
        );

        return MapChecklist(checklist);
    }

    public async Task<CardChecklistDto> UpdateChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        UpdateChecklistRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Checklist title cannot be empty.",
                "Invalid checklist title"
            );
        }

        await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var checklist =
            await dbContext
                .CardChecklists.Include(cl => cl.Items)
                    .ThenInclude(i => i.Assignee)
                .FirstOrDefaultAsync(
                    cl => cl.Id == checklistId && cl.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Checklist '{checklistId}' was not found.");

        checklist.Title = request.Title.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: checklist.Title,
            cancellationToken
        );

        return MapChecklist(checklist);
    }

    public async Task DeleteChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        CancellationToken cancellationToken = default
    )
    {
        await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var checklist =
            await dbContext
                .CardChecklists.Include(cl => cl.Items)
                .FirstOrDefaultAsync(
                    cl => cl.Id == checklistId && cl.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Checklist '{checklistId}' was not found.");

        dbContext.CardChecklistItems.RemoveRange(checklist.Items);
        dbContext.CardChecklists.Remove(checklist);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: "Deleted checklist",
            cancellationToken
        );
    }

    public async Task<CardChecklistItemDto> CreateChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        CreateChecklistItemRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Checklist item title cannot be empty.",
                "Invalid item title"
            );
        }

        await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var checklistExists = await dbContext.CardChecklists.AnyAsync(
            cl => cl.Id == checklistId && cl.CardId == cardId,
            cancellationToken
        );
        if (!checklistExists)
        {
            throw new NotFoundException($"Checklist '{checklistId}' was not found.");
        }

        string? assigneeUsername = null;
        if (request.AssigneeId.HasValue)
        {
            await ValidateBoardMembersAsync(boardId, [request.AssigneeId.Value], cancellationToken);
            assigneeUsername = await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == request.AssigneeId.Value)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var lastPos = (
            await dbContext
                .CardChecklistItems.AsNoTracking()
                .Where(i => i.ChecklistId == checklistId)
                .Select(i => i.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault();

        var item = new CardChecklistItem
        {
            Id = Guid.NewGuid(),
            ChecklistId = checklistId,
            Title = request.Title.Trim(),
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
            DueDate = request.DueDate,
            AssigneeId = request.AssigneeId,
        };

        dbContext.CardChecklistItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: item.Title,
            cancellationToken
        );

        return MapChecklistItem(item, assigneeUsername);
    }

    public async Task<CardChecklistItemDto> UpdateChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        UpdateChecklistItemRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Checklist item title cannot be empty.",
                "Invalid item title"
            );
        }

        var card = await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var checklistExists = await dbContext.CardChecklists.AnyAsync(
            cl => cl.Id == checklistId && cl.CardId == cardId,
            cancellationToken
        );
        if (!checklistExists)
        {
            throw new NotFoundException($"Checklist '{checklistId}' was not found.");
        }

        var item =
            await dbContext
                .CardChecklistItems.Include(i => i.Assignee)
                .FirstOrDefaultAsync(
                    i => i.Id == itemId && i.ChecklistId == checklistId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Checklist item '{itemId}' was not found.");

        string? assigneeUsername = null;
        if (request.AssigneeId.HasValue)
        {
            await ValidateBoardMembersAsync(boardId, [request.AssigneeId.Value], cancellationToken);
            assigneeUsername = await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == request.AssigneeId.Value)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var wasCompleted = item.IsCompleted;
        item.Title = request.Title.Trim();
        item.IsCompleted = request.IsCompleted;
        item.DueDate = request.DueDate;
        item.AssigneeId = request.AssigneeId;

        if (!wasCompleted && request.IsCompleted)
        {
            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = cardId,
                    ActorUserId = userId,
                    EventType = CardActivityType.ChecklistCompleted,
                    Summary = $"Completed checklist item \"{item.Title}\" on {card.CardKey}",
                    OccurredAt = DateTimeOffset.UtcNow,
                }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (!wasCompleted && request.IsCompleted)
        {
            var itemStates = await dbContext
                .CardChecklistItems.AsNoTracking()
                .Where(i => i.Checklist.CardId == cardId)
                .Select(i => i.IsCompleted)
                .ToListAsync(cancellationToken);

            if (itemStates.Count > 0 && itemStates.All(done => done))
            {
                var columnStage = await dbContext
                    .BoardColumns.AsNoTracking()
                    .Where(c => c.Id == card.ColumnId)
                    .Select(c => c.Stage)
                    .FirstOrDefaultAsync(cancellationToken);

                await automationRuleEngine.EvaluateAsync(
                    new AutomationTriggerContext(
                        boardId,
                        cardId,
                        userId,
                        AutomationTriggerType.ChecklistCompleted,
                        card.ColumnId,
                        columnStage
                    ),
                    depth: 0,
                    cancellationToken
                );
            }
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: item.Title,
            cancellationToken
        );

        return MapChecklistItem(item, assigneeUsername ?? item.Assignee?.Username);
    }

    public async Task DeleteChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        CancellationToken cancellationToken = default
    )
    {
        await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);

        var checklistExists = await dbContext.CardChecklists.AnyAsync(
            cl => cl.Id == checklistId && cl.CardId == cardId,
            cancellationToken
        );
        if (!checklistExists)
        {
            throw new NotFoundException($"Checklist '{checklistId}' was not found.");
        }

        var item =
            await dbContext.CardChecklistItems.FirstOrDefaultAsync(
                i => i.Id == itemId && i.ChecklistId == checklistId,
                cancellationToken
            ) ?? throw new NotFoundException($"Checklist item '{itemId}' was not found.");

        dbContext.CardChecklistItems.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ChecklistChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: "Deleted checklist item",
            cancellationToken
        );
    }

    public async Task<CardCommentDto> CreateCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.BodyMarkdown))
        {
            throw new DomainValidationException("Comment body cannot be empty.", "Invalid comment");
        }

        var card = await RequireCardEditorAsync(userId, boardId, cardId, cancellationToken);
        var username =
            await dbContext
                .Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Unknown";

        var comment = new CardComment
        {
            Id = Guid.NewGuid(),
            CardId = cardId,
            AuthorId = userId,
            BodyMarkdown = request.BodyMarkdown.Trim(),
            IsEdited = false,
        };

        dbContext.CardComments.Add(comment);
        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.Commented,
                Summary = $"Commented on {card.CardKey}",
                OccurredAt = DateTimeOffset.UtcNow,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        var notifiedUserIds = new HashSet<Guid> { userId };
        var mentionedUsernames = KanbanAccessHelper.ExtractMentions(comment.BodyMarkdown);
        if (mentionedUsernames.Count > 0)
        {
            var members = await dbContext
                .BoardMembers.AsNoTracking()
                .Include(m => m.User)
                .Where(m => m.BoardId == boardId)
                .ToListAsync(cancellationToken);

            var mentionedSet = mentionedUsernames.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var member in members)
            {
                if (
                    member.UserId != userId
                    && mentionedSet.Contains(member.User.Username)
                    && notifiedUserIds.Add(member.UserId)
                )
                {
                    await notificationService.NotifyAsync(
                        new CreateNotificationInput(
                            member.UserId,
                            NotificationType.Mentioned,
                            $"{username} mentioned you on {card.CardKey}",
                            comment.BodyMarkdown,
                            $"/boards/{boardId}/cards/{card.CardKey}",
                            boardId,
                            card.Id,
                            $"mention:{comment.Id}:{member.UserId}",
                            GroupKey: $"mention:{card.Id}",
                            GroupContextLabel: card.CardKey,
                            GroupItemLabel: $"{username}: {comment.BodyMarkdown}",
                            GroupActionUrl: $"/boards/{boardId}/cards/{card.CardKey}"
                        ),
                        cancellationToken
                    );
                }
            }
        }

        var assigneeIds = await dbContext
            .CardAssignees.AsNoTracking()
            .Where(a => a.CardId == cardId)
            .Select(a => a.UserId)
            .ToListAsync(cancellationToken);
        foreach (var assigneeId in assigneeIds)
        {
            if (notifiedUserIds.Add(assigneeId))
            {
                await notificationService.NotifyAsync(
                    new CreateNotificationInput(
                        assigneeId,
                        NotificationType.CommentAdded,
                        $"New comment on {card.CardKey}",
                        $"{username}: {comment.BodyMarkdown}",
                        $"/boards/{boardId}/cards/{card.CardKey}",
                        boardId,
                        card.Id,
                        $"comment:{comment.Id}:{assigneeId}",
                        GroupKey: $"comment:{card.Id}",
                        GroupContextLabel: card.CardKey,
                        GroupItemLabel: $"{username}: {comment.BodyMarkdown}",
                        GroupActionUrl: $"/boards/{boardId}/cards/{card.CardKey}"
                    ),
                    cancellationToken
                );
            }
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CommentChanged,
            cardId,
            userId,
            includePublicShare: false,
            detail: card.CardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CommentChanged,
            $"{username} commented on {card.CardKey}",
            new
            {
                cardId = card.Id,
                cardKey = card.CardKey,
                commentId = comment.Id,
            },
            cancellationToken
        );

        return new CardCommentDto(
            comment.Id,
            comment.CardId,
            comment.AuthorId,
            username,
            comment.BodyMarkdown,
            comment.IsEdited,
            comment.CreatedAt,
            comment.ModifiedAt
        );
    }

    public async Task<CardCommentDto> UpdateCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid commentId,
        UpdateCommentRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.BodyMarkdown))
        {
            throw new DomainValidationException("Comment body cannot be empty.", "Invalid comment");
        }

        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var cardExists = await dbContext.Cards.AnyAsync(
            c => c.Id == cardId && c.BoardId == boardId,
            cancellationToken
        );
        if (!cardExists)
        {
            throw new NotFoundException($"Card '{cardId}' was not found.");
        }

        var comment =
            await dbContext
                .CardComments.Include(cm => cm.Author)
                .FirstOrDefaultAsync(
                    cm => cm.Id == commentId && cm.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Comment '{commentId}' was not found.");

        if (comment.AuthorId != userId && membership.Role != BoardRole.Owner)
        {
            throw new ForbiddenException("Only the comment author or board owner can edit it.");
        }

        comment.BodyMarkdown = request.BodyMarkdown.Trim();
        comment.IsEdited = true;

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CommentChanged,
            cardId,
            userId,
            includePublicShare: false,
            detail: "Edited comment",
            cancellationToken
        );

        return new CardCommentDto(
            comment.Id,
            comment.CardId,
            comment.AuthorId,
            comment.Author.Username,
            comment.BodyMarkdown,
            comment.IsEdited,
            comment.CreatedAt,
            comment.ModifiedAt
        );
    }

    public async Task DeleteCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid commentId,
        CancellationToken cancellationToken = default
    )
    {
        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var cardExists = await dbContext.Cards.AnyAsync(
            c => c.Id == cardId && c.BoardId == boardId,
            cancellationToken
        );
        if (!cardExists)
        {
            throw new NotFoundException($"Card '{cardId}' was not found.");
        }

        var comment =
            await dbContext.CardComments.FirstOrDefaultAsync(
                cm => cm.Id == commentId && cm.CardId == cardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Comment '{commentId}' was not found.");

        if (comment.AuthorId != userId && membership.Role != BoardRole.Owner)
        {
            throw new ForbiddenException("Only the comment author or board owner can delete it.");
        }

        dbContext.CardComments.Remove(comment);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CommentChanged,
            cardId,
            userId,
            includePublicShare: false,
            detail: "Deleted comment",
            cancellationToken
        );
    }

    public async Task<BulkCardActionResultDto> BulkActionAsync(
        Guid userId,
        Guid boardId,
        BulkCardActionRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.CardIds is null || request.CardIds.Count == 0)
        {
            throw new DomainValidationException(
                "Select at least one card to perform a bulk action.",
                "No cards selected"
            );
        }

        var distinctCardIds = request.CardIds.Distinct().ToList();
        if (distinctCardIds.Count > 200)
        {
            throw new DomainValidationException(
                "Bulk actions can affect at most 200 cards at once.",
                "Too many cards selected"
            );
        }

        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var cards = await dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Column)
            .Include(c => c.WorkItemType)
                .ThenInclude(t => t!.AllowedStatuses)
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
            .Include(c => c.Comments)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Where(c => c.BoardId == boardId && distinctCardIds.Contains(c.Id))
            .ToListAsync(cancellationToken);

        if (cards.Count != distinctCardIds.Count)
        {
            throw new DomainValidationException(
                "One or more selected cards were not found on this board.",
                "Invalid card selection"
            );
        }

        if (
            request.Action != BulkCardActionType.Delete
            && request.Action != BulkCardActionType.Archive
            && cards.Any(c => c.IsArchived)
        )
        {
            throw new DomainValidationException(
                "Archived cards cannot be modified by bulk edits.",
                "Archived card selected"
            );
        }

        var now = DateTimeOffset.UtcNow;
        var fileKeysToDelete = new List<(string StorageKey, string? ThumbnailStorageKey)>();
        var bulkMovedTransitions =
            new List<(Guid CardId, Guid ToColumnId, ColumnStage ToStage, bool EnteredDone)>();
        var bulkArchivedIds = new List<Guid>();

        switch (request.Action)
        {
            case BulkCardActionType.MoveToColumn:
            {
                if (!request.TargetColumnId.HasValue)
                {
                    throw new DomainValidationException(
                        "Target column is required for bulk move.",
                        "Missing target column"
                    );
                }

                var targetColumn =
                    await dbContext.BoardColumns.FirstOrDefaultAsync(
                        c =>
                            c.Id == request.TargetColumnId.Value
                            && c.BoardId == boardId
                            && !c.IsArchived,
                        cancellationToken
                    )
                    ?? throw new DomainValidationException(
                        $"Target column '{request.TargetColumnId.Value}' was not found on this board.",
                        "Invalid target column"
                    );

                if (request.TargetSwimlaneId.HasValue)
                {
                    var swimlaneExists = await dbContext.BoardSwimlanes.AnyAsync(
                        s =>
                            s.Id == request.TargetSwimlaneId.Value
                            && s.BoardId == boardId
                            && !s.IsArchived,
                        cancellationToken
                    );
                    if (!swimlaneExists)
                    {
                        throw new DomainValidationException(
                            $"Target swimlane '{request.TargetSwimlaneId.Value}' was not found on this board.",
                            "Invalid target swimlane"
                        );
                    }
                }

                var disallowedCards = cards
                    .Where(c =>
                        c.ColumnId != targetColumn.Id
                        && c.WorkItemType is { AllowedStatuses.Count: > 0 }
                        && !c.WorkItemType.AllowedStatuses.Any(s =>
                            s.StatusColumnId == targetColumn.Id
                        )
                    )
                    .ToList();
                if (disallowedCards.Count > 0)
                {
                    var preview = string.Join(
                        ", ",
                        disallowedCards.Take(3).Select(c => $"{c.CardKey} ({c.WorkItemType!.Name})")
                    );
                    var suffix =
                        disallowedCards.Count > 3 ? $" and {disallowedCards.Count - 3} more" : "";
                    throw new DomainValidationException(
                        $"{preview}{suffix} cannot move into status '{targetColumn.Title}' under project workflow rules.",
                        "Workflow status not allowed"
                    );
                }

                await KanbanAccessHelper.EnforceColumnWipLimitsAsync(
                    dbContext,
                    boardId,
                    targetColumn,
                    cards
                        .Where(c => !c.IsArchived)
                        .Select(c => (c.Id, (Guid?)c.ColumnId, c.WorkItemTypeId, false))
                        .ToList(),
                    cancellationToken
                );

                var existingPositions = (
                    await dbContext
                        .Cards.AsNoTracking()
                        .Where(c =>
                            c.BoardId == boardId
                            && c.ColumnId == targetColumn.Id
                            && c.SwimlaneId == request.TargetSwimlaneId
                            && !c.IsArchived
                            && !distinctCardIds.Contains(c.Id)
                        )
                        .Select(c => c.Position)
                        .ToListAsync(cancellationToken)
                )
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .ToList();

                var lastPosition = existingPositions.LastOrDefault();

                foreach (var card in cards.OrderBy(c => c.Position, StringComparer.Ordinal))
                {
                    var sourceColumn = card.Column;
                    var columnChanged = sourceColumn.Id != targetColumn.Id;
                    var swimlaneChanged = card.SwimlaneId != request.TargetSwimlaneId;

                    lastPosition = FractionalIndex.GenerateKeyBetween(lastPosition, null);
                    card.ColumnId = targetColumn.Id;
                    if (columnChanged)
                    {
                        card.ColumnEnteredAt = now;
                    }
                    card.SwimlaneId = request.TargetSwimlaneId;
                    card.Position = lastPosition;
                    card.CompletedAt =
                        targetColumn.Stage == ColumnStage.Done ? (card.CompletedAt ?? now) : null;
                    if (targetColumn.Stage == ColumnStage.Done)
                    {
                        if (request.Resolution is not null)
                        {
                            card.Resolution = NormalizeOptional(request.Resolution);
                        }

                        if (
                            !string.IsNullOrWhiteSpace(request.ClosingCommentMarkdown)
                            && sourceColumn.Stage != ColumnStage.Done
                        )
                        {
                            AddClosingComment(
                                boardId,
                                card,
                                userId,
                                request.ClosingCommentMarkdown,
                                now
                            );
                        }
                    }
                    else
                    {
                        card.Resolution = null;
                    }

                    if (columnChanged)
                    {
                        var bulkTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                            dbContext,
                            board,
                            cancellationToken
                        );
                        ApplyCardMoveRecurrenceState(
                            card,
                            sourceColumn.Stage,
                            targetColumn.Stage,
                            now,
                            bulkTimeZone
                        );
                    }

                    if (columnChanged || swimlaneChanged)
                    {
                        if (columnChanged)
                        {
                            var enteredDone =
                                sourceColumn.Stage != ColumnStage.Done
                                && targetColumn.Stage == ColumnStage.Done;
                            bulkMovedTransitions.Add(
                                (card.Id, targetColumn.Id, targetColumn.Stage, enteredDone)
                            );
                        }

                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.Moved,
                                FromColumnId = sourceColumn.Id,
                                ToColumnId = targetColumn.Id,
                                FromStage = sourceColumn.Stage,
                                ToStage = targetColumn.Stage,
                                Summary = $"Bulk moved {card.CardKey} to {targetColumn.Title}",
                                ChangesJson = columnChanged
                                    ? CardActivityChangeFormatter.SerializeChanges([
                                        new CardActivityChangeDto(
                                            "Status",
                                            sourceColumn.Title,
                                            targetColumn.Title
                                        ),
                                    ])
                                    : null,
                                OccurredAt = now,
                            }
                        );
                    }
                }

                await KanbanAccessHelper.RebalanceContainerPositionsIfNeededAsync(
                    dbContext,
                    boardId,
                    targetColumn.Id,
                    request.TargetSwimlaneId,
                    lastPosition,
                    cancellationToken
                );

                break;
            }
            case BulkCardActionType.SetPriority:
            {
                if (!request.Priority.HasValue)
                {
                    throw new DomainValidationException(
                        "Priority is required for bulk priority update.",
                        "Missing priority"
                    );
                }

                foreach (var card in cards)
                {
                    var oldPriority = card.Priority;
                    card.Priority = request.Priority.Value;
                    var priorityChange = CardActivityChangeFormatter.CreatePriorityChange(
                        oldPriority,
                        card.Priority
                    );
                    dbContext.CardActivities.Add(
                        new CardActivity
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            CardId = card.Id,
                            ActorUserId = userId,
                            EventType = CardActivityType.Updated,
                            Summary =
                                $"Bulk set priority to {request.Priority.Value} on {card.CardKey}",
                            ChangesJson = priorityChange is null
                                ? null
                                : CardActivityChangeFormatter.SerializeChanges([priorityChange]),
                            OccurredAt = now,
                        }
                    );
                }

                break;
            }
            case BulkCardActionType.SetDueDate:
            {
                if (request.DueDate.HasValue)
                {
                    var dueDateDay = request.DueDate.Value.UtcDateTime.Date;
                    var invalidStartCards = cards
                        .Where(c =>
                            c.StartDate.HasValue && c.StartDate.Value.UtcDateTime.Date > dueDateDay
                        )
                        .ToList();
                    if (invalidStartCards.Count > 0)
                    {
                        var preview = string.Join(
                            ", ",
                            invalidStartCards.Take(3).Select(c => c.CardKey)
                        );
                        var suffix =
                            invalidStartCards.Count > 3
                                ? $" and {invalidStartCards.Count - 3} more"
                                : "";
                        throw new DomainValidationException(
                            $"{preview}{suffix} have a start date later than the chosen due date.",
                            "Invalid date range"
                        );
                    }
                }

                var bulkDueTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                    dbContext,
                    board,
                    cancellationToken
                );
                foreach (var card in cards)
                {
                    var oldDueDate = card.DueDate;
                    var dueDateChanged = oldDueDate != request.DueDate;
                    var alreadyRequeuedInDone =
                        card.Column.Stage == ColumnStage.Done
                        && card.LastRequeuedAt.HasValue
                        && !card.NextRequeueAt.HasValue;

                    card.DueDate = request.DueDate;

                    if (
                        dueDateChanged
                        && card.RecurrenceFrequency != CardRecurrenceFrequency.None
                        && !card.RecurrenceRequeueImmediately
                        && card.RecurrenceMode == CardRecurrenceMode.FixedSchedule
                        && !alreadyRequeuedInDone
                    )
                    {
                        card.NextRequeueAt = CardRecurrenceHelper.CalculateNextRequeueAt(
                            card.RecurrenceFrequency,
                            card.RecurrenceIntervalDays,
                            card.RecurrenceIntervalUnit,
                            card.RecurrenceIntervalValue,
                            card.RecurrenceDaysOfWeek,
                            card.RecurrenceDayOfMonth,
                            now,
                            card.DueDate,
                            CardRecurrenceMode.FixedSchedule,
                            bulkDueTimeZone,
                            card.RecurrenceMonthlyPattern,
                            card.RecurrenceMonthlyOrdinal,
                            card.RecurrenceMonthlyDayType
                        );
                    }

                    var dueChange = CardActivityChangeFormatter.CreateDateChange(
                        "Due date",
                        oldDueDate,
                        card.DueDate
                    );
                    if (dueChange is not null)
                    {
                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.Updated,
                                Summary = card.DueDate.HasValue
                                    ? $"Bulk set due date to {card.DueDate.Value.UtcDateTime:MMM d, yyyy} on {card.CardKey}"
                                    : $"Bulk cleared due date on {card.CardKey}",
                                ChangesJson = CardActivityChangeFormatter.SerializeChanges([
                                    dueChange,
                                ]),
                                OccurredAt = now,
                            }
                        );
                    }
                }

                break;
            }
            case BulkCardActionType.AddLabel:
            case BulkCardActionType.RemoveLabel:
            {
                if (!request.LabelId.HasValue)
                {
                    throw new DomainValidationException(
                        "LabelId is required for bulk label update.",
                        "Missing label"
                    );
                }

                await ValidateBoardLabelsAsync(boardId, [request.LabelId.Value], cancellationToken);
                var labelId = request.LabelId.Value;
                var labelName =
                    await dbContext
                        .BoardLabels.AsNoTracking()
                        .Where(l => l.BoardId == boardId && l.Id == labelId)
                        .Select(l => l.Name)
                        .FirstOrDefaultAsync(cancellationToken)
                    ?? "label";

                foreach (var card in cards)
                {
                    var existing = card.Labels.FirstOrDefault(l => l.LabelId == labelId);
                    if (request.Action == BulkCardActionType.AddLabel && existing is null)
                    {
                        dbContext.CardLabels.Add(
                            new CardLabel { CardId = card.Id, LabelId = labelId }
                        );
                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.LabelChanged,
                                Summary = CardActivityChangeFormatter.BuildSummary([
                                    $"Bulk added label {labelName} to {card.CardKey}",
                                ]),
                                ChangesJson = CardActivityChangeFormatter.SerializeChanges([
                                    new CardActivityChangeDto(
                                        "Labels",
                                        null,
                                        null,
                                        "list",
                                        Added: [labelName]
                                    ),
                                ]),
                                OccurredAt = now,
                            }
                        );
                    }
                    else if (
                        request.Action == BulkCardActionType.RemoveLabel
                        && existing is not null
                    )
                    {
                        dbContext.CardLabels.Remove(existing);
                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.LabelChanged,
                                Summary = CardActivityChangeFormatter.BuildSummary([
                                    $"Bulk removed label {labelName} from {card.CardKey}",
                                ]),
                                ChangesJson = CardActivityChangeFormatter.SerializeChanges([
                                    new CardActivityChangeDto(
                                        "Labels",
                                        null,
                                        null,
                                        "list",
                                        Removed: [labelName]
                                    ),
                                ]),
                                OccurredAt = now,
                            }
                        );
                    }
                }

                break;
            }
            case BulkCardActionType.AddAssignee:
            case BulkCardActionType.RemoveAssignee:
            {
                if (!request.AssigneeUserId.HasValue)
                {
                    throw new DomainValidationException(
                        "AssigneeUserId is required for bulk assignee update.",
                        "Missing assignee"
                    );
                }

                var assigneeId = request.AssigneeUserId.Value;
                if (request.Action == BulkCardActionType.AddAssignee)
                {
                    await ValidateBoardMembersAsync(boardId, [assigneeId], cancellationToken);
                }

                var assigneeUsername =
                    await dbContext
                        .Users.AsNoTracking()
                        .Where(u => u.Id == assigneeId)
                        .Select(u => u.Username)
                        .FirstOrDefaultAsync(cancellationToken)
                    ?? "member";

                foreach (var card in cards)
                {
                    var existing = card.Assignees.FirstOrDefault(a => a.UserId == assigneeId);
                    if (request.Action == BulkCardActionType.AddAssignee && existing is null)
                    {
                        dbContext.CardAssignees.Add(
                            new CardAssignee
                            {
                                CardId = card.Id,
                                UserId = assigneeId,
                                AssignedAt = now,
                            }
                        );
                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.Assigned,
                                Summary = CardActivityChangeFormatter.BuildSummary([
                                    $"Bulk assigned {assigneeUsername} to {card.CardKey}",
                                ]),
                                ChangesJson = CardActivityChangeFormatter.SerializeChanges([
                                    new CardActivityChangeDto(
                                        "Assignees",
                                        null,
                                        null,
                                        "list",
                                        Added: [assigneeUsername]
                                    ),
                                ]),
                                OccurredAt = now,
                            }
                        );
                    }
                    else if (
                        request.Action == BulkCardActionType.RemoveAssignee
                        && existing is not null
                    )
                    {
                        dbContext.CardAssignees.Remove(existing);
                        dbContext.CardActivities.Add(
                            new CardActivity
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                CardId = card.Id,
                                ActorUserId = userId,
                                EventType = CardActivityType.Unassigned,
                                Summary = CardActivityChangeFormatter.BuildSummary([
                                    $"Bulk unassigned {assigneeUsername} from {card.CardKey}",
                                ]),
                                ChangesJson = CardActivityChangeFormatter.SerializeChanges([
                                    new CardActivityChangeDto(
                                        "Assignees",
                                        null,
                                        null,
                                        "list",
                                        Removed: [assigneeUsername]
                                    ),
                                ]),
                                OccurredAt = now,
                            }
                        );
                    }
                }

                break;
            }
            case BulkCardActionType.Archive:
            {
                foreach (var card in cards.Where(c => !c.IsArchived))
                {
                    card.IsArchived = true;
                    card.ArchivedAt = now;
                    bulkArchivedIds.Add(card.Id);
                    dbContext.CardActivities.Add(
                        new CardActivity
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            CardId = card.Id,
                            ActorUserId = userId,
                            EventType = CardActivityType.Archived,
                            Summary = $"Bulk archived {card.CardKey}",
                            OccurredAt = now,
                        }
                    );
                }

                if (bulkArchivedIds.Count > 0)
                {
                    await StopRunningTimersForCardsAsync(bulkArchivedIds, now, cancellationToken);
                }

                break;
            }
            case BulkCardActionType.Delete:
            {
                var activities = await dbContext
                    .CardActivities.Where(a => distinctCardIds.Contains(a.CardId))
                    .ToListAsync(cancellationToken);
                dbContext.CardActivities.RemoveRange(activities);

                var attachments = await dbContext
                    .CardAttachments.Where(a => distinctCardIds.Contains(a.CardId))
                    .ToListAsync(cancellationToken);
                fileKeysToDelete.AddRange(
                    attachments.Select(a => (a.StorageKey, a.ThumbnailStorageKey))
                );
                dbContext.CardAttachments.RemoveRange(attachments);

                var links = await dbContext
                    .CardLinks.Where(l =>
                        distinctCardIds.Contains(l.SourceCardId)
                        || distinctCardIds.Contains(l.TargetCardId)
                    )
                    .ToListAsync(cancellationToken);
                dbContext.CardLinks.RemoveRange(links);

                var customFieldValues = await dbContext
                    .CardCustomFieldValues.Where(v => distinctCardIds.Contains(v.CardId))
                    .ToListAsync(cancellationToken);
                dbContext.CardCustomFieldValues.RemoveRange(customFieldValues);

                var timeEntries = await dbContext
                    .CardTimeEntries.Where(t => distinctCardIds.Contains(t.CardId))
                    .ToListAsync(cancellationToken);
                dbContext.CardTimeEntries.RemoveRange(timeEntries);

                var recurringRefs = await dbContext
                    .RecurringCardRules.Where(r =>
                        r.SourceCardId.HasValue && distinctCardIds.Contains(r.SourceCardId.Value)
                    )
                    .ToListAsync(cancellationToken);
                foreach (var rule in recurringRefs)
                {
                    rule.SourceCardId = null;
                }

                var notifications = await dbContext
                    .UserNotifications.Where(n =>
                        n.CardId.HasValue && distinctCardIds.Contains(n.CardId.Value)
                    )
                    .ToListAsync(cancellationToken);
                dbContext.UserNotifications.RemoveRange(notifications);

                var bulkFocusPins = await dbContext
                    .UserFocusPins.Where(p => distinctCardIds.Contains(p.CardId))
                    .ToListAsync(cancellationToken);
                dbContext.UserFocusPins.RemoveRange(bulkFocusPins);

                var bulkChildCards = await dbContext
                    .Cards.Where(c =>
                        c.ParentCardId.HasValue && distinctCardIds.Contains(c.ParentCardId.Value)
                    )
                    .ToListAsync(cancellationToken);
                foreach (var child in bulkChildCards)
                {
                    child.ParentCardId = null;
                }

                foreach (var card in cards)
                {
                    foreach (var checklist in card.Checklists)
                    {
                        dbContext.CardChecklistItems.RemoveRange(checklist.Items);
                    }
                    dbContext.CardChecklists.RemoveRange(card.Checklists);
                    dbContext.CardComments.RemoveRange(card.Comments);
                    dbContext.CardAssignees.RemoveRange(card.Assignees);
                    dbContext.CardLabels.RemoveRange(card.Labels);
                }

                dbContext.Cards.RemoveRange(cards);
                break;
            }
            default:
                throw new DomainValidationException(
                    $"Unsupported bulk action '{request.Action}'.",
                    "Unsupported action"
                );
        }

        var bulkDoneCardIds = bulkMovedTransitions
            .Where(t => t.EnteredDone)
            .Select(t => t.CardId)
            .ToList();
        if (
            bulkDoneCardIds.Count > 0
            && BoardFeatureSettingsSerializer
                .Deserialize(board.FeatureSettingsJson)
                .AutoStopTimersOnDone
        )
        {
            await StopRunningTimersForCardsAsync(bulkDoneCardIds, now, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var transition in bulkMovedTransitions)
                {
                    await TriggerColumnMoveHooksAsync(
                        boardId,
                        transition.CardId,
                        userId,
                        transition.ToColumnId,
                        transition.ToStage,
                        transition.EnteredDone,
                        cancellationToken
                    );
                }

                if (bulkArchivedIds.Count > 0)
                {
                    await NotifyUnblockedDependentsAsync(
                        userId,
                        bulkArchivedIds,
                        cancellationToken
                    );
                }
            },
            cancellationToken
        );

        foreach (var fileKey in fileKeysToDelete)
        {
            await fileStorage.DeleteAsync(
                fileKey.StorageKey,
                fileKey.ThumbnailStorageKey,
                CancellationToken.None
            );
        }

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            null,
            userId,
            includePublicShare: true,
            detail: $"Bulk {request.Action} ({distinctCardIds.Count} cards)",
            cancellationToken
        );

        return new BulkCardActionResultDto(distinctCardIds.Count, distinctCardIds);
    }

    public async Task<BulkCardActionResultDto> BulkEditCardsAsync(
        Guid userId,
        Guid boardId,
        BulkEditCardsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.CardIds is null || request.CardIds.Count == 0)
        {
            throw new DomainValidationException(
                "Select at least one card to bulk edit.",
                "No cards selected"
            );
        }

        var distinctCardIds = request.CardIds.Distinct().ToList();
        if (distinctCardIds.Count > 200)
        {
            throw new DomainValidationException(
                "Bulk edit can affect at most 200 cards at once.",
                "Too many cards selected"
            );
        }

        var hasLabelChanges =
            request.AddLabelIds is { Count: > 0 } || request.RemoveLabelIds is { Count: > 0 };
        var hasAssigneeChanges =
            request.AddAssigneeIds is { Count: > 0 } || request.RemoveAssigneeIds is { Count: > 0 };
        var hasCustomFieldChanges = request.CustomFieldUpdates is { Count: > 0 };
        var hasAnyChange =
            request.UpdateColumn
            || request.UpdateSwimlane
            || request.UpdateWorkItemType
            || request.UpdateParentCard
            || request.UpdatePriority
            || request.UpdateStartDate
            || request.UpdateDueDate
            || request.UpdateStoryPoints
            || request.UpdateCoverColor
            || request.UpdateResolution
            || request.UpdateRecurrence
            || hasLabelChanges
            || hasAssigneeChanges
            || hasCustomFieldChanges;

        if (!hasAnyChange)
        {
            throw new DomainValidationException(
                "Specify at least one field to update.",
                "No changes requested"
            );
        }

        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var cards = await dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Column)
            .Include(c => c.WorkItemType)
                .ThenInclude(t => t!.AllowedStatuses)
            .Include(c => c.ParentCard)
            .Include(c => c.Labels)
                .ThenInclude(l => l.Label)
            .Include(c => c.Assignees)
                .ThenInclude(a => a.User)
            .Include(c => c.CustomFieldValues)
            .Where(c => c.BoardId == boardId && distinctCardIds.Contains(c.Id))
            .ToListAsync(cancellationToken);

        if (cards.Count != distinctCardIds.Count)
        {
            throw new DomainValidationException(
                "One or more selected cards were not found on this board.",
                "Invalid card selection"
            );
        }

        if (cards.Any(c => c.IsArchived))
        {
            throw new DomainValidationException(
                "Archived cards cannot be modified by bulk edits.",
                "Archived card selected"
            );
        }

        BoardColumn? targetColumn = null;
        if (request.UpdateColumn)
        {
            if (!request.TargetColumnId.HasValue)
            {
                throw new DomainValidationException(
                    "Target column is required when updating status.",
                    "Missing target column"
                );
            }

            targetColumn =
                await dbContext.BoardColumns.FirstOrDefaultAsync(
                    c =>
                        c.Id == request.TargetColumnId.Value
                        && c.BoardId == boardId
                        && !c.IsArchived,
                    cancellationToken
                )
                ?? throw new DomainValidationException(
                    $"Target column '{request.TargetColumnId.Value}' was not found on this board.",
                    "Invalid target column"
                );
        }

        if (request.UpdateSwimlane && request.TargetSwimlaneId.HasValue)
        {
            var swimlaneExists = await dbContext.BoardSwimlanes.AnyAsync(
                s =>
                    s.Id == request.TargetSwimlaneId.Value && s.BoardId == boardId && !s.IsArchived,
                cancellationToken
            );
            if (!swimlaneExists)
            {
                throw new DomainValidationException(
                    $"Target swimlane '{request.TargetSwimlaneId.Value}' was not found on this board.",
                    "Invalid target swimlane"
                );
            }
        }

        WorkItemType? targetWorkItemType = null;
        if (request.UpdateWorkItemType)
        {
            if (!request.WorkItemTypeId.HasValue)
            {
                throw new DomainValidationException(
                    "Work item type is required when updating type.",
                    "Missing work item type"
                );
            }

            targetWorkItemType =
                await dbContext
                    .WorkItemTypes.AsNoTracking()
                    .Include(t => t.AllowedStatuses)
                    .FirstOrDefaultAsync(
                        t => t.Id == request.WorkItemTypeId.Value && t.BoardId == boardId,
                        cancellationToken
                    )
                ?? throw new DomainValidationException(
                    $"Work item type '{request.WorkItemTypeId.Value}' was not found on this project.",
                    "Invalid work item type"
                );
        }

        // Validate workflow status compatibility for every card using effective (type, columnId)
        if (targetColumn is not null || targetWorkItemType is not null)
        {
            var disallowedCards = cards
                .Where(c =>
                {
                    var effType = targetWorkItemType ?? c.WorkItemType;
                    var effColId = targetColumn?.Id ?? c.ColumnId;
                    return effType is { AllowedStatuses.Count: > 0 }
                        && !effType.AllowedStatuses.Any(s => s.StatusColumnId == effColId);
                })
                .ToList();

            if (disallowedCards.Count > 0)
            {
                var preview = string.Join(
                    ", ",
                    disallowedCards
                        .Take(3)
                        .Select(c =>
                            $"{c.CardKey} ({(targetWorkItemType ?? c.WorkItemType)!.Name})"
                        )
                );
                var suffix =
                    disallowedCards.Count > 3 ? $" and {disallowedCards.Count - 3} more" : "";
                throw new DomainValidationException(
                    $"{preview}{suffix} cannot use the selected status under project workflow rules.",
                    "Workflow status not allowed"
                );
            }
        }

        if (targetColumn is not null)
        {
            await KanbanAccessHelper.EnforceColumnWipLimitsAsync(
                dbContext,
                boardId,
                targetColumn,
                cards
                    .Where(c => !c.IsArchived)
                    .Select(c =>
                        (c.Id, (Guid?)c.ColumnId, targetWorkItemType?.Id ?? c.WorkItemTypeId, false)
                    )
                    .ToList(),
                cancellationToken
            );
        }

        var bulkFeatures = BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson);
        if (targetWorkItemType is not null)
        {
            foreach (var c in cards.Where(c => c.WorkItemTypeId != targetWorkItemType.Id))
            {
                await KanbanAccessHelper.ValidateStrictTypeHierarchyForChildrenAsync(
                    dbContext,
                    boardId,
                    c.Id,
                    targetWorkItemType.Id,
                    bulkFeatures,
                    cancellationToken
                );
            }
        }

        string? resolvedParentCardKey = null;
        if (request.UpdateParentCard && request.ParentCardId.HasValue)
        {
            resolvedParentCardKey = await KanbanAccessHelper.ValidateParentAssignmentAsync(
                dbContext,
                boardId,
                distinctCardIds,
                request.ParentCardId.Value,
                cards.Select(c => targetWorkItemType?.Id ?? c.WorkItemTypeId).ToList(),
                bulkFeatures,
                cancellationToken
            );
        }

        // Validate date range per card using effective (startDate, dueDate)
        if (request.UpdateStartDate || request.UpdateDueDate)
        {
            var invalidRangeCards = cards
                .Where(c =>
                {
                    var effStart = request.UpdateStartDate ? request.StartDate : c.StartDate;
                    var effDue = request.UpdateDueDate ? request.DueDate : c.DueDate;
                    return effStart.HasValue
                        && effDue.HasValue
                        && effStart.Value.UtcDateTime.Date > effDue.Value.UtcDateTime.Date;
                })
                .ToList();

            if (invalidRangeCards.Count > 0)
            {
                var preview = string.Join(", ", invalidRangeCards.Take(3).Select(c => c.CardKey));
                var suffix =
                    invalidRangeCards.Count > 3 ? $" and {invalidRangeCards.Count - 3} more" : "";
                throw new DomainValidationException(
                    $"{preview}{suffix} would have a start date later than the due date.",
                    "Invalid date range"
                );
            }
        }

        var addLabelIds = (request.AddLabelIds ?? []).Distinct().ToList();
        var removeLabelIds = (request.RemoveLabelIds ?? [])
            .Distinct()
            .Where(id => !addLabelIds.Contains(id))
            .ToList();
        Dictionary<Guid, string> labelNameLookup = [];
        if (addLabelIds.Count > 0 || removeLabelIds.Count > 0)
        {
            var allLabelIds = addLabelIds.Concat(removeLabelIds).Distinct().ToList();
            await ValidateBoardLabelsAsync(boardId, allLabelIds, cancellationToken);
            labelNameLookup = await dbContext
                .BoardLabels.AsNoTracking()
                .Where(l => l.BoardId == boardId && allLabelIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);
        }

        var addAssigneeIds = (request.AddAssigneeIds ?? []).Distinct().ToList();
        var removeAssigneeIds = (request.RemoveAssigneeIds ?? [])
            .Distinct()
            .Where(id => !addAssigneeIds.Contains(id))
            .ToList();
        Dictionary<Guid, string> assigneeNameLookup = [];
        if (addAssigneeIds.Count > 0)
        {
            await ValidateBoardMembersAsync(boardId, addAssigneeIds, cancellationToken);
        }
        if (addAssigneeIds.Count > 0 || removeAssigneeIds.Count > 0)
        {
            var allAssigneeIds = addAssigneeIds.Concat(removeAssigneeIds).Distinct().ToList();
            assigneeNameLookup = await dbContext
                .Users.AsNoTracking()
                .Where(u => allAssigneeIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);
        }

        Guid? recurrenceTargetColumnId = null;
        CardRecurrenceSchedule normalizedRecurrenceSchedule = default;
        int normalizedRecurrenceIntervalDays = 7;
        if (request.UpdateRecurrence)
        {
            recurrenceTargetColumnId = await ValidateRequeueTargetColumnAsync(
                boardId,
                request.RecurrenceTargetColumnId,
                cancellationToken
            );
            normalizedRecurrenceSchedule = CardRecurrenceHelper.NormalizeSchedule(
                request.RecurrenceFrequency,
                request.RecurrenceIntervalDays,
                request.RecurrenceIntervalUnit,
                request.RecurrenceIntervalValue,
                request.RecurrenceDaysOfWeek,
                request.RecurrenceDayOfMonth,
                request.RecurrenceMonthlyPattern,
                request.RecurrenceMonthlyOrdinal,
                request.RecurrenceMonthlyDayType
            );
            normalizedRecurrenceIntervalDays = CardRecurrenceHelper.EstimateIntervalDays(
                request.RecurrenceFrequency,
                request.RecurrenceIntervalDays,
                request.RecurrenceIntervalUnit,
                request.RecurrenceIntervalValue,
                request.RecurrenceDaysOfWeek,
                request.RecurrenceDayOfMonth,
                request.RecurrenceMonthlyPattern,
                request.RecurrenceMonthlyOrdinal,
                request.RecurrenceMonthlyDayType
            );
        }

        var validatedCustomFields =
            new List<(
                BoardCustomField FieldDef,
                (
                    string? TextValue,
                    decimal? NumberValue,
                    DateTimeOffset? DateValue,
                    bool? BoolValue
                )? Value
            )>();
        if (hasCustomFieldChanges)
        {
            var fieldsById = await dbContext
                .BoardCustomFields.AsNoTracking()
                .Where(f => f.BoardId == boardId)
                .ToDictionaryAsync(f => f.Id, cancellationToken);

            foreach (var item in request.CustomFieldUpdates!)
            {
                if (!fieldsById.TryGetValue(item.CustomFieldId, out var fieldDef))
                {
                    throw new DomainValidationException(
                        $"Custom field '{item.CustomFieldId}' does not belong to this board.",
                        "Invalid custom field"
                    );
                }

                var normalized = CustomFieldService.ValidateAndNormalizeValue(fieldDef, item);
                validatedCustomFields.Add((fieldDef, normalized));
            }
        }

        var now = DateTimeOffset.UtcNow;
        var bulkMovedTransitions =
            new List<(Guid CardId, Guid ToColumnId, ColumnStage ToStage, bool EnteredDone)>();
        var bulkAddedLabels =
            new List<(Guid CardId, Guid LabelId, Guid ColumnId, ColumnStage Stage)>();
        var bulkParentChangedCardIds = new List<Guid>();
        var pendingAssigneeNotifications =
            new List<(Guid AssigneeId, Guid CardId, string CardKey, string Title)>();

        // Precompute tail positions for target column if moving
        Dictionary<Guid, string?> lastPositionBySwimlane = [];
        if (targetColumn is not null)
        {
            var targetSwimlanes = cards
                .Select(c => request.UpdateSwimlane ? request.TargetSwimlaneId : c.SwimlaneId)
                .Distinct()
                .ToList();

            foreach (var swimlaneId in targetSwimlanes)
            {
                var key = swimlaneId ?? Guid.Empty;
                var existingPositions = (
                    await dbContext
                        .Cards.AsNoTracking()
                        .Where(c =>
                            c.BoardId == boardId
                            && c.ColumnId == targetColumn.Id
                            && c.SwimlaneId == swimlaneId
                            && !c.IsArchived
                            && !distinctCardIds.Contains(c.Id)
                        )
                        .Select(c => c.Position)
                        .ToListAsync(cancellationToken)
                )
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .ToList();
                lastPositionBySwimlane[key] = existingPositions.LastOrDefault();
            }
        }

        foreach (var card in cards.OrderBy(c => c.Position, StringComparer.Ordinal))
        {
            var sourceColumn = card.Column;
            var changes = new List<string>();
            var structuredChanges = new List<CardActivityChangeDto>();

            void RecordChange(string? text, CardActivityChangeDto? structured)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    changes.Add(text);
                }
                if (structured is not null)
                {
                    structuredChanges.Add(structured);
                }
            }

            // 1. Scalar & hierarchy fields
            if (targetWorkItemType is not null && card.WorkItemTypeId != targetWorkItemType.Id)
            {
                var oldTypeName = card.WorkItemType?.Name;
                card.WorkItemTypeId = targetWorkItemType.Id;
                RecordChange(
                    CardActivityChangeFormatter.FormatOptionalTextChange(
                        "Type",
                        oldTypeName,
                        targetWorkItemType.Name
                    ),
                    CardActivityChangeFormatter.CreateOptionalTextChange(
                        "Type",
                        oldTypeName,
                        targetWorkItemType.Name
                    )
                );
            }

            if (request.UpdateParentCard && card.ParentCardId != request.ParentCardId)
            {
                var oldParentKey = card.ParentCard?.CardKey;
                card.ParentCardId = request.ParentCardId;
                bulkParentChangedCardIds.Add(card.Id);
                RecordChange(
                    CardActivityChangeFormatter.FormatOptionalTextChange(
                        "Parent",
                        oldParentKey,
                        resolvedParentCardKey
                    ),
                    CardActivityChangeFormatter.CreateOptionalTextChange(
                        "Parent",
                        oldParentKey,
                        resolvedParentCardKey
                    )
                );
            }

            if (request.UpdatePriority && card.Priority != request.Priority)
            {
                var oldPriority = card.Priority;
                card.Priority = request.Priority;
                RecordChange(
                    CardActivityChangeFormatter.FormatPriorityChange(oldPriority, card.Priority),
                    CardActivityChangeFormatter.CreatePriorityChange(oldPriority, card.Priority)
                );
            }

            if (request.UpdateStartDate)
            {
                var oldStart = card.StartDate;
                card.StartDate = request.StartDate;
                RecordChange(
                    CardActivityChangeFormatter.FormatDateChange(
                        "Start date",
                        oldStart,
                        card.StartDate
                    ),
                    CardActivityChangeFormatter.CreateDateChange(
                        "Start date",
                        oldStart,
                        card.StartDate
                    )
                );
            }

            var dueDateChanged = false;
            if (request.UpdateDueDate)
            {
                var oldDue = card.DueDate;
                dueDateChanged = oldDue != request.DueDate;
                card.DueDate = request.DueDate;
                RecordChange(
                    CardActivityChangeFormatter.FormatDateChange("Due date", oldDue, card.DueDate),
                    CardActivityChangeFormatter.CreateDateChange("Due date", oldDue, card.DueDate)
                );
            }

            if (request.UpdateStoryPoints && card.StoryPoints != request.StoryPoints)
            {
                var oldPoints = card.StoryPoints;
                card.StoryPoints = request.StoryPoints;
                RecordChange(
                    CardActivityChangeFormatter.FormatStoryPointsChange(
                        oldPoints,
                        card.StoryPoints
                    ),
                    CardActivityChangeFormatter.CreateStoryPointsChange(oldPoints, card.StoryPoints)
                );
            }

            if (request.UpdateCoverColor)
            {
                var oldCover = card.CoverColor;
                var newCover = NormalizeOptional(request.CoverColor);
                card.CoverColor = newCover;
                RecordChange(
                    CardActivityChangeFormatter.FormatOptionalTextChange(
                        "Cover color",
                        oldCover,
                        newCover
                    ),
                    CardActivityChangeFormatter.CreateOptionalTextChange(
                        "Cover color",
                        oldCover,
                        newCover,
                        "color"
                    )
                );
            }

            // 2. Labels & assignees
            if (addLabelIds.Count > 0 || removeLabelIds.Count > 0)
            {
                var existingLabelIds = card.Labels.Select(l => l.LabelId).ToHashSet();
                var addedLabelNames = new List<string>();
                var removedLabelNames = new List<string>();

                foreach (var labelId in addLabelIds)
                {
                    if (!existingLabelIds.Contains(labelId))
                    {
                        dbContext.CardLabels.Add(
                            new CardLabel { CardId = card.Id, LabelId = labelId }
                        );
                        existingLabelIds.Add(labelId);
                        bulkAddedLabels.Add(
                            (
                                card.Id,
                                labelId,
                                targetColumn?.Id ?? sourceColumn.Id,
                                targetColumn?.Stage ?? sourceColumn.Stage
                            )
                        );
                        if (labelNameLookup.TryGetValue(labelId, out var name))
                        {
                            addedLabelNames.Add(name);
                        }
                    }
                }

                foreach (var labelId in removeLabelIds)
                {
                    var existing = card.Labels.FirstOrDefault(l => l.LabelId == labelId);
                    if (existing is not null)
                    {
                        dbContext.CardLabels.Remove(existing);
                        removedLabelNames.Add(
                            existing.Label?.Name
                                ?? labelNameLookup.GetValueOrDefault(labelId)
                                ?? "label"
                        );
                    }
                }

                foreach (
                    var msg in CardActivityChangeFormatter.FormatAddedRemovedList(
                        "Added label",
                        "Added labels:",
                        "Removed label",
                        "Removed labels:",
                        addedLabelNames,
                        removedLabelNames
                    )
                )
                {
                    changes.Add(msg);
                }

                var labelDiff = CardActivityChangeFormatter.CreateListChange(
                    "Labels",
                    addedLabelNames,
                    removedLabelNames
                );
                if (labelDiff is not null)
                {
                    structuredChanges.Add(labelDiff);
                }
            }

            if (addAssigneeIds.Count > 0 || removeAssigneeIds.Count > 0)
            {
                var existingAssigneeIds = card.Assignees.Select(a => a.UserId).ToHashSet();
                var addedAssigneeNames = new List<string>();
                var removedAssigneeNames = new List<string>();

                foreach (var assigneeId in addAssigneeIds)
                {
                    if (!existingAssigneeIds.Contains(assigneeId))
                    {
                        dbContext.CardAssignees.Add(
                            new CardAssignee
                            {
                                CardId = card.Id,
                                UserId = assigneeId,
                                AssignedAt = now,
                            }
                        );
                        existingAssigneeIds.Add(assigneeId);
                        if (assigneeNameLookup.TryGetValue(assigneeId, out var username))
                        {
                            addedAssigneeNames.Add(username);
                        }
                        if (assigneeId != userId)
                        {
                            pendingAssigneeNotifications.Add(
                                (assigneeId, card.Id, card.CardKey, card.Title)
                            );
                        }
                    }
                }

                foreach (var assigneeId in removeAssigneeIds)
                {
                    var existing = card.Assignees.FirstOrDefault(a => a.UserId == assigneeId);
                    if (existing is not null)
                    {
                        dbContext.CardAssignees.Remove(existing);
                        removedAssigneeNames.Add(
                            existing.User?.Username
                                ?? assigneeNameLookup.GetValueOrDefault(assigneeId)
                                ?? "user"
                        );
                    }
                }

                foreach (
                    var msg in CardActivityChangeFormatter.FormatAddedRemovedList(
                        "Assigned",
                        "Assigned",
                        "Unassigned",
                        "Unassigned",
                        addedAssigneeNames,
                        removedAssigneeNames
                    )
                )
                {
                    changes.Add(msg);
                }

                var assigneeDiff = CardActivityChangeFormatter.CreateListChange(
                    "Assignees",
                    addedAssigneeNames,
                    removedAssigneeNames
                );
                if (assigneeDiff is not null)
                {
                    structuredChanges.Add(assigneeDiff);
                }
            }

            // 3. Custom fields
            if (validatedCustomFields.Count > 0)
            {
                var existingByFieldId = card.CustomFieldValues.ToDictionary(v => v.CustomFieldId);
                foreach (var (fieldDef, normalized) in validatedCustomFields)
                {
                    existingByFieldId.TryGetValue(fieldDef.Id, out var existing);
                    var oldDisplay = existing is null
                        ? null
                        : CardActivityChangeFormatter.FormatCustomFieldValue(
                            fieldDef.FieldType,
                            existing.TextValue,
                            existing.NumberValue,
                            existing.DateValue,
                            existing.BoolValue
                        );
                    var newDisplay = normalized is null
                        ? null
                        : CardActivityChangeFormatter.FormatCustomFieldValue(
                            fieldDef.FieldType,
                            normalized.Value.TextValue,
                            normalized.Value.NumberValue,
                            normalized.Value.DateValue,
                            normalized.Value.BoolValue
                        );
                    RecordChange(
                        CardActivityChangeFormatter.FormatOptionalTextChange(
                            fieldDef.Name,
                            oldDisplay,
                            newDisplay
                        ),
                        CardActivityChangeFormatter.CreateOptionalTextChange(
                            fieldDef.Name,
                            oldDisplay,
                            newDisplay
                        )
                    );

                    if (normalized is null)
                    {
                        if (existing is not null)
                        {
                            dbContext.CardCustomFieldValues.Remove(existing);
                            existingByFieldId.Remove(fieldDef.Id);
                        }
                        continue;
                    }

                    if (existing is null)
                    {
                        var entity = new CardCustomFieldValue
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            CardId = card.Id,
                            CustomFieldId = fieldDef.Id,
                            TextValue = normalized.Value.TextValue,
                            NumberValue = normalized.Value.NumberValue,
                            DateValue = normalized.Value.DateValue,
                            BoolValue = normalized.Value.BoolValue,
                        };
                        dbContext.CardCustomFieldValues.Add(entity);
                        existingByFieldId[fieldDef.Id] = entity;
                    }
                    else
                    {
                        existing.TextValue = normalized.Value.TextValue;
                        existing.NumberValue = normalized.Value.NumberValue;
                        existing.DateValue = normalized.Value.DateValue;
                        existing.BoolValue = normalized.Value.BoolValue;
                    }
                }
            }

            // 4. Recurrence fields & NextRequeueAt (applied before status move)
            var alreadyRequeuedInDone =
                sourceColumn.Stage == ColumnStage.Done
                && card.LastRequeuedAt.HasValue
                && !card.NextRequeueAt.HasValue;
            if (request.UpdateRecurrence)
            {
                var oldFreq = card.RecurrenceFrequency;
                var oldIntervalDays = card.RecurrenceIntervalDays;
                var oldUnit = card.RecurrenceIntervalUnit;
                var oldIntervalValue = card.RecurrenceIntervalValue;
                var oldDaysOfWeek = card.RecurrenceDaysOfWeek;
                var oldDayOfMonth = card.RecurrenceDayOfMonth;
                var oldMonthlyPattern = card.RecurrenceMonthlyPattern;
                var oldMonthlyOrdinal = card.RecurrenceMonthlyOrdinal;
                var oldMonthlyDayType = card.RecurrenceMonthlyDayType;
                var oldMode = card.RecurrenceMode;
                var oldImmediate = card.RecurrenceRequeueImmediately;
                var oldTargetColId = card.RecurrenceTargetColumnId;
                var oldReset = card.RecurrenceResetChecklists;

                card.RecurrenceFrequency = request.RecurrenceFrequency;
                card.RecurrenceIntervalDays = normalizedRecurrenceIntervalDays;
                card.RecurrenceIntervalUnit = normalizedRecurrenceSchedule.Unit;
                card.RecurrenceIntervalValue = normalizedRecurrenceSchedule.Interval;
                card.RecurrenceDaysOfWeek = normalizedRecurrenceSchedule.DaysOfWeekMask;
                card.RecurrenceDayOfMonth = normalizedRecurrenceSchedule.DayOfMonth;
                card.RecurrenceMonthlyPattern = normalizedRecurrenceSchedule.MonthlyPattern;
                card.RecurrenceMonthlyOrdinal = normalizedRecurrenceSchedule.MonthlyOrdinal;
                card.RecurrenceMonthlyDayType = normalizedRecurrenceSchedule.MonthlyDayType;
                card.RecurrenceMode = request.RecurrenceMode;
                card.RecurrenceRequeueImmediately = request.RecurrenceRequeueImmediately;
                card.RecurrenceTargetColumnId = recurrenceTargetColumnId;
                card.RecurrenceResetChecklists = request.RecurrenceResetChecklists;

                var recurrenceChanged =
                    oldFreq != card.RecurrenceFrequency
                    || oldIntervalDays != card.RecurrenceIntervalDays
                    || oldUnit != card.RecurrenceIntervalUnit
                    || oldIntervalValue != card.RecurrenceIntervalValue
                    || oldDaysOfWeek != card.RecurrenceDaysOfWeek
                    || oldDayOfMonth != card.RecurrenceDayOfMonth
                    || oldMonthlyPattern != card.RecurrenceMonthlyPattern
                    || oldMonthlyOrdinal != card.RecurrenceMonthlyOrdinal
                    || oldMonthlyDayType != card.RecurrenceMonthlyDayType
                    || oldMode != card.RecurrenceMode
                    || oldImmediate != card.RecurrenceRequeueImmediately
                    || oldTargetColId != card.RecurrenceTargetColumnId;

                if (
                    card.RecurrenceFrequency == CardRecurrenceFrequency.None
                    || card.RecurrenceRequeueImmediately
                )
                {
                    card.NextRequeueAt = null;
                }
                else if (
                    recurrenceChanged
                    || (!alreadyRequeuedInDone && (dueDateChanged || !card.NextRequeueAt.HasValue))
                )
                {
                    var bulkEditTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                        dbContext,
                        board,
                        cancellationToken
                    );
                    card.NextRequeueAt =
                        card.RecurrenceMode == CardRecurrenceMode.AfterCompletion
                            ? (
                                sourceColumn.Stage == ColumnStage.Done
                                    ? CardRecurrenceHelper.CalculateNextRequeueAt(
                                        card.RecurrenceFrequency,
                                        card.RecurrenceIntervalDays,
                                        card.RecurrenceIntervalUnit,
                                        card.RecurrenceIntervalValue,
                                        card.RecurrenceDaysOfWeek,
                                        card.RecurrenceDayOfMonth,
                                        card.CompletedAt ?? now,
                                        explicitAnchor: null,
                                        mode: CardRecurrenceMode.AfterCompletion,
                                        timeZone: bulkEditTimeZone,
                                        monthlyPattern: card.RecurrenceMonthlyPattern,
                                        monthlyOrdinal: card.RecurrenceMonthlyOrdinal,
                                        monthlyDayType: card.RecurrenceMonthlyDayType
                                    )
                                    : null
                            )
                            : CardRecurrenceHelper.CalculateNextRequeueAt(
                                card.RecurrenceFrequency,
                                card.RecurrenceIntervalDays,
                                card.RecurrenceIntervalUnit,
                                card.RecurrenceIntervalValue,
                                card.RecurrenceDaysOfWeek,
                                card.RecurrenceDayOfMonth,
                                now,
                                card.DueDate,
                                CardRecurrenceMode.FixedSchedule,
                                bulkEditTimeZone,
                                card.RecurrenceMonthlyPattern,
                                card.RecurrenceMonthlyOrdinal,
                                card.RecurrenceMonthlyDayType
                            );
                }

                RecordChange(
                    CardActivityChangeFormatter.FormatRecurrenceChange(
                        oldFreq,
                        oldIntervalDays,
                        oldUnit,
                        oldIntervalValue,
                        oldDaysOfWeek,
                        oldDayOfMonth,
                        oldMode,
                        oldImmediate,
                        oldTargetColId,
                        oldReset,
                        card.RecurrenceFrequency,
                        card.RecurrenceIntervalDays,
                        card.RecurrenceIntervalUnit,
                        card.RecurrenceIntervalValue,
                        card.RecurrenceDaysOfWeek,
                        card.RecurrenceDayOfMonth,
                        card.RecurrenceMode,
                        card.RecurrenceRequeueImmediately,
                        card.RecurrenceTargetColumnId,
                        card.RecurrenceResetChecklists,
                        oldMonthlyPattern,
                        oldMonthlyOrdinal,
                        oldMonthlyDayType,
                        card.RecurrenceMonthlyPattern,
                        card.RecurrenceMonthlyOrdinal,
                        card.RecurrenceMonthlyDayType
                    ),
                    CardActivityChangeFormatter.CreateRecurrenceChange(
                        oldFreq,
                        oldIntervalDays,
                        oldUnit,
                        oldIntervalValue,
                        oldDaysOfWeek,
                        oldDayOfMonth,
                        oldMode,
                        oldImmediate,
                        oldTargetColId,
                        oldReset,
                        card.RecurrenceFrequency,
                        card.RecurrenceIntervalDays,
                        card.RecurrenceIntervalUnit,
                        card.RecurrenceIntervalValue,
                        card.RecurrenceDaysOfWeek,
                        card.RecurrenceDayOfMonth,
                        card.RecurrenceMode,
                        card.RecurrenceRequeueImmediately,
                        card.RecurrenceTargetColumnId,
                        card.RecurrenceResetChecklists,
                        oldMonthlyPattern,
                        oldMonthlyOrdinal,
                        oldMonthlyDayType,
                        card.RecurrenceMonthlyPattern,
                        card.RecurrenceMonthlyOrdinal,
                        card.RecurrenceMonthlyDayType
                    )
                );
            }
            else if (
                dueDateChanged
                && card.RecurrenceFrequency != CardRecurrenceFrequency.None
                && !card.RecurrenceRequeueImmediately
                && card.RecurrenceMode == CardRecurrenceMode.FixedSchedule
                && !alreadyRequeuedInDone
            )
            {
                var bulkEditDueTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                    dbContext,
                    board,
                    cancellationToken
                );
                card.NextRequeueAt = CardRecurrenceHelper.CalculateNextRequeueAt(
                    card.RecurrenceFrequency,
                    card.RecurrenceIntervalDays,
                    card.RecurrenceIntervalUnit,
                    card.RecurrenceIntervalValue,
                    card.RecurrenceDaysOfWeek,
                    card.RecurrenceDayOfMonth,
                    now,
                    card.DueDate,
                    CardRecurrenceMode.FixedSchedule,
                    bulkEditDueTimeZone,
                    card.RecurrenceMonthlyPattern,
                    card.RecurrenceMonthlyOrdinal,
                    card.RecurrenceMonthlyDayType
                );
            }

            // 5. Column / Swimlane / Resolution
            var effectiveColumn = targetColumn ?? sourceColumn;
            var columnChanged = targetColumn is not null && sourceColumn.Id != targetColumn.Id;
            var swimlaneChanged =
                request.UpdateSwimlane && card.SwimlaneId != request.TargetSwimlaneId;

            if (columnChanged && targetColumn is not null)
            {
                var laneKey =
                    (request.UpdateSwimlane ? request.TargetSwimlaneId : card.SwimlaneId)
                    ?? Guid.Empty;
                var prevPos = lastPositionBySwimlane.GetValueOrDefault(laneKey);
                var nextPos = FractionalIndex.GenerateKeyBetween(prevPos, null);
                lastPositionBySwimlane[laneKey] = nextPos;

                card.ColumnId = targetColumn.Id;
                card.ColumnEnteredAt = now;
                card.Position = nextPos;
                card.CompletedAt =
                    targetColumn.Stage == ColumnStage.Done ? (card.CompletedAt ?? now) : null;

                var bulkEditMoveTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                    dbContext,
                    board,
                    cancellationToken
                );
                ApplyCardMoveRecurrenceState(
                    card,
                    sourceColumn.Stage,
                    targetColumn.Stage,
                    now,
                    bulkEditMoveTimeZone
                );

                var enteredDone =
                    sourceColumn.Stage != ColumnStage.Done
                    && targetColumn.Stage == ColumnStage.Done;
                bulkMovedTransitions.Add(
                    (card.Id, targetColumn.Id, targetColumn.Stage, enteredDone)
                );

                RecordChange(
                    $"Status: {sourceColumn.Title} -> {targetColumn.Title}",
                    new CardActivityChangeDto("Status", sourceColumn.Title, targetColumn.Title)
                );
            }

            if (swimlaneChanged)
            {
                card.SwimlaneId = request.TargetSwimlaneId;
                changes.Add("Swimlane updated");
            }

            if (effectiveColumn.Stage == ColumnStage.Done)
            {
                if (request.UpdateResolution)
                {
                    var oldRes = card.Resolution;
                    var newRes = NormalizeOptional(request.Resolution);
                    card.Resolution = newRes;
                    RecordChange(
                        CardActivityChangeFormatter.FormatOptionalTextChange(
                            "Resolution",
                            oldRes,
                            newRes
                        ),
                        CardActivityChangeFormatter.CreateOptionalTextChange(
                            "Resolution",
                            oldRes,
                            newRes
                        )
                    );
                }
            }
            else if (columnChanged)
            {
                card.Resolution = null;
            }

            if (changes.Count > 0 || structuredChanges.Count > 0)
            {
                var summary = CardActivityChangeFormatter.BuildSummary(changes);
                dbContext.CardActivities.Add(
                    new CardActivity
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        CardId = card.Id,
                        ActorUserId = userId,
                        EventType = columnChanged
                            ? CardActivityType.Moved
                            : CardActivityType.Updated,
                        FromColumnId = columnChanged ? sourceColumn.Id : null,
                        ToColumnId = columnChanged ? effectiveColumn.Id : null,
                        FromStage = columnChanged ? sourceColumn.Stage : null,
                        ToStage = columnChanged ? effectiveColumn.Stage : null,
                        Summary = string.IsNullOrEmpty(summary)
                            ? $"Bulk edited {card.CardKey}"
                            : $"Bulk edited: {summary}",
                        ChangesJson = CardActivityChangeFormatter.SerializeChanges(
                            structuredChanges
                        ),
                        OccurredAt = now,
                    }
                );
            }
        }

        if (bulkParentChangedCardIds.Count > 0)
        {
            var expectedParentId = request.ParentCardId;
            var staleBulkParentLinks = await dbContext
                .CardLinks.Where(l =>
                    l.BoardId == boardId
                    && bulkParentChangedCardIds.Contains(l.TargetCardId)
                    && l.LinkType == CardLinkType.ParentOf
                    && (!expectedParentId.HasValue || l.SourceCardId != expectedParentId.Value)
                )
                .ToListAsync(cancellationToken);
            if (staleBulkParentLinks.Count > 0)
            {
                dbContext.CardLinks.RemoveRange(staleBulkParentLinks);
            }
        }

        var bulkEditDoneCardIds = bulkMovedTransitions
            .Where(t => t.EnteredDone)
            .Select(t => t.CardId)
            .ToList();
        if (bulkEditDoneCardIds.Count > 0 && bulkFeatures.AutoStopTimersOnDone)
        {
            await StopRunningTimersForCardsAsync(bulkEditDoneCardIds, now, cancellationToken);
        }

        if (targetColumn is not null)
        {
            foreach (var kv in lastPositionBySwimlane)
            {
                Guid? laneId = kv.Key == Guid.Empty ? null : kv.Key;
                await KanbanAccessHelper.RebalanceContainerPositionsIfNeededAsync(
                    dbContext,
                    boardId,
                    targetColumn.Id,
                    laneId,
                    kv.Value,
                    cancellationToken
                );
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var transition in bulkMovedTransitions)
                {
                    await TriggerColumnMoveHooksAsync(
                        boardId,
                        transition.CardId,
                        userId,
                        transition.ToColumnId,
                        transition.ToStage,
                        transition.EnteredDone,
                        cancellationToken
                    );
                }

                foreach (var labelEvt in bulkAddedLabels)
                {
                    await automationRuleEngine.EvaluateAsync(
                        new AutomationTriggerContext(
                            boardId,
                            labelEvt.CardId,
                            userId,
                            AutomationTriggerType.LabelAdded,
                            labelEvt.ColumnId,
                            labelEvt.Stage,
                            LabelId: labelEvt.LabelId
                        ),
                        depth: 0,
                        cancellationToken
                    );
                }

                foreach (var note in pendingAssigneeNotifications)
                {
                    await notificationService.NotifyAsync(
                        new CreateNotificationInput(
                            note.AssigneeId,
                            NotificationType.CardAssigned,
                            $"Assigned to {note.CardKey}",
                            $"You were assigned to {note.Title}.",
                            $"/boards/{boardId}/cards/{note.CardKey}",
                            boardId,
                            note.CardId,
                            $"assign-bulk-edit:{note.CardId}:{note.AssigneeId}:{now.UtcDateTime:yyyyMMddHH}",
                            GroupKey: $"assign:{boardId}",
                            GroupContextLabel: board.Title,
                            GroupItemLabel: $"{note.CardKey} {note.Title}",
                            GroupActionUrl: $"/boards/{boardId}"
                        ),
                        cancellationToken
                    );
                }
            },
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            null,
            userId,
            includePublicShare: true,
            detail: $"Bulk edit ({distinctCardIds.Count} cards)",
            cancellationToken
        );

        return new BulkCardActionResultDto(distinctCardIds.Count, distinctCardIds);
    }

    public async Task<CardDetailDto> RequeueCardNowAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var card =
            await dbContext
                .Cards.AsSplitQuery()
                .Include(c => c.Board)
                    .ThenInclude(b => b.Columns)
                .Include(c => c.Column)
                .Include(c => c.WorkItemType)
                    .ThenInclude(t => t!.AllowedStatuses)
                .Include(c => c.Labels)
                .Include(c => c.Assignees)
                .Include(c => c.CustomFieldValues)
                .Include(c => c.Checklists)
                    .ThenInclude(cl => cl.Items)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (card.IsArchived)
        {
            throw new DomainValidationException(
                "Restore the archived card before requeuing it.",
                "Card is archived"
            );
        }

        var targetColumn =
            ResolveRequeueTargetColumn(
                card.Board.Columns,
                card.RecurrenceTargetColumnId,
                card.WorkItemType
            )
            ?? throw new DomainValidationException(
                "No non-Done target column is available on this board for requeuing.",
                "No requeue target column"
            );

        var now = DateTimeOffset.UtcNow;
        var createdCard = await RequeueCardInternalAsync(
            card,
            targetColumn,
            userId,
            now,
            resetDueFixedToNextSlot: false,
            isAutomatic: false,
            cancellationToken
        );

        return await GetCardAsync(userId, boardId, createdCard.Id, cancellationToken);
    }

    public async Task<int> ProcessDueCardRequeuesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var dueCards = await dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Board)
                .ThenInclude(b => b.Columns)
            .Include(c => c.Column)
            .Include(c => c.WorkItemType)
                .ThenInclude(t => t!.AllowedStatuses)
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
            .Include(c => c.CustomFieldValues)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Where(c =>
                !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.RecurrenceFrequency != CardRecurrenceFrequency.None
                && !c.RecurrenceRequeueImmediately
                && c.NextRequeueAt != null
                && c.NextRequeueAt <= now
            )
            .OrderBy(c => c.NextRequeueAt)
            .ToListAsync(cancellationToken);

        var ownerIds = dueCards
            .Where(c => string.IsNullOrWhiteSpace(c.Board.TimeZoneId))
            .Select(c => c.Board.OwnerId)
            .Distinct()
            .ToList();
        var ownerTimeZones =
            ownerIds.Count == 0
                ? new Dictionary<Guid, string?>()
                : await dbContext
                    .UserNotificationPreferences.AsNoTracking()
                    .Where(p => ownerIds.Contains(p.UserId))
                    .ToDictionaryAsync(p => p.UserId, p => p.TimeZoneId, cancellationToken);

        var requeuedCount = 0;
        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var card in dueCards)
                {
                    var boardTimeZone = CardRecurrenceHelper.ResolveTimeZone(
                        card.Board.TimeZoneId,
                        ownerTimeZones.GetValueOrDefault(card.Board.OwnerId)
                    );
                    if (card.Column.Stage == ColumnStage.Done)
                    {
                        var targetColumn = ResolveRequeueTargetColumn(
                            card.Board.Columns,
                            card.RecurrenceTargetColumnId,
                            card.WorkItemType
                        );

                        if (targetColumn is null)
                        {
                            card.NextRequeueAt =
                                card.RecurrenceMode == CardRecurrenceMode.FixedSchedule
                                    ? CardRecurrenceHelper.AdvanceSchedulePast(
                                        card.RecurrenceFrequency,
                                        card.RecurrenceIntervalDays,
                                        card.RecurrenceIntervalUnit,
                                        card.RecurrenceIntervalValue,
                                        card.RecurrenceDaysOfWeek,
                                        card.RecurrenceDayOfMonth,
                                        card.NextRequeueAt ?? now,
                                        now,
                                        boardTimeZone,
                                        card.RecurrenceMonthlyPattern,
                                        card.RecurrenceMonthlyOrdinal,
                                        card.RecurrenceMonthlyDayType
                                    )
                                    : null;
                            await dbContext.SaveChangesAsync(cancellationToken);
                            continue;
                        }

                        await RequeueCardInternalAsync(
                            card,
                            targetColumn,
                            card.Board.OwnerId,
                            now,
                            resetDueFixedToNextSlot: true,
                            isAutomatic: true,
                            cancellationToken,
                            boardTimeZone
                        );
                        requeuedCount++;
                    }
                    else
                    {
                        card.NextRequeueAt =
                            card.RecurrenceMode == CardRecurrenceMode.FixedSchedule
                                ? CardRecurrenceHelper.AdvanceSchedulePast(
                                    card.RecurrenceFrequency,
                                    card.RecurrenceIntervalDays,
                                    card.RecurrenceIntervalUnit,
                                    card.RecurrenceIntervalValue,
                                    card.RecurrenceDaysOfWeek,
                                    card.RecurrenceDayOfMonth,
                                    card.NextRequeueAt ?? now,
                                    now,
                                    boardTimeZone,
                                    card.RecurrenceMonthlyPattern,
                                    card.RecurrenceMonthlyOrdinal,
                                    card.RecurrenceMonthlyDayType
                                )
                                : null;
                        await dbContext.SaveChangesAsync(cancellationToken);
                    }
                }
            },
            cancellationToken
        );

        return requeuedCount;
    }

    private async Task<Card> RequeueCardInternalAsync(
        Card card,
        BoardColumn targetColumn,
        Guid actorUserId,
        DateTimeOffset now,
        bool resetDueFixedToNextSlot,
        bool isAutomatic,
        CancellationToken cancellationToken,
        TimeZoneInfo? boardTimeZoneOverride = null
    )
    {
        var boardTimeZone =
            boardTimeZoneOverride
            ?? await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                card.Board,
                cancellationToken
            );
        var sourceColumn = card.Column;
        var position = await KanbanAccessHelper.NextCardPositionInColumnAsync(
            dbContext,
            card.BoardId,
            targetColumn.Id,
            card.SwimlaneId,
            cancellationToken
        );

        var cardNumber = await KanbanAccessHelper.AllocateCardNumbersAsync(
            dbContext,
            card.BoardId,
            1,
            cancellationToken
        );
        var cardKey = $"{card.Board.KeyPrefix}-{cardNumber}";

        DateTimeOffset? newCardNextRequeueAt = null;
        if (
            card.RecurrenceFrequency != CardRecurrenceFrequency.None
            && !card.RecurrenceRequeueImmediately
            && card.RecurrenceMode == CardRecurrenceMode.FixedSchedule
        )
        {
            newCardNextRequeueAt =
                resetDueFixedToNextSlot
                || !card.NextRequeueAt.HasValue
                || card.NextRequeueAt.Value <= now
                    ? CardRecurrenceHelper.AdvanceSchedulePast(
                        card.RecurrenceFrequency,
                        card.RecurrenceIntervalDays,
                        card.RecurrenceIntervalUnit,
                        card.RecurrenceIntervalValue,
                        card.RecurrenceDaysOfWeek,
                        card.RecurrenceDayOfMonth,
                        card.NextRequeueAt ?? card.DueDate ?? now,
                        now,
                        boardTimeZone,
                        card.RecurrenceMonthlyPattern,
                        card.RecurrenceMonthlyOrdinal,
                        card.RecurrenceMonthlyDayType
                    )
                    : card.NextRequeueAt;
        }

        var requeuedDueDate =
            card.RecurrenceRequeueImmediately
            && card.RecurrenceFrequency != CardRecurrenceFrequency.None
                ? CardRecurrenceHelper.CalculateAdvanceDueDate(
                    card.RecurrenceFrequency,
                    card.RecurrenceIntervalDays,
                    card.RecurrenceIntervalUnit,
                    card.RecurrenceIntervalValue,
                    card.RecurrenceDaysOfWeek,
                    card.RecurrenceDayOfMonth,
                    now,
                    card.RecurrenceMode,
                    card.DueDate,
                    boardTimeZone,
                    card.RecurrenceMonthlyPattern,
                    card.RecurrenceMonthlyOrdinal,
                    card.RecurrenceMonthlyDayType
                )
                : CardRecurrenceHelper.CalculateRequeuedDueDate(now, boardTimeZone);

        var newCard = new Card
        {
            Id = Guid.NewGuid(),
            BoardId = card.BoardId,
            ColumnId = targetColumn.Id,
            SwimlaneId = card.SwimlaneId,
            WorkItemTypeId = card.WorkItemTypeId,
            ParentCardId = card.ParentCardId,
            CardNumber = cardNumber,
            CardKey = cardKey,
            Title = card.Title,
            DescriptionMarkdown = card.DescriptionMarkdown,
            Position = position,
            Priority = card.Priority,
            StartDate = null,
            DueDate = requeuedDueDate,
            CompletedAt = null,
            ColumnEnteredAt = now,
            StoryPoints = card.StoryPoints,
            EstimatedMinutes = card.EstimatedMinutes,
            CoverColor = card.CoverColor,
            Resolution = null,
            RecurrenceFrequency = card.RecurrenceFrequency,
            RecurrenceIntervalDays = card.RecurrenceIntervalDays,
            RecurrenceIntervalUnit = card.RecurrenceIntervalUnit,
            RecurrenceIntervalValue = card.RecurrenceIntervalValue,
            RecurrenceDaysOfWeek = card.RecurrenceDaysOfWeek,
            RecurrenceDayOfMonth = card.RecurrenceDayOfMonth,
            RecurrenceMonthlyPattern = card.RecurrenceMonthlyPattern,
            RecurrenceMonthlyOrdinal = card.RecurrenceMonthlyOrdinal,
            RecurrenceMonthlyDayType = card.RecurrenceMonthlyDayType,
            RecurrenceMode = card.RecurrenceMode,
            RecurrenceRequeueImmediately = card.RecurrenceRequeueImmediately,
            RecurrenceTargetColumnId = card.RecurrenceTargetColumnId,
            NextRequeueAt = newCardNextRequeueAt,
            LastRequeuedAt = now,
            RecurrenceResetChecklists = card.RecurrenceResetChecklists,
        };

        dbContext.Cards.Add(newCard);

        foreach (var label in card.Labels)
        {
            dbContext.CardLabels.Add(
                new CardLabel { CardId = newCard.Id, LabelId = label.LabelId }
            );
        }

        var skipAutoAssignedOnCompletion = false;
        if (card.CompletedAt.HasValue && card.Assignees.Count > 0)
        {
            var autoRuleIds = await dbContext
                .BoardAutomationRules.AsNoTracking()
                .Where(r => r.BoardId == card.BoardId)
                .Select(r => new
                {
                    r.Id,
                    r.ActionType,
                    r.ActionsJson,
                })
                .ToListAsync(cancellationToken);

            var assignActorRuleIds = autoRuleIds
                .Where(r =>
                    r.ActionType == AutomationActionType.AssignActorIfUnassigned
                    || (
                        r.ActionsJson is not null
                        && (
                            r.ActionsJson.Contains("\"actionType\":7", StringComparison.Ordinal)
                            || r.ActionsJson.Contains(
                                nameof(AutomationActionType.AssignActorIfUnassigned),
                                StringComparison.Ordinal
                            )
                        )
                    )
                )
                .Select(r => r.Id)
                .ToHashSet();

            if (assignActorRuleIds.Count > 0)
            {
                skipAutoAssignedOnCompletion = await dbContext.BoardAutomationExecutions.AnyAsync(
                    e =>
                        e.CardId == card.Id && e.Succeeded && assignActorRuleIds.Contains(e.RuleId),
                    cancellationToken
                );
            }
        }

        foreach (var assignee in card.Assignees)
        {
            if (
                skipAutoAssignedOnCompletion
                && card.CompletedAt.HasValue
                && assignee.AssignedAt >= card.CompletedAt.Value
            )
            {
                continue;
            }

            dbContext.CardAssignees.Add(
                new CardAssignee
                {
                    CardId = newCard.Id,
                    UserId = assignee.UserId,
                    AssignedAt = now,
                }
            );
        }

        foreach (var cfv in card.CustomFieldValues)
        {
            dbContext.CardCustomFieldValues.Add(
                new CardCustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    BoardId = card.BoardId,
                    CardId = newCard.Id,
                    CustomFieldId = cfv.CustomFieldId,
                    TextValue = cfv.TextValue,
                    NumberValue = cfv.NumberValue,
                    DateValue = cfv.DateValue,
                    BoolValue = cfv.BoolValue,
                }
            );
        }

        foreach (
            var checklist in card.Checklists.OrderBy(cl => cl.Position, StringComparer.Ordinal)
        )
        {
            var clonedChecklist = new CardChecklist
            {
                Id = Guid.NewGuid(),
                CardId = newCard.Id,
                Title = checklist.Title,
                Position = checklist.Position,
            };
            dbContext.CardChecklists.Add(clonedChecklist);

            foreach (var item in checklist.Items.OrderBy(i => i.Position, StringComparer.Ordinal))
            {
                dbContext.CardChecklistItems.Add(
                    new CardChecklistItem
                    {
                        Id = Guid.NewGuid(),
                        ChecklistId = clonedChecklist.Id,
                        Title = item.Title,
                        IsCompleted = card.RecurrenceResetChecklists ? false : item.IsCompleted,
                        Position = item.Position,
                        DueDate = item.DueDate,
                        AssigneeId = item.AssigneeId,
                    }
                );
            }
        }

        // Preserve completed card in Done as history, but clear NextRequeueAt so it won't spawn again.
        card.NextRequeueAt = null;
        card.LastRequeuedAt = now;

        var cadence = CardRecurrenceHelper.FormatCadenceLabel(
            card.RecurrenceFrequency,
            card.RecurrenceIntervalDays,
            card.RecurrenceIntervalUnit,
            card.RecurrenceIntervalValue,
            card.RecurrenceDaysOfWeek,
            card.RecurrenceDayOfMonth,
            card.RecurrenceMonthlyPattern,
            card.RecurrenceMonthlyOrdinal,
            card.RecurrenceMonthlyDayType
        );
        var originalSummary = isAutomatic
            ? $"Auto-requeued {card.CardKey} -> created {newCard.CardKey} in {targetColumn.Title} ({cadence})"
            : $"Requeued {card.CardKey} -> created {newCard.CardKey} in {targetColumn.Title}";

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = card.BoardId,
                CardId = card.Id,
                ActorUserId = actorUserId,
                EventType = CardActivityType.Requeued,
                FromColumnId = sourceColumn.Id,
                ToColumnId = targetColumn.Id,
                FromStage = sourceColumn.Stage,
                ToStage = targetColumn.Stage,
                Summary = originalSummary,
                OccurredAt = now,
            }
        );

        var dueDateLabel = requeuedDueDate.UtcDateTime.ToString(
            "MMM d, yyyy",
            CultureInfo.InvariantCulture
        );

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = card.BoardId,
                CardId = newCard.Id,
                ActorUserId = actorUserId,
                EventType = CardActivityType.Requeued,
                FromColumnId = sourceColumn.Id,
                ToColumnId = targetColumn.Id,
                FromStage = sourceColumn.Stage,
                ToStage = targetColumn.Stage,
                Summary =
                    $"Created {newCard.CardKey} from recurring card {card.CardKey} in {targetColumn.Title} (due {dueDateLabel})",
                OccurredAt = now,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                newCard.BoardId,
                newCard.Id,
                actorUserId,
                AutomationTriggerType.CardCreated,
                targetColumn.Id,
                targetColumn.Stage
            ),
            depth: 0,
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            newCard.BoardId,
            BoardRealtimeEvents.CardCreated,
            newCard.Id,
            actorUserId,
            includePublicShare: true,
            detail: newCard.CardKey,
            cancellationToken
        );

        return newCard;
    }

    private async Task<Guid?> ValidateRequeueTargetColumnAsync(
        Guid boardId,
        Guid? targetColumnId,
        CancellationToken cancellationToken
    )
    {
        if (!targetColumnId.HasValue)
        {
            return null;
        }

        var column =
            await dbContext
                .BoardColumns.AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == targetColumnId.Value && c.BoardId == boardId && !c.IsArchived,
                    cancellationToken
                )
            ?? throw new DomainValidationException(
                $"Requeue target column '{targetColumnId.Value}' was not found on this board.",
                "Invalid requeue column"
            );

        if (column.Stage == ColumnStage.Done)
        {
            throw new DomainValidationException(
                "Requeue target column cannot be a Done column.",
                "Invalid requeue column"
            );
        }

        return column.Id;
    }

    private static BoardColumn? ResolveRequeueTargetColumn(
        IEnumerable<BoardColumn> boardColumns,
        Guid? configuredTargetId,
        WorkItemType? workItemType
    )
    {
        var candidates = boardColumns
            .Where(c => !c.IsArchived && c.Stage != ColumnStage.Done)
            .ToList();

        if (workItemType is { AllowedStatuses.Count: > 0 })
        {
            var allowed = workItemType.AllowedStatuses.Select(s => s.StatusColumnId).ToHashSet();
            candidates = candidates.Where(c => allowed.Contains(c.Id)).ToList();
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        if (configuredTargetId.HasValue)
        {
            var explicitTarget = candidates.FirstOrDefault(c => c.Id == configuredTargetId.Value);
            if (explicitTarget is not null)
            {
                return explicitTarget;
            }
        }

        return candidates
            .OrderBy(c => c.Stage == ColumnStage.Active ? 0 : 1)
            .ThenBy(c => c.Position, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    internal static void ApplyCardMoveRecurrenceState(
        Card card,
        ColumnStage fromStage,
        ColumnStage toStage,
        DateTimeOffset now,
        TimeZoneInfo timeZone
    )
    {
        if (
            card.RecurrenceFrequency == CardRecurrenceFrequency.None
            || card.RecurrenceRequeueImmediately
        )
        {
            card.NextRequeueAt = null;
            return;
        }

        if (fromStage != ColumnStage.Done && toStage == ColumnStage.Done)
        {
            if (card.RecurrenceMode == CardRecurrenceMode.AfterCompletion)
            {
                card.NextRequeueAt = CardRecurrenceHelper.CalculateNextRequeueAt(
                    card.RecurrenceFrequency,
                    card.RecurrenceIntervalDays,
                    card.RecurrenceIntervalUnit,
                    card.RecurrenceIntervalValue,
                    card.RecurrenceDaysOfWeek,
                    card.RecurrenceDayOfMonth,
                    now,
                    explicitAnchor: null,
                    mode: CardRecurrenceMode.AfterCompletion,
                    timeZone: timeZone,
                    monthlyPattern: card.RecurrenceMonthlyPattern,
                    monthlyOrdinal: card.RecurrenceMonthlyOrdinal,
                    monthlyDayType: card.RecurrenceMonthlyDayType
                );
            }
            else if (!card.NextRequeueAt.HasValue || card.NextRequeueAt.Value <= now)
            {
                card.NextRequeueAt = CardRecurrenceHelper.AdvanceSchedulePast(
                    card.RecurrenceFrequency,
                    card.RecurrenceIntervalDays,
                    card.RecurrenceIntervalUnit,
                    card.RecurrenceIntervalValue,
                    card.RecurrenceDaysOfWeek,
                    card.RecurrenceDayOfMonth,
                    card.NextRequeueAt ?? card.DueDate ?? now,
                    now,
                    timeZone,
                    card.RecurrenceMonthlyPattern,
                    card.RecurrenceMonthlyOrdinal,
                    card.RecurrenceMonthlyDayType
                );
            }
        }
        else if (fromStage == ColumnStage.Done && toStage != ColumnStage.Done)
        {
            if (card.RecurrenceMode == CardRecurrenceMode.AfterCompletion)
            {
                card.NextRequeueAt = null;
            }
            else if (!card.NextRequeueAt.HasValue)
            {
                card.NextRequeueAt = CardRecurrenceHelper.CalculateNextRequeueAt(
                    card.RecurrenceFrequency,
                    card.RecurrenceIntervalDays,
                    card.RecurrenceIntervalUnit,
                    card.RecurrenceIntervalValue,
                    card.RecurrenceDaysOfWeek,
                    card.RecurrenceDayOfMonth,
                    now,
                    card.DueDate,
                    CardRecurrenceMode.FixedSchedule,
                    timeZone,
                    card.RecurrenceMonthlyPattern,
                    card.RecurrenceMonthlyOrdinal,
                    card.RecurrenceMonthlyDayType
                );
            }
        }
    }

    private async Task<Card> RequireCardEditorAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        return await dbContext
                .Cards.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");
    }

    private async Task<IReadOnlyList<Guid>> ValidateBoardLabelsAsync(
        Guid boardId,
        IReadOnlyList<Guid>? labelIds,
        CancellationToken cancellationToken
    )
    {
        if (labelIds is null || labelIds.Count == 0)
        {
            return [];
        }

        var distinct = labelIds.Distinct().ToList();
        var validCount = await dbContext.BoardLabels.CountAsync(
            l => l.BoardId == boardId && distinct.Contains(l.Id),
            cancellationToken
        );
        if (validCount != distinct.Count)
        {
            throw new DomainValidationException(
                "One or more labels do not belong to this board.",
                "Invalid labels"
            );
        }

        return distinct;
    }

    private async Task<IReadOnlyList<Guid>> ValidateBoardMembersAsync(
        Guid boardId,
        IReadOnlyList<Guid>? assigneeIds,
        CancellationToken cancellationToken
    )
    {
        if (assigneeIds is null || assigneeIds.Count == 0)
        {
            return [];
        }

        var distinct = assigneeIds.Distinct().ToList();
        var validCount = await dbContext.BoardMembers.CountAsync(
            m => m.BoardId == boardId && distinct.Contains(m.UserId),
            cancellationToken
        );
        if (validCount != distinct.Count)
        {
            throw new DomainValidationException(
                "Assignees must be members of this board.",
                "Invalid assignees"
            );
        }

        return distinct;
    }

    private IQueryable<Card> LoadCardSummaryQuery(bool asNoTracking) =>
        KanbanAccessHelper.LoadCardSummaryQuery(dbContext, asNoTracking);

    private IQueryable<Card> LoadCardDetailQuery(bool asNoTracking) =>
        KanbanAccessHelper.LoadCardDetailQuery(dbContext, asNoTracking);

    private static CardDetailDto MapCardDetail(
        Card card,
        IReadOnlySet<Guid>? accessibleBoardIds = null
    ) => KanbanAccessHelper.MapCardDetail(card, accessibleBoardIds);

    private static CardChecklistDto MapChecklist(CardChecklist checklist) =>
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

    private static CardChecklistItemDto MapChecklistItem(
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

    private async Task TriggerColumnMoveHooksAsync(
        Guid boardId,
        Guid cardId,
        Guid userId,
        Guid toColumnId,
        ColumnStage toStage,
        bool enteredDone,
        CancellationToken cancellationToken
    )
    {
        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                boardId,
                cardId,
                userId,
                AutomationTriggerType.CardMovedToColumn,
                toColumnId,
                toStage
            ),
            depth: 0,
            cancellationToken
        );

        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                boardId,
                cardId,
                userId,
                AutomationTriggerType.CardMovedToStage,
                toColumnId,
                toStage
            ),
            depth: 0,
            cancellationToken
        );

        if (enteredDone)
        {
            await recurringCardService.TriggerOnCardCompletedAsync(
                boardId,
                cardId,
                userId,
                cancellationToken
            );
            await TryTriggerImmediateRequeueOnCompletedAsync(
                boardId,
                cardId,
                userId,
                cancellationToken
            );
            await NotifyUnblockedDependentsAsync(userId, [cardId], cancellationToken);
            await CheckParentAllChildrenCompletedAsync(boardId, cardId, userId, cancellationToken);
        }
    }

    internal async Task HandleAutomationEnteredDoneAsync(
        Guid boardId,
        Guid cardId,
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var boardFeaturesJson = await dbContext
            .Boards.AsNoTracking()
            .Where(b => b.Id == boardId)
            .Select(b => b.FeatureSettingsJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (BoardFeatureSettingsSerializer.Deserialize(boardFeaturesJson).AutoStopTimersOnDone)
        {
            await StopRunningTimersForCardsAsync(
                [cardId],
                DateTimeOffset.UtcNow,
                cancellationToken
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await recurringCardService.TriggerOnCardCompletedAsync(
            boardId,
            cardId,
            userId,
            cancellationToken
        );
        await TryTriggerImmediateRequeueOnCompletedAsync(
            boardId,
            cardId,
            userId,
            cancellationToken
        );
        await NotifyUnblockedDependentsAsync(userId, [cardId], cancellationToken);
        await CheckParentAllChildrenCompletedAsync(boardId, cardId, userId, cancellationToken);
    }

    private async Task StopRunningTimersForCardsAsync(
        IReadOnlyCollection<Guid> cardIds,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        if (cardIds.Count == 0)
        {
            return;
        }

        var runningEntries = await dbContext
            .CardTimeEntries.Where(t => cardIds.Contains(t.CardId) && t.EndedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var entry in runningEntries)
        {
            entry.EndedAt = now;
            entry.DurationSeconds = Math.Max(
                0,
                (int)Math.Round((now - entry.StartedAt).TotalSeconds)
            );
        }
    }

    private async Task NotifyUnblockedDependentsAsync(
        Guid actorUserId,
        IReadOnlyCollection<Guid> resolvedBlockerIds,
        CancellationToken cancellationToken
    )
    {
        if (resolvedBlockerIds.Count == 0)
        {
            return;
        }

        var dependentCardIds = await dbContext
            .CardLinks.AsNoTracking()
            .Where(l =>
                resolvedBlockerIds.Contains(l.SourceCardId) && l.LinkType == CardLinkType.Blocks
            )
            .Select(l => l.TargetCardId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (dependentCardIds.Count == 0)
        {
            return;
        }

        var dependents = await dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Include(c => c.Assignees)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .Where(c =>
                dependentCardIds.Contains(c.Id)
                && !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
            )
            .ToListAsync(cancellationToken);

        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var dependent in dependents)
        {
            var hasActiveBlocker = dependent.IncomingLinks.Any(l =>
                l.LinkType == CardLinkType.Blocks
                && l.SourceCard is not null
                && !l.SourceCard.IsArchived
                && l.SourceCard.Column is not null
                && !l.SourceCard.Column.IsArchived
                && l.SourceCard.Column.Stage != ColumnStage.Done
            );
            if (hasActiveBlocker)
            {
                continue;
            }

            var recipientIds = dependent
                .Assignees.Select(a => a.UserId)
                .Where(uid => uid != actorUserId)
                .Distinct()
                .ToList();
            if (recipientIds.Count == 0 && dependent.Board.OwnerId != actorUserId)
            {
                recipientIds.Add(dependent.Board.OwnerId);
            }

            foreach (var recipientId in recipientIds)
            {
                await notificationService.NotifyAsync(
                    new CreateNotificationInput(
                        recipientId,
                        NotificationType.CardUnblocked,
                        $"{dependent.CardKey} unblocked",
                        $"{dependent.CardKey}: {dependent.Title} is now unblocked.",
                        $"/boards/{dependent.BoardId}/cards/{dependent.CardKey}",
                        dependent.BoardId,
                        dependent.Id,
                        $"unblocked:{dependent.Id}:{recipientId}:{stamp}",
                        GroupKey: $"unblocked:{dependent.BoardId}",
                        GroupContextLabel: dependent.Board.Title,
                        GroupItemLabel: $"{dependent.CardKey} {dependent.Title}",
                        GroupActionUrl: $"/boards/{dependent.BoardId}"
                    ),
                    cancellationToken
                );
            }

            await automationRuleEngine.EvaluateAsync(
                new AutomationTriggerContext(
                    dependent.BoardId,
                    dependent.Id,
                    actorUserId,
                    AutomationTriggerType.CardUnblocked,
                    dependent.ColumnId,
                    dependent.Column.Stage
                ),
                depth: 0,
                cancellationToken
            );

            await boardWebhookService.DispatchBoardEventAsync(
                dependent.BoardId,
                "CardUnblocked",
                $"{dependent.CardKey} is now unblocked: {dependent.Title}",
                new
                {
                    cardId = dependent.Id,
                    cardKey = dependent.CardKey,
                    title = dependent.Title,
                },
                cancellationToken
            );
        }
    }

    private async Task CheckParentAllChildrenCompletedAsync(
        Guid boardId,
        Guid completedCardId,
        Guid actorUserId,
        CancellationToken cancellationToken
    )
    {
        var parentCardId = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.Id == completedCardId && c.BoardId == boardId)
            .Select(c => c.ParentCardId)
            .FirstOrDefaultAsync(cancellationToken);

        if (!parentCardId.HasValue)
        {
            return;
        }

        var parent = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Column)
            .FirstOrDefaultAsync(
                c =>
                    c.Id == parentCardId.Value
                    && c.BoardId == boardId
                    && !c.IsArchived
                    && !c.Column.IsArchived
                    && c.Column.Stage != ColumnStage.Done,
                cancellationToken
            );

        if (parent is null)
        {
            return;
        }

        var childStages = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && c.ParentCardId == parent.Id && !c.IsArchived)
            .Select(c => c.Column.Stage)
            .ToListAsync(cancellationToken);

        if (childStages.Count == 0 || childStages.Any(stage => stage != ColumnStage.Done))
        {
            return;
        }

        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                boardId,
                parent.Id,
                actorUserId,
                AutomationTriggerType.AllChildCardsCompleted,
                parent.ColumnId,
                parent.Column.Stage
            ),
            depth: 0,
            cancellationToken
        );
    }

    private async Task TryTriggerImmediateRequeueOnCompletedAsync(
        Guid boardId,
        Guid cardId,
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        var card = await dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Board)
                .ThenInclude(b => b.Columns)
            .Include(c => c.Column)
            .Include(c => c.WorkItemType)
                .ThenInclude(t => t!.AllowedStatuses)
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
            .Include(c => c.CustomFieldValues)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken);

        if (
            card is null
            || card.IsArchived
            || card.Board.IsArchived
            || card.Column.IsArchived
            || card.Column.Stage != ColumnStage.Done
            || card.RecurrenceFrequency == CardRecurrenceFrequency.None
            || !card.RecurrenceRequeueImmediately
        )
        {
            return;
        }

        var alreadySpawnedSuccessor = await dbContext.CardActivities.AnyAsync(
            a =>
                a.CardId == card.Id
                && a.EventType == CardActivityType.Requeued
                && !a.Summary.StartsWith("Created "),
            cancellationToken
        );
        if (alreadySpawnedSuccessor)
        {
            return;
        }

        var targetColumn = ResolveRequeueTargetColumn(
            card.Board.Columns,
            card.RecurrenceTargetColumnId,
            card.WorkItemType
        );
        if (targetColumn is null)
        {
            return;
        }

        await RequeueCardInternalAsync(
            card,
            targetColumn,
            userId,
            DateTimeOffset.UtcNow,
            resetDueFixedToNextSlot: false,
            isAutomatic: true,
            cancellationToken
        );
    }

    private void AddClosingComment(
        Guid boardId,
        Card card,
        Guid actorUserId,
        string commentMarkdown,
        DateTimeOffset now
    )
    {
        var trimmed = commentMarkdown.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        dbContext.CardComments.Add(
            new CardComment
            {
                Id = Guid.NewGuid(),
                CardId = card.Id,
                AuthorId = actorUserId,
                BodyMarkdown = trimmed,
                IsEdited = false,
            }
        );
        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = card.Id,
                ActorUserId = actorUserId,
                EventType = CardActivityType.Commented,
                Summary = $"Commented on {card.CardKey}",
                OccurredAt = now,
            }
        );
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
