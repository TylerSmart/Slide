using App.Core.Automations;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardAutomationService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    INotificationService notificationService,
    IBoardWebhookService boardWebhookService
) : IBoardAutomationService, IAutomationRuleEngine
{
    private const int MaxCascadeDepth = 3;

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
        await ValidateRuleParametersAsync(
            boardId,
            request.TriggerType,
            request.TriggerColumnId,
            request.TriggerStage,
            request.ActionType,
            request.ActionColumnId,
            request.ActionLabelId,
            request.ActionUserId,
            request.ActionPriority,
            request.ActionMessage,
            cancellationToken
        );

        var entity = new BoardAutomationRule
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = name,
            IsEnabled = request.IsEnabled,
            TriggerType = request.TriggerType,
            TriggerColumnId =
                request.TriggerType == AutomationTriggerType.CardMovedToColumn
                    ? request.TriggerColumnId
                    : null,
            TriggerStage =
                request.TriggerType == AutomationTriggerType.CardMovedToStage
                    ? request.TriggerStage
                    : null,
            ActionType = request.ActionType,
            ActionColumnId =
                request.ActionType == AutomationActionType.MoveToColumn
                    ? request.ActionColumnId
                    : null,
            ActionLabelId =
                request.ActionType == AutomationActionType.AddLabel ? request.ActionLabelId : null,
            ActionUserId =
                request.ActionType == AutomationActionType.AssignMember
                    ? request.ActionUserId
                    : null,
            ActionPriority =
                request.ActionType == AutomationActionType.SetPriority
                    ? request.ActionPriority
                    : null,
            ActionMessage =
                request.ActionType == AutomationActionType.SendNotification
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
        await ValidateRuleParametersAsync(
            boardId,
            request.TriggerType,
            request.TriggerColumnId,
            request.TriggerStage,
            request.ActionType,
            request.ActionColumnId,
            request.ActionLabelId,
            request.ActionUserId,
            request.ActionPriority,
            request.ActionMessage,
            cancellationToken
        );

        entity.Name = name;
        entity.IsEnabled = request.IsEnabled;
        entity.TriggerType = request.TriggerType;
        entity.TriggerColumnId =
            request.TriggerType == AutomationTriggerType.CardMovedToColumn
                ? request.TriggerColumnId
                : null;
        entity.TriggerStage =
            request.TriggerType == AutomationTriggerType.CardMovedToStage
                ? request.TriggerStage
                : null;
        entity.ActionType = request.ActionType;
        entity.ActionColumnId =
            request.ActionType == AutomationActionType.MoveToColumn ? request.ActionColumnId : null;
        entity.ActionLabelId =
            request.ActionType == AutomationActionType.AddLabel ? request.ActionLabelId : null;
        entity.ActionUserId =
            request.ActionType == AutomationActionType.AssignMember ? request.ActionUserId : null;
        entity.ActionPriority =
            request.ActionType == AutomationActionType.SetPriority ? request.ActionPriority : null;
        entity.ActionMessage =
            request.ActionType == AutomationActionType.SendNotification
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
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
            .Include(c => c.TimeEntries)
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

            var now = DateTimeOffset.UtcNow;
            var actionResult = await ApplyActionAsync(
                rule,
                card,
                context.ActorUserId,
                now,
                cancellationToken
            );
            if (!actionResult.Applied)
            {
                continue;
            }

            var movedTarget = actionResult.MovedTarget;

            rule.ExecutionCount++;
            rule.LastTriggeredAt = now;

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = context.BoardId,
                    CardId = card.Id,
                    ActorUserId = context.ActorUserId,
                    EventType = CardActivityType.AutomationApplied,
                    FromColumnId = movedTarget is not null ? movedTarget.Value.FromColumnId : null,
                    ToColumnId = movedTarget is not null ? movedTarget.Value.ToColumnId : null,
                    FromStage = movedTarget is not null ? movedTarget.Value.FromStage : null,
                    ToStage = movedTarget is not null ? movedTarget.Value.ToStage : null,
                    Summary = $"Automation '{rule.Name}' applied ({rule.Id})",
                    OccurredAt = now,
                }
            );

            await dbContext.SaveChangesAsync(cancellationToken);

            var eventType =
                rule.ActionType == AutomationActionType.ArchiveCard
                    ? BoardRealtimeEvents.CardArchived
                : movedTarget is not null ? BoardRealtimeEvents.CardMoved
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

            if (movedTarget is not null && depth + 1 < MaxCascadeDepth)
            {
                await EvaluateAsync(
                    new AutomationTriggerContext(
                        context.BoardId,
                        card.Id,
                        context.ActorUserId,
                        AutomationTriggerType.CardMovedToColumn,
                        movedTarget.Value.ToColumnId,
                        movedTarget.Value.ToStage,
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
                        movedTarget.Value.ToColumnId,
                        movedTarget.Value.ToStage,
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

    private async Task<AutomationActionResult> ApplyActionAsync(
        BoardAutomationRule rule,
        Card card,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        switch (rule.ActionType)
        {
            case AutomationActionType.MoveToColumn:
            {
                if (rule.ActionColumnId is not Guid targetColId || card.ColumnId == targetColId)
                {
                    return new AutomationActionResult(true);
                }

                var targetColumn = await dbContext.BoardColumns.FirstOrDefaultAsync(
                    c => c.Id == targetColId && c.BoardId == rule.BoardId && !c.IsArchived,
                    cancellationToken
                );
                if (targetColumn is null)
                {
                    return new AutomationActionResult(true);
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
                card.CompletedAt =
                    targetColumn.Stage == ColumnStage.Done ? (card.CompletedAt ?? now) : null;

                return new AutomationActionResult(
                    true,
                    (fromColId, fromStage, targetColumn.Id, targetColumn.Stage)
                );
            }

            case AutomationActionType.AddLabel:
            {
                if (rule.ActionLabelId is not Guid labelId)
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

            case AutomationActionType.AssignMember:
            {
                if (rule.ActionUserId is not Guid memberUserId)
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
                if (rule.ActionPriority is CardPriority priority)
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

                var message = string.IsNullOrWhiteSpace(rule.ActionMessage)
                    ? card.Title
                    : rule.ActionMessage.Trim();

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

            default:
                return new AutomationActionResult(true);
        }
    }

    private static bool DoesRuleMatch(BoardAutomationRule rule, AutomationTriggerContext context) =>
        rule.TriggerType switch
        {
            AutomationTriggerType.CardMovedToColumn => rule.TriggerColumnId
                == context.TargetColumnId,
            AutomationTriggerType.CardMovedToStage => rule.TriggerStage == context.TargetStage,
            _ => true,
        };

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
        AutomationActionType actionType,
        Guid? actionColumnId,
        Guid? actionLabelId,
        Guid? actionUserId,
        CardPriority? actionPriority,
        string? actionMessage,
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
        }

        switch (actionType)
        {
            case AutomationActionType.MoveToColumn:
            {
                if (!actionColumnId.HasValue)
                {
                    throw new DomainValidationException(
                        "Target column is required for Move to Column actions.",
                        "Invalid automation action"
                    );
                }

                var colExists = await dbContext
                    .BoardColumns.AsNoTracking()
                    .AnyAsync(
                        c => c.Id == actionColumnId.Value && c.BoardId == boardId && !c.IsArchived,
                        cancellationToken
                    );
                if (!colExists)
                {
                    throw new DomainValidationException(
                        $"Target column '{actionColumnId}' was not found on this board.",
                        "Invalid action column"
                    );
                }
                break;
            }

            case AutomationActionType.AddLabel:
            {
                if (!actionLabelId.HasValue)
                {
                    throw new DomainValidationException(
                        "Label is required for Add Label actions.",
                        "Invalid automation action"
                    );
                }

                var labelExists = await dbContext
                    .BoardLabels.AsNoTracking()
                    .AnyAsync(
                        l => l.Id == actionLabelId.Value && l.BoardId == boardId,
                        cancellationToken
                    );
                if (!labelExists)
                {
                    throw new DomainValidationException(
                        $"Label '{actionLabelId}' was not found on this board.",
                        "Invalid action label"
                    );
                }
                break;
            }

            case AutomationActionType.AssignMember:
            {
                if (!actionUserId.HasValue)
                {
                    throw new DomainValidationException(
                        "Member is required for Assign Member actions.",
                        "Invalid automation action"
                    );
                }

                var memberExists = await dbContext
                    .BoardMembers.AsNoTracking()
                    .AnyAsync(
                        m => m.BoardId == boardId && m.UserId == actionUserId.Value,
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
                if (!actionPriority.HasValue)
                {
                    throw new DomainValidationException(
                        "Priority is required for Set Priority actions.",
                        "Invalid automation action"
                    );
                }
                break;

            case AutomationActionType.SendNotification:
                if (string.IsNullOrWhiteSpace(actionMessage))
                {
                    throw new DomainValidationException(
                        "Notification message is required for Send Notification actions.",
                        "Invalid automation action"
                    );
                }
                break;

            case AutomationActionType.AssignActorIfUnassigned:
                break;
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
            rule.ModifiedAt
        );
}
