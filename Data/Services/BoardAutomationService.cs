using System.Globalization;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace App.Data.Services;

public sealed class BoardAutomationService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    INotificationService notificationService,
    IBoardWebhookService boardWebhookService,
    IServiceProvider serviceProvider
) : IBoardAutomationService, IAutomationRuleEngine
{
    private const int MaxCascadeDepth = 3;

    private static readonly JsonSerializerOptions RuleJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly record struct AutomationActionResult(
        bool Applied,
        (
            Guid FromColumnId,
            ColumnStage FromStage,
            Guid ToColumnId,
            ColumnStage ToStage
        )? MovedTarget = null
    );

    public async Task<IReadOnlyList<BoardAutomationRuleDto>> ListRulesAsync(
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

        var rules = await dbContext
            .BoardAutomationRules.AsNoTracking()
            .Where(r => r.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return rules.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(MapDto).ToList();
    }

    public async Task<BoardAutomationRuleDto> CreateRuleAsync(
        Guid userId,
        Guid boardId,
        CreateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var name = ValidateName(request.Name);
        var normalizedConditions = NormalizeConditions(request.Conditions);
        var normalizedActions = NormalizeActions(request);

        await ValidateRuleParametersAsync(
            boardId,
            request.TriggerType,
            request.TriggerColumnId,
            request.TriggerStage,
            request.TriggerStaleHours,
            request.TriggerLabelId,
            request.ActionType,
            request.ActionColumnId,
            request.ActionLabelId,
            request.ActionUserId,
            request.ActionPriority,
            request.ActionMessage,
            normalizedActions,
            cancellationToken
        );

        var entity = new BoardAutomationRule
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = name,
            IsEnabled = request.IsEnabled,
            TriggerType = request.TriggerType,
            TriggerColumnId = request.TriggerType
                is AutomationTriggerType.CardMovedToColumn
                    or AutomationTriggerType.CardStaleInColumn
                ? request.TriggerColumnId
                : null,
            TriggerStage =
                request.TriggerType == AutomationTriggerType.CardMovedToStage
                    ? request.TriggerStage
                    : null,
            TriggerStaleHours =
                request.TriggerType == AutomationTriggerType.CardStaleInColumn
                    ? request.TriggerStaleHours
                    : null,
            TriggerLabelId =
                request.TriggerType == AutomationTriggerType.LabelAdded
                    ? request.TriggerLabelId
                    : null,
            ConditionsJson = SerializeConditions(normalizedConditions),
            ActionsJson = SerializeActions(normalizedActions),
            ActionType = request.ActionType,
            ActionColumnId =
                request.ActionType == AutomationActionType.MoveToColumn
                    ? request.ActionColumnId
                    : null,
            ActionLabelId = request.ActionType
                is AutomationActionType.AddLabel
                    or AutomationActionType.RemoveLabel
                ? request.ActionLabelId
                : null,
            ActionUserId =
                request.ActionType == AutomationActionType.AssignMember
                    ? request.ActionUserId
                    : null,
            ActionPriority =
                request.ActionType == AutomationActionType.SetPriority
                    ? request.ActionPriority
                    : null,
            ActionMessage = request.ActionType
                is AutomationActionType.SendNotification
                    or AutomationActionType.AddComment
                ? request.ActionMessage?.Trim()
                : null,
        };

        dbContext.BoardAutomationRules.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity);
    }

    public async Task<BoardAutomationRuleDto> UpdateRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        UpdateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.BoardAutomationRules.FirstOrDefaultAsync(
                r => r.Id == ruleId && r.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Automation rule '{ruleId}' was not found.");

        var name = ValidateName(request.Name);
        var normalizedConditions = NormalizeConditions(request.Conditions);
        var normalizedActions = NormalizeActions(request);

        await ValidateRuleParametersAsync(
            boardId,
            request.TriggerType,
            request.TriggerColumnId,
            request.TriggerStage,
            request.TriggerStaleHours,
            request.TriggerLabelId,
            request.ActionType,
            request.ActionColumnId,
            request.ActionLabelId,
            request.ActionUserId,
            request.ActionPriority,
            request.ActionMessage,
            normalizedActions,
            cancellationToken
        );

        entity.Name = name;
        entity.IsEnabled = request.IsEnabled;
        entity.TriggerType = request.TriggerType;
        entity.TriggerColumnId = request.TriggerType
            is AutomationTriggerType.CardMovedToColumn
                or AutomationTriggerType.CardStaleInColumn
            ? request.TriggerColumnId
            : null;
        entity.TriggerStage =
            request.TriggerType == AutomationTriggerType.CardMovedToStage
                ? request.TriggerStage
                : null;
        entity.TriggerStaleHours =
            request.TriggerType == AutomationTriggerType.CardStaleInColumn
                ? request.TriggerStaleHours
                : null;
        entity.TriggerLabelId =
            request.TriggerType == AutomationTriggerType.LabelAdded ? request.TriggerLabelId : null;
        entity.ConditionsJson = SerializeConditions(normalizedConditions);
        entity.ActionsJson = SerializeActions(normalizedActions);
        entity.ActionType = request.ActionType;
        entity.ActionColumnId =
            request.ActionType == AutomationActionType.MoveToColumn ? request.ActionColumnId : null;
        entity.ActionLabelId = request.ActionType
            is AutomationActionType.AddLabel
                or AutomationActionType.RemoveLabel
            ? request.ActionLabelId
            : null;
        entity.ActionUserId =
            request.ActionType == AutomationActionType.AssignMember ? request.ActionUserId : null;
        entity.ActionPriority =
            request.ActionType == AutomationActionType.SetPriority ? request.ActionPriority : null;
        entity.ActionMessage = request.ActionType
            is AutomationActionType.SendNotification
                or AutomationActionType.AddComment
            ? request.ActionMessage?.Trim()
            : null;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity);
    }

    public async Task DeleteRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.BoardAutomationRules.FirstOrDefaultAsync(
                r => r.Id == ruleId && r.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Automation rule '{ruleId}' was not found.");

        dbContext.BoardAutomationRules.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BoardAutomationExecutionDto>> ListExecutionsAsync(
        Guid userId,
        Guid boardId,
        int limit = 50,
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

        var clamped = Math.Clamp(limit, 1, 200);
        var items = await dbContext
            .BoardAutomationExecutions.AsNoTracking()
            .Include(x => x.Rule)
            .Include(x => x.Card)
            .Where(x => x.BoardId == boardId)
            .OrderByDescending(x => x.ExecutedAt)
            .Take(clamped)
            .ToListAsync(cancellationToken);

        return items
            .Select(x => new BoardAutomationExecutionDto(
                x.Id,
                x.BoardId,
                x.RuleId,
                x.Rule?.Name ?? "Rule",
                x.CardId,
                x.Card?.CardKey,
                x.TriggerType,
                x.Summary,
                x.Succeeded,
                x.ErrorMessage,
                x.ExecutedAt
            ))
            .ToList();
    }

    public async Task EvaluateAsync(
        AutomationTriggerContext context,
        int depth = 0,
        CancellationToken cancellationToken = default
    )
    {
        if (depth >= MaxCascadeDepth)
        {
            return;
        }

        var candidateRules = await dbContext
            .BoardAutomationRules.Where(r =>
                r.BoardId == context.BoardId && r.IsEnabled && r.TriggerType == context.TriggerType
            )
            .ToListAsync(cancellationToken);

        var matchingRules = candidateRules
            .Where(r => DoesRuleMatch(r, context))
            .OrderBy(r => r.CreatedAt)
            .ToList();
        if (matchingRules.Count == 0)
        {
            return;
        }

        var visited = context.VisitedRuleIds ?? [];

        var card = await dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Include(c => c.WorkItemType)
                .ThenInclude(t => t!.AllowedStatuses)
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
            .Include(c => c.TimeEntries)
            .Include(c => c.CustomFieldValues)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .FirstOrDefaultAsync(
                c => c.Id == context.CardId && c.BoardId == context.BoardId,
                cancellationToken
            );
        if (card is null || card.IsArchived)
        {
            return;
        }

        foreach (var rule in matchingRules)
        {
            if (card.IsArchived || !visited.Add(rule.Id))
            {
                continue;
            }

            var conditions = DeserializeConditions(rule.ConditionsJson);
            if (!MatchesAllConditions(card, conditions))
            {
                continue;
            }

            var now = DateTimeOffset.UtcNow;
            var actionSpecs = GetEffectiveActionSpecs(rule);
            AutomationActionResult combinedResult = new(false);

            try
            {
                var appliedAny = false;
                (
                    Guid FromColumnId,
                    ColumnStage FromStage,
                    Guid ToColumnId,
                    ColumnStage ToStage
                )? movedTarget = null;

                foreach (var spec in actionSpecs)
                {
                    var stepResult = await ApplyActionSpecAsync(
                        rule,
                        spec,
                        card,
                        context.ActorUserId,
                        now,
                        cancellationToken
                    );
                    if (stepResult.Applied)
                    {
                        appliedAny = true;
                        if (stepResult.MovedTarget is not null)
                        {
                            movedTarget = stepResult.MovedTarget;
                        }
                    }
                }

                combinedResult = new AutomationActionResult(appliedAny, movedTarget);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                dbContext.BoardAutomationExecutions.Add(
                    new BoardAutomationExecution
                    {
                        Id = Guid.NewGuid(),
                        BoardId = context.BoardId,
                        RuleId = rule.Id,
                        CardId = card.Id,
                        TriggerType = context.TriggerType.ToString(),
                        Summary = $"Automation '{rule.Name}' failed on {card.CardKey}",
                        Succeeded = false,
                        ErrorMessage = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message,
                        ExecutedAt = now,
                    }
                );
                await dbContext.SaveChangesAsync(cancellationToken);
                continue;
            }

            if (!combinedResult.Applied)
            {
                continue;
            }

            var moved = combinedResult.MovedTarget;
            rule.ExecutionCount++;
            rule.LastTriggeredAt = now;

            var summary = $"Automation '{rule.Name}' applied ({rule.Id})";
            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = context.BoardId,
                    CardId = card.Id,
                    ActorUserId = context.ActorUserId,
                    EventType = CardActivityType.AutomationApplied,
                    FromColumnId = moved is not null ? moved.Value.FromColumnId : null,
                    ToColumnId = moved is not null ? moved.Value.ToColumnId : null,
                    FromStage = moved is not null ? moved.Value.FromStage : null,
                    ToStage = moved is not null ? moved.Value.ToStage : null,
                    Summary = summary,
                    OccurredAt = now,
                }
            );

            dbContext.BoardAutomationExecutions.Add(
                new BoardAutomationExecution
                {
                    Id = Guid.NewGuid(),
                    BoardId = context.BoardId,
                    RuleId = rule.Id,
                    CardId = card.Id,
                    TriggerType = context.TriggerType.ToString(),
                    Summary = $"Rule '{rule.Name}' ran on {card.CardKey}",
                    Succeeded = true,
                    ExecutedAt = now,
                }
            );

            await dbContext.SaveChangesAsync(cancellationToken);

            if (moved is { FromStage: not ColumnStage.Done, ToStage: ColumnStage.Done })
            {
                var cardService = serviceProvider.GetService<CardService>();
                if (cardService is not null)
                {
                    await cardService.HandleAutomationEnteredDoneAsync(
                        context.BoardId,
                        card.Id,
                        context.ActorUserId,
                        cancellationToken
                    );
                }
            }

            var archivedByRule = actionSpecs.Any(s =>
                s.ActionType == AutomationActionType.ArchiveCard
            );
            var eventType =
                archivedByRule ? BoardRealtimeEvents.CardArchived
                : moved is not null ? BoardRealtimeEvents.CardMoved
                : BoardRealtimeEvents.CardUpdated;

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                context.BoardId,
                eventType,
                card.Id,
                context.ActorUserId,
                includePublicShare: true,
                detail: $"Automation: {rule.Name}",
                cancellationToken
            );

            await boardWebhookService.DispatchBoardEventAsync(
                context.BoardId,
                "AutomationApplied",
                $"Automation '{rule.Name}' applied to {card.CardKey}",
                new
                {
                    ruleId = rule.Id,
                    ruleName = rule.Name,
                    cardId = card.Id,
                    cardKey = card.CardKey,
                },
                cancellationToken
            );

            if (moved is not null && depth + 1 < MaxCascadeDepth)
            {
                await EvaluateAsync(
                    new AutomationTriggerContext(
                        context.BoardId,
                        card.Id,
                        context.ActorUserId,
                        AutomationTriggerType.CardMovedToColumn,
                        moved.Value.ToColumnId,
                        moved.Value.ToStage,
                        visited
                    ),
                    depth + 1,
                    cancellationToken
                );

                await EvaluateAsync(
                    new AutomationTriggerContext(
                        context.BoardId,
                        card.Id,
                        context.ActorUserId,
                        AutomationTriggerType.CardMovedToStage,
                        moved.Value.ToColumnId,
                        moved.Value.ToStage,
                        visited
                    ),
                    depth + 1,
                    cancellationToken
                );
            }
        }
    }

    public async Task<int> ProcessDueApproachingAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var dueRules = await dbContext
            .BoardAutomationRules.AsNoTracking()
            .Where(r => r.IsEnabled && r.TriggerType == AutomationTriggerType.DueDateApproaching)
            .ToListAsync(cancellationToken);

        if (dueRules.Count == 0)
        {
            return 0;
        }

        var boardIds = dueRules.Select(r => r.BoardId).Distinct().ToList();
        var horizon = now.AddHours(24);
        var windowCutoff = now.AddHours(-24);

        var cards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Where(c =>
                boardIds.Contains(c.BoardId)
                && !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
                && c.DueDate.HasValue
                && c.DueDate.Value <= horizon
            )
            .ToListAsync(cancellationToken);

        var triggeredCount = 0;
        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var card in cards)
                {
                    var rulesForBoard = dueRules.Where(r => r.BoardId == card.BoardId).ToList();
                    var unvisited = new HashSet<Guid>();
                    var hasEligible = false;

                    foreach (var rule in rulesForBoard)
                    {
                        var marker = $"({rule.Id})";
                        var alreadyRanRecently = await dbContext
                            .CardActivities.AsNoTracking()
                            .AnyAsync(
                                a =>
                                    a.CardId == card.Id
                                    && a.EventType == CardActivityType.AutomationApplied
                                    && a.OccurredAt >= windowCutoff
                                    && a.Summary.Contains(marker),
                                cancellationToken
                            );

                        if (!alreadyRanRecently)
                        {
                            hasEligible = true;
                        }
                        else
                        {
                            unvisited.Add(rule.Id);
                        }
                    }

                    if (!hasEligible)
                    {
                        continue;
                    }

                    await EvaluateAsync(
                        new AutomationTriggerContext(
                            card.BoardId,
                            card.Id,
                            card.Board.OwnerId,
                            AutomationTriggerType.DueDateApproaching,
                            card.ColumnId,
                            card.Column.Stage,
                            unvisited
                        ),
                        depth: 0,
                        cancellationToken
                    );
                    triggeredCount++;
                }
            },
            cancellationToken
        );

        return triggeredCount;
    }

    public async Task<int> ProcessStaleAndOverdueAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var scheduledRules = await dbContext
            .BoardAutomationRules.AsNoTracking()
            .Where(r =>
                r.IsEnabled
                && (
                    r.TriggerType == AutomationTriggerType.CardStaleInColumn
                    || r.TriggerType == AutomationTriggerType.CardOverdue
                )
            )
            .ToListAsync(cancellationToken);

        if (scheduledRules.Count == 0)
        {
            return 0;
        }

        var boardIds = scheduledRules.Select(r => r.BoardId).Distinct().ToList();
        var windowCutoff = now.AddHours(-24);

        var openCards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Board)
            .Include(c => c.Column)
            .Where(c =>
                boardIds.Contains(c.BoardId)
                && !c.IsArchived
                && !c.Board.IsArchived
                && !c.Column.IsArchived
                && c.Column.Stage != ColumnStage.Done
            )
            .ToListAsync(cancellationToken);

        var recentExecutions = await dbContext
            .BoardAutomationExecutions.AsNoTracking()
            .Where(e =>
                boardIds.Contains(e.BoardId) && e.CardId.HasValue && e.ExecutedAt >= windowCutoff
            )
            .Select(e => new { e.RuleId, CardId = e.CardId!.Value })
            .ToListAsync(cancellationToken);

        var dedupSet = recentExecutions.Select(e => (e.RuleId, e.CardId)).ToHashSet();
        var triggeredCount = 0;

        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var card in openCards)
                {
                    var boardRules = scheduledRules.Where(r => r.BoardId == card.BoardId).ToList();

                    // Check CardStaleInColumn rules
                    var staleSkip = new HashSet<Guid>();
                    var hasStale = false;
                    foreach (
                        var rule in boardRules.Where(r =>
                            r.TriggerType == AutomationTriggerType.CardStaleInColumn
                        )
                    )
                    {
                        var staleHours = rule.TriggerStaleHours ?? 24;
                        var columnMatch =
                            !rule.TriggerColumnId.HasValue
                            || rule.TriggerColumnId.Value == card.ColumnId;
                        var isStale = card.ColumnEnteredAt.AddHours(staleHours) <= now;
                        if (columnMatch && isStale && !dedupSet.Contains((rule.Id, card.Id)))
                        {
                            hasStale = true;
                        }
                        else
                        {
                            staleSkip.Add(rule.Id);
                        }
                    }

                    if (hasStale)
                    {
                        await EvaluateAsync(
                            new AutomationTriggerContext(
                                card.BoardId,
                                card.Id,
                                card.Board.OwnerId,
                                AutomationTriggerType.CardStaleInColumn,
                                card.ColumnId,
                                card.Column.Stage,
                                staleSkip
                            ),
                            depth: 0,
                            cancellationToken
                        );
                        triggeredCount++;
                    }

                    // Check CardOverdue rules
                    var overdueSkip = new HashSet<Guid>();
                    var hasOverdue = false;
                    var isOverdue = card.DueDate.HasValue && card.DueDate.Value < now;
                    foreach (
                        var rule in boardRules.Where(r =>
                            r.TriggerType == AutomationTriggerType.CardOverdue
                        )
                    )
                    {
                        if (isOverdue && !dedupSet.Contains((rule.Id, card.Id)))
                        {
                            hasOverdue = true;
                        }
                        else
                        {
                            overdueSkip.Add(rule.Id);
                        }
                    }

                    if (hasOverdue)
                    {
                        await EvaluateAsync(
                            new AutomationTriggerContext(
                                card.BoardId,
                                card.Id,
                                card.Board.OwnerId,
                                AutomationTriggerType.CardOverdue,
                                card.ColumnId,
                                card.Column.Stage,
                                overdueSkip
                            ),
                            depth: 0,
                            cancellationToken
                        );
                        triggeredCount++;
                    }
                }
            },
            cancellationToken
        );

        return triggeredCount;
    }

    private async Task<AutomationActionResult> ApplyActionSpecAsync(
        BoardAutomationRule rule,
        AutomationActionSpecDto spec,
        Card card,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        switch (spec.ActionType)
        {
            case AutomationActionType.MoveToColumn:
            {
                if (spec.ActionColumnId is not Guid targetColId || card.ColumnId == targetColId)
                {
                    return new AutomationActionResult(true);
                }

                var targetColumn = await dbContext.BoardColumns.FirstOrDefaultAsync(
                    c => c.Id == targetColId && c.BoardId == rule.BoardId && !c.IsArchived,
                    cancellationToken
                );
                if (targetColumn is null)
                {
                    return new AutomationActionResult(false);
                }

                if (
                    card.WorkItemType is { AllowedStatuses.Count: > 0 } workType
                    && !workType.AllowedStatuses.Any(s => s.StatusColumnId == targetColumn.Id)
                )
                {
                    return new AutomationActionResult(false);
                }

                if (
                    !card.IsArchived
                    && targetColumn.EnforceWipLimit
                    && targetColumn.WipLimit.HasValue
                )
                {
                    var activeInTarget = await dbContext.Cards.CountAsync(
                        c =>
                            c.BoardId == rule.BoardId
                            && c.ColumnId == targetColumn.Id
                            && !c.IsArchived,
                        cancellationToken
                    );
                    if (activeInTarget >= targetColumn.WipLimit.Value)
                    {
                        return new AutomationActionResult(false);
                    }
                }

                var fromColId = card.ColumnId;
                var fromStage = card.Column.Stage;
                card.ColumnId = targetColumn.Id;
                card.Column = targetColumn;
                card.ColumnEnteredAt = now;
                card.Position = await KanbanAccessHelper.NextCardPositionInColumnAsync(
                    dbContext,
                    rule.BoardId,
                    targetColumn.Id,
                    card.SwimlaneId,
                    cancellationToken
                );
                if (targetColumn.Stage == ColumnStage.Done)
                {
                    card.CompletedAt ??= now;
                }
                else
                {
                    card.CompletedAt = null;
                    card.Resolution = null;
                }

                var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                    dbContext,
                    card.Board,
                    cancellationToken
                );
                CardService.ApplyCardMoveRecurrenceState(
                    card,
                    fromStage,
                    targetColumn.Stage,
                    now,
                    boardTimeZone
                );

                return new AutomationActionResult(
                    true,
                    (fromColId, fromStage, targetColumn.Id, targetColumn.Stage)
                );
            }

            case AutomationActionType.AddLabel:
            {
                if (spec.ActionLabelId is not Guid labelId)
                {
                    return new AutomationActionResult(true);
                }

                if (card.Labels.Any(l => l.LabelId == labelId))
                {
                    return new AutomationActionResult(true);
                }

                var labelExists = await dbContext
                    .BoardLabels.AsNoTracking()
                    .AnyAsync(l => l.Id == labelId && l.BoardId == rule.BoardId, cancellationToken);
                if (!labelExists)
                {
                    return new AutomationActionResult(true);
                }

                var newLabel = new CardLabel { CardId = card.Id, LabelId = labelId };
                card.Labels.Add(newLabel);
                dbContext.CardLabels.Add(newLabel);
                return new AutomationActionResult(true);
            }

            case AutomationActionType.RemoveLabel:
            {
                if (spec.ActionLabelId is not Guid labelId)
                {
                    return new AutomationActionResult(true);
                }

                var existing = card.Labels.FirstOrDefault(l => l.LabelId == labelId);
                if (existing is not null)
                {
                    card.Labels.Remove(existing);
                    dbContext.CardLabels.Remove(existing);
                }
                return new AutomationActionResult(true);
            }

            case AutomationActionType.AssignMember:
            {
                if (spec.ActionUserId is not Guid memberUserId)
                {
                    return new AutomationActionResult(true);
                }

                if (card.Assignees.Any(a => a.UserId == memberUserId))
                {
                    return new AutomationActionResult(true);
                }

                var memberExists = await dbContext
                    .BoardMembers.AsNoTracking()
                    .AnyAsync(
                        m => m.BoardId == rule.BoardId && m.UserId == memberUserId,
                        cancellationToken
                    );
                if (!memberExists)
                {
                    return new AutomationActionResult(true);
                }

                var newAssignee = new CardAssignee { CardId = card.Id, UserId = memberUserId };
                card.Assignees.Add(newAssignee);
                dbContext.CardAssignees.Add(newAssignee);

                await notificationService.NotifyAsync(
                    new CreateNotificationInput(
                        memberUserId,
                        NotificationType.CardAssigned,
                        $"Assigned to {card.CardKey}",
                        $"Automation '{rule.Name}' assigned you to {card.Title}.",
                        $"/boards/{rule.BoardId}/cards/{card.CardKey}",
                        rule.BoardId,
                        card.Id,
                        $"assign-auto:{rule.Id}:{card.Id}:{memberUserId}:{now.UtcDateTime:yyyyMMddHHmm}",
                        GroupKey: $"assign:{rule.BoardId}",
                        GroupContextLabel: card.Board.Title,
                        GroupItemLabel: $"{card.CardKey} {card.Title}",
                        GroupActionUrl: $"/boards/{rule.BoardId}"
                    ),
                    cancellationToken
                );
                return new AutomationActionResult(true);
            }

            case AutomationActionType.SetPriority:
            {
                if (spec.ActionPriority is CardPriority priority)
                {
                    card.Priority = priority;
                }
                return new AutomationActionResult(true);
            }

            case AutomationActionType.StopActiveTimers:
            {
                foreach (var entry in card.TimeEntries.Where(e => !e.EndedAt.HasValue))
                {
                    entry.EndedAt = now;
                    entry.DurationSeconds = Math.Max(
                        0,
                        (int)Math.Round((now - entry.StartedAt).TotalSeconds)
                    );
                }
                return new AutomationActionResult(true);
            }

            case AutomationActionType.ArchiveCard:
            {
                card.IsArchived = true;
                card.ArchivedAt = now;
                return new AutomationActionResult(true);
            }

            case AutomationActionType.SendNotification:
            {
                var recipients =
                    card.Assignees.Count > 0
                        ? card.Assignees.Select(a => a.UserId).Distinct().ToList()
                        : [actorUserId];

                var message = string.IsNullOrWhiteSpace(spec.ActionMessage)
                    ? card.Title
                    : spec.ActionMessage.Trim();

                foreach (var recipientId in recipients)
                {
                    await notificationService.NotifyAsync(
                        new CreateNotificationInput(
                            recipientId,
                            NotificationType.AutomationTriggered,
                            $"Automation: {rule.Name}",
                            $"{card.CardKey}: {message}",
                            $"/boards/{rule.BoardId}/cards/{card.CardKey}",
                            rule.BoardId,
                            card.Id,
                            GroupKey: $"auto:{rule.Id}",
                            GroupContextLabel: rule.Name,
                            GroupItemLabel: $"{card.CardKey} {card.Title}",
                            GroupActionUrl: $"/boards/{rule.BoardId}"
                        ),
                        cancellationToken
                    );
                }
                return new AutomationActionResult(true);
            }

            case AutomationActionType.AssignActorIfUnassigned:
            {
                if (card.Assignees.Count > 0)
                {
                    return new AutomationActionResult(false);
                }

                var actorExists = await dbContext
                    .BoardMembers.AsNoTracking()
                    .AnyAsync(
                        m => m.BoardId == rule.BoardId && m.UserId == actorUserId,
                        cancellationToken
                    );
                if (!actorExists)
                {
                    return new AutomationActionResult(false);
                }

                var newAssignee = new CardAssignee
                {
                    CardId = card.Id,
                    UserId = actorUserId,
                    AssignedAt = now,
                };
                card.Assignees.Add(newAssignee);
                dbContext.CardAssignees.Add(newAssignee);
                return new AutomationActionResult(true);
            }

            case AutomationActionType.SetDueDateOffset:
            {
                var offsetDays = spec.ActionDueDateOffsetDays ?? 0;
                var targetDate = now.UtcDateTime.Date.AddDays(offsetDays);
                card.DueDate = new DateTimeOffset(targetDate, TimeSpan.Zero).AddHours(12);
                return new AutomationActionResult(true);
            }

            case AutomationActionType.AddComment:
            {
                if (string.IsNullOrWhiteSpace(spec.ActionMessage))
                {
                    return new AutomationActionResult(false);
                }

                var comment = new CardComment
                {
                    Id = Guid.NewGuid(),
                    CardId = card.Id,
                    AuthorId = actorUserId,
                    BodyMarkdown = spec.ActionMessage.Trim(),
                    CreatedAt = now,
                };
                dbContext.CardComments.Add(comment);
                return new AutomationActionResult(true);
            }

            case AutomationActionType.SetFlag:
            {
                var nextFlag = spec.ActionFlagValue ?? true;
                card.IsFlagged = nextFlag;
                if (nextFlag)
                {
                    card.FlaggedAt ??= now;
                    if (!string.IsNullOrWhiteSpace(spec.ActionMessage))
                    {
                        card.FlagNote = spec.ActionMessage.Trim();
                    }
                }
                else
                {
                    card.FlaggedAt = null;
                    card.FlagNote = null;
                }
                return new AutomationActionResult(true);
            }

            case AutomationActionType.SetCustomField:
            {
                if (spec.ActionCustomFieldId is not Guid fieldId)
                {
                    return new AutomationActionResult(false);
                }

                var field = await dbContext
                    .BoardCustomFields.AsNoTracking()
                    .FirstOrDefaultAsync(
                        f => f.Id == fieldId && f.BoardId == rule.BoardId,
                        cancellationToken
                    );
                if (field is null)
                {
                    return new AutomationActionResult(false);
                }

                var existingVal = card.CustomFieldValues.FirstOrDefault(v =>
                    v.CustomFieldId == fieldId
                );
                if (existingVal is null)
                {
                    existingVal = new CardCustomFieldValue
                    {
                        Id = Guid.NewGuid(),
                        BoardId = rule.BoardId,
                        CardId = card.Id,
                        CustomFieldId = fieldId,
                    };
                    card.CustomFieldValues.Add(existingVal);
                    dbContext.CardCustomFieldValues.Add(existingVal);
                }

                ApplyCustomFieldString(field, existingVal, spec.ActionCustomFieldValue);
                return new AutomationActionResult(true);
            }

            default:
                return new AutomationActionResult(true);
        }
    }

    private static void ApplyCustomFieldString(
        BoardCustomField field,
        CardCustomFieldValue target,
        string? rawValue
    )
    {
        target.TextValue = null;
        target.NumberValue = null;
        target.DateValue = null;
        target.BoolValue = null;

        var trimmed = rawValue?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        switch (field.FieldType)
        {
            case CustomFieldType.Number:
                if (
                    decimal.TryParse(
                        trimmed,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var num
                    )
                )
                {
                    target.NumberValue = num;
                }
                break;

            case CustomFieldType.Checkbox:
                if (bool.TryParse(trimmed, out var b))
                {
                    target.BoolValue = b;
                }
                break;

            case CustomFieldType.Date:
                if (
                    DateTimeOffset.TryParse(
                        trimmed,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,
                        out var dt
                    )
                )
                {
                    target.DateValue = dt;
                }
                break;

            default:
                target.TextValue = trimmed;
                break;
        }
    }

    private static bool DoesRuleMatch(BoardAutomationRule rule, AutomationTriggerContext context) =>
        rule.TriggerType switch
        {
            AutomationTriggerType.CardMovedToColumn => rule.TriggerColumnId
                == context.TargetColumnId,
            AutomationTriggerType.CardMovedToStage => rule.TriggerStage == context.TargetStage,
            AutomationTriggerType.LabelAdded => !rule.TriggerLabelId.HasValue
                || rule.TriggerLabelId == context.LabelId,
            AutomationTriggerType.CardStaleInColumn => !rule.TriggerColumnId.HasValue
                || rule.TriggerColumnId == context.TargetColumnId,
            _ => true,
        };

    internal static bool MatchesAllConditions(
        Card card,
        IReadOnlyList<AutomationConditionDto>? conditions
    )
    {
        if (conditions is null || conditions.Count == 0)
        {
            return true;
        }

        foreach (var cond in conditions)
        {
            if (!EvaluateCondition(card, cond))
            {
                return false;
            }
        }

        return true;
    }

    private static bool EvaluateCondition(Card card, AutomationConditionDto cond)
    {
        var field = cond.Field.Trim().ToLowerInvariant();
        var op = cond.Operator.Trim().ToLowerInvariant();
        var expected = cond.Value?.Trim();

        switch (field)
        {
            case "priority":
            {
                var actual = card.Priority.ToString();
                var matches =
                    string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        ((int)card.Priority).ToString(CultureInfo.InvariantCulture),
                        expected,
                        StringComparison.OrdinalIgnoreCase
                    );
                return op == "neq" ? !matches : matches;
            }

            case "workitemtypeid":
            {
                if (op == "exists")
                    return card.WorkItemTypeId.HasValue;
                if (op == "notexists")
                    return !card.WorkItemTypeId.HasValue;
                var match = Guid.TryParse(expected, out var id) && card.WorkItemTypeId == id;
                return op == "neq" ? !match : match;
            }

            case "labelid":
            {
                if (op == "exists")
                    return card.Labels.Count > 0;
                if (op == "notexists")
                    return card.Labels.Count == 0;
                var has =
                    Guid.TryParse(expected, out var lid) && card.Labels.Any(l => l.LabelId == lid);
                return op == "neq" ? !has : has;
            }

            case "assigneeid":
            {
                if (op == "exists")
                    return card.Assignees.Count > 0;
                if (op == "notexists")
                    return card.Assignees.Count == 0;
                var has =
                    Guid.TryParse(expected, out var uid)
                    && card.Assignees.Any(a => a.UserId == uid);
                return op == "neq" ? !has : has;
            }

            case "isflagged":
            {
                var expectedBool = !bool.TryParse(expected, out var parsed) || parsed;
                return op == "neq"
                    ? card.IsFlagged != expectedBool
                    : card.IsFlagged == expectedBool;
            }

            case "isblocked":
            {
                var (blocked, _) = KanbanAccessHelper.ComputeBlockedMetrics(card);
                var expectedBool = !bool.TryParse(expected, out var parsed) || parsed;
                return op == "neq" ? blocked != expectedBool : blocked == expectedBool;
            }

            case "title":
            case "titlecontains":
            {
                var needle = expected ?? string.Empty;
                return op switch
                {
                    "eq" => string.Equals(card.Title, needle, StringComparison.OrdinalIgnoreCase),
                    "neq" => !string.Equals(card.Title, needle, StringComparison.OrdinalIgnoreCase),
                    _ => card.Title.Contains(needle, StringComparison.OrdinalIgnoreCase),
                };
            }

            case "stage":
            {
                var actual = card.Column.Stage.ToString();
                var matches =
                    string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        ((int)card.Column.Stage).ToString(CultureInfo.InvariantCulture),
                        expected,
                        StringComparison.OrdinalIgnoreCase
                    );
                return op == "neq" ? !matches : matches;
            }

            case "columnid":
            {
                var match = Guid.TryParse(expected, out var cid) && card.ColumnId == cid;
                return op == "neq" ? !match : match;
            }

            default:
                return true;
        }
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException(
                "Automation rule name cannot be empty.",
                "Invalid rule name"
            );
        }

        return name.Trim();
    }

    private async Task ValidateRuleParametersAsync(
        Guid boardId,
        AutomationTriggerType triggerType,
        Guid? triggerColumnId,
        ColumnStage? triggerStage,
        int? triggerStaleHours,
        Guid? triggerLabelId,
        AutomationActionType actionType,
        Guid? actionColumnId,
        Guid? actionLabelId,
        Guid? actionUserId,
        CardPriority? actionPriority,
        string? actionMessage,
        IReadOnlyList<AutomationActionSpecDto>? actions,
        CancellationToken cancellationToken
    )
    {
        switch (triggerType)
        {
            case AutomationTriggerType.CardMovedToColumn:
            {
                if (!triggerColumnId.HasValue)
                {
                    throw new DomainValidationException(
                        "Trigger column is required for column move triggers.",
                        "Invalid automation trigger"
                    );
                }

                var colExists = await dbContext
                    .BoardColumns.AsNoTracking()
                    .AnyAsync(
                        c => c.Id == triggerColumnId.Value && c.BoardId == boardId && !c.IsArchived,
                        cancellationToken
                    );
                if (!colExists)
                {
                    throw new DomainValidationException(
                        $"Trigger column '{triggerColumnId}' was not found on this board.",
                        "Invalid trigger column"
                    );
                }
                break;
            }

            case AutomationTriggerType.CardMovedToStage:
                if (!triggerStage.HasValue)
                {
                    throw new DomainValidationException(
                        "Trigger stage is required for stage move triggers.",
                        "Invalid automation trigger"
                    );
                }
                break;

            case AutomationTriggerType.CardStaleInColumn:
                if (triggerStaleHours is < 1 or > 8760)
                {
                    throw new DomainValidationException(
                        "Stale duration must be between 1 and 8760 hours.",
                        "Invalid stale threshold"
                    );
                }
                break;

            case AutomationTriggerType.LabelAdded:
                if (triggerLabelId.HasValue)
                {
                    var lblExists = await dbContext
                        .BoardLabels.AsNoTracking()
                        .AnyAsync(
                            l => l.Id == triggerLabelId.Value && l.BoardId == boardId,
                            cancellationToken
                        );
                    if (!lblExists)
                    {
                        throw new DomainValidationException(
                            "Trigger label was not found on this board.",
                            "Invalid trigger label"
                        );
                    }
                }
                break;
        }

        if (actions is { Count: > 0 })
        {
            foreach (var spec in actions)
            {
                await ValidateSingleActionAsync(boardId, spec, cancellationToken);
            }
        }
        else
        {
            await ValidateSingleActionAsync(
                boardId,
                new AutomationActionSpecDto(
                    actionType,
                    actionColumnId,
                    actionLabelId,
                    actionUserId,
                    actionPriority,
                    actionMessage
                ),
                cancellationToken
            );
        }
    }

    private async Task ValidateSingleActionAsync(
        Guid boardId,
        AutomationActionSpecDto spec,
        CancellationToken cancellationToken
    )
    {
        switch (spec.ActionType)
        {
            case AutomationActionType.MoveToColumn:
            {
                if (!spec.ActionColumnId.HasValue)
                {
                    throw new DomainValidationException(
                        "Target column is required for Move to Column actions.",
                        "Invalid automation action"
                    );
                }

                var colExists = await dbContext
                    .BoardColumns.AsNoTracking()
                    .AnyAsync(
                        c =>
                            c.Id == spec.ActionColumnId.Value
                            && c.BoardId == boardId
                            && !c.IsArchived,
                        cancellationToken
                    );
                if (!colExists)
                {
                    throw new DomainValidationException(
                        "Destination column was not found on this board.",
                        "Invalid action column"
                    );
                }
                break;
            }

            case AutomationActionType.AddLabel:
            case AutomationActionType.RemoveLabel:
            {
                if (!spec.ActionLabelId.HasValue)
                {
                    throw new DomainValidationException(
                        "Label is required for label actions.",
                        "Invalid automation action"
                    );
                }

                var labelExists = await dbContext
                    .BoardLabels.AsNoTracking()
                    .AnyAsync(
                        l => l.Id == spec.ActionLabelId.Value && l.BoardId == boardId,
                        cancellationToken
                    );
                if (!labelExists)
                {
                    throw new DomainValidationException(
                        "Label was not found on this board.",
                        "Invalid action label"
                    );
                }
                break;
            }

            case AutomationActionType.AssignMember:
            {
                if (!spec.ActionUserId.HasValue)
                {
                    throw new DomainValidationException(
                        "Member is required for Assign Member actions.",
                        "Invalid automation action"
                    );
                }

                var memberExists = await dbContext
                    .BoardMembers.AsNoTracking()
                    .AnyAsync(
                        m => m.BoardId == boardId && m.UserId == spec.ActionUserId.Value,
                        cancellationToken
                    );
                if (!memberExists)
                {
                    throw new DomainValidationException(
                        "Assigned user must be a member of this board.",
                        "Invalid action member"
                    );
                }
                break;
            }

            case AutomationActionType.SetPriority:
                if (!spec.ActionPriority.HasValue)
                {
                    throw new DomainValidationException(
                        "Priority is required for Set Priority actions.",
                        "Invalid automation action"
                    );
                }
                break;

            case AutomationActionType.SendNotification:
            case AutomationActionType.AddComment:
                if (string.IsNullOrWhiteSpace(spec.ActionMessage))
                {
                    throw new DomainValidationException(
                        "Message is required for notification and comment actions.",
                        "Invalid automation action"
                    );
                }
                break;

            case AutomationActionType.SetCustomField:
                if (!spec.ActionCustomFieldId.HasValue)
                {
                    throw new DomainValidationException(
                        "Custom field ID is required for Set Custom Field actions.",
                        "Invalid automation action"
                    );
                }
                break;
        }
    }

    private static IReadOnlyList<AutomationActionSpecDto> GetEffectiveActionSpecs(
        BoardAutomationRule rule
    )
    {
        var list = DeserializeActions(rule.ActionsJson);
        if (list is { Count: > 0 })
        {
            return list;
        }

        return
        [
            new AutomationActionSpecDto(
                rule.ActionType,
                rule.ActionColumnId,
                rule.ActionLabelId,
                rule.ActionUserId,
                rule.ActionPriority,
                rule.ActionMessage
            ),
        ];
    }

    private static IReadOnlyList<AutomationConditionDto>? NormalizeConditions(
        IReadOnlyList<AutomationConditionDto>? conditions
    )
    {
        if (conditions is null || conditions.Count == 0)
        {
            return null;
        }

        var list = conditions
            .Where(c =>
                !string.IsNullOrWhiteSpace(c.Field) && !string.IsNullOrWhiteSpace(c.Operator)
            )
            .Select(c => new AutomationConditionDto(
                c.Field.Trim(),
                c.Operator.Trim(),
                c.Value?.Trim()
            ))
            .ToList();
        return list.Count > 0 ? list : null;
    }

    private static IReadOnlyList<AutomationActionSpecDto>? NormalizeActions(
        CreateBoardAutomationRuleRequest request
    )
    {
        if (request.Actions is { Count: > 0 })
        {
            return request.Actions;
        }

        return null;
    }

    private static IReadOnlyList<AutomationActionSpecDto>? NormalizeActions(
        UpdateBoardAutomationRuleRequest request
    )
    {
        if (request.Actions is { Count: > 0 })
        {
            return request.Actions;
        }

        return null;
    }

    private static string? SerializeConditions(IReadOnlyList<AutomationConditionDto>? conditions) =>
        conditions is { Count: > 0 } ? JsonSerializer.Serialize(conditions, RuleJsonOptions) : null;

    private static string? SerializeActions(IReadOnlyList<AutomationActionSpecDto>? actions) =>
        actions is { Count: > 0 } ? JsonSerializer.Serialize(actions, RuleJsonOptions) : null;

    private static IReadOnlyList<AutomationConditionDto>? DeserializeConditions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<AutomationConditionDto>>(json, RuleJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<AutomationActionSpecDto>? DeserializeActions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<AutomationActionSpecDto>>(json, RuleJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static BoardAutomationRuleDto MapDto(BoardAutomationRule rule) =>
        new(
            rule.Id,
            rule.BoardId,
            rule.Name,
            rule.IsEnabled,
            rule.TriggerType,
            rule.TriggerColumnId,
            rule.TriggerStage,
            rule.ActionType,
            rule.ActionColumnId,
            rule.ActionLabelId,
            rule.ActionUserId,
            rule.ActionPriority,
            rule.ActionMessage,
            rule.ExecutionCount,
            rule.LastTriggeredAt,
            rule.CreatedAt,
            rule.ModifiedAt,
            rule.TriggerStaleHours,
            rule.TriggerLabelId,
            DeserializeConditions(rule.ConditionsJson),
            DeserializeActions(rule.ActionsJson)
        );
}
