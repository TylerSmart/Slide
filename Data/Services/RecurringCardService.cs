using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Realtime;
using App.Core.Templates;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace App.Data.Services;

public sealed class RecurringCardService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    IAutomationRuleEngine automationRuleEngine,
    IBoardWebhookService boardWebhookService,
    INotificationService notificationService,
    ILogger<RecurringCardService> logger
) : IRecurringCardService
{
    public async Task<IReadOnlyList<RecurringCardRuleDto>> ListRulesAsync(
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
            .RecurringCardRules.AsNoTracking()
            .Include(r => r.TargetColumn)
            .Where(r => r.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return rules
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => MapDto(r, r.TargetColumn.Title))
            .ToList();
    }

    public async Task<RecurringCardRuleDto> CreateRuleAsync(
        Guid userId,
        Guid boardId,
        CreateRecurringCardRuleRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var columnTitle = await ValidateRuleRequestAsync(
            boardId,
            request.Name,
            request.TitlePattern,
            request.TargetColumnId,
            request.TargetSwimlaneId,
            request.CardTemplateId,
            request.SourceCardId,
            cancellationToken
        );

        var normalizedSchedule = NormalizeRuleSchedule(
            request.Frequency,
            request.IntervalDays,
            request.IntervalUnit,
            request.IntervalValue,
            request.DaysOfWeek,
            request.DayOfMonth,
            request.MonthlyPattern,
            request.MonthlyOrdinal,
            request.MonthlyDayType
        );
        var normalizedIntervalDays =
            request.Frequency == RecurrenceFrequency.Custom
                ? EstimateRuleIntervalDays(normalizedSchedule)
                : Math.Clamp(request.IntervalDays, 1, 3650);
        var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
            dbContext,
            board,
            cancellationToken
        );

        var now = DateTimeOffset.UtcNow;
        var nextRunAt =
            request.NextRunAt
            ?? CalculateNextRunAt(
                request.Frequency,
                normalizedIntervalDays,
                normalizedSchedule.Unit,
                normalizedSchedule.Interval,
                normalizedSchedule.DaysOfWeekMask,
                normalizedSchedule.DayOfMonth,
                normalizedSchedule.MonthlyPattern,
                normalizedSchedule.MonthlyOrdinal,
                normalizedSchedule.MonthlyDayType,
                now,
                boardTimeZone
            );

        var entity = new RecurringCardRule
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = request.Name.Trim(),
            TitlePattern = request.TitlePattern.Trim(),
            DescriptionMarkdown = string.IsNullOrWhiteSpace(request.DescriptionMarkdown)
                ? null
                : request.DescriptionMarkdown.Trim(),
            Priority = request.Priority,
            TargetColumnId = request.TargetColumnId,
            TargetSwimlaneId = request.TargetSwimlaneId,
            CardTemplateId = request.CardTemplateId,
            SourceCardId = request.SourceCardId,
            CreatedByUserId = userId,
            Frequency = request.Frequency,
            IntervalDays = normalizedIntervalDays,
            IntervalUnit = normalizedSchedule.Unit,
            IntervalValue = normalizedSchedule.Interval,
            DaysOfWeek = normalizedSchedule.DaysOfWeekMask,
            DayOfMonth = normalizedSchedule.DayOfMonth,
            MonthlyPattern = normalizedSchedule.MonthlyPattern,
            MonthlyOrdinal = normalizedSchedule.MonthlyOrdinal,
            MonthlyDayType = normalizedSchedule.MonthlyDayType,
            NextRunAt = nextRunAt,
            IsEnabled = request.IsEnabled,
        };

        dbContext.RecurringCardRules.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity, columnTitle);
    }

    public async Task<RecurringCardRuleDto> UpdateRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        UpdateRecurringCardRuleRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.RecurringCardRules.FirstOrDefaultAsync(
                r => r.Id == ruleId && r.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Recurring rule '{ruleId}' was not found.");

        var columnTitle = await ValidateRuleRequestAsync(
            boardId,
            request.Name,
            request.TitlePattern,
            request.TargetColumnId,
            request.TargetSwimlaneId,
            request.CardTemplateId,
            request.SourceCardId,
            cancellationToken
        );

        var normalizedSchedule = NormalizeRuleSchedule(
            request.Frequency,
            request.IntervalDays,
            request.IntervalUnit,
            request.IntervalValue,
            request.DaysOfWeek,
            request.DayOfMonth,
            request.MonthlyPattern,
            request.MonthlyOrdinal,
            request.MonthlyDayType
        );
        var normalizedIntervalDays =
            request.Frequency == RecurrenceFrequency.Custom
                ? EstimateRuleIntervalDays(normalizedSchedule)
                : Math.Clamp(request.IntervalDays, 1, 3650);
        var scheduleChanged =
            entity.Frequency != request.Frequency
            || entity.IntervalDays != normalizedIntervalDays
            || entity.IntervalUnit != normalizedSchedule.Unit
            || entity.IntervalValue != normalizedSchedule.Interval
            || entity.DaysOfWeek != normalizedSchedule.DaysOfWeekMask
            || entity.DayOfMonth != normalizedSchedule.DayOfMonth
            || entity.MonthlyPattern != normalizedSchedule.MonthlyPattern
            || entity.MonthlyOrdinal != normalizedSchedule.MonthlyOrdinal
            || entity.MonthlyDayType != normalizedSchedule.MonthlyDayType;

        entity.Name = request.Name.Trim();
        entity.TitlePattern = request.TitlePattern.Trim();
        entity.DescriptionMarkdown = string.IsNullOrWhiteSpace(request.DescriptionMarkdown)
            ? null
            : request.DescriptionMarkdown.Trim();
        entity.Priority = request.Priority;
        entity.TargetColumnId = request.TargetColumnId;
        entity.TargetSwimlaneId = request.TargetSwimlaneId;
        entity.CardTemplateId = request.CardTemplateId;
        entity.SourceCardId = request.SourceCardId;
        entity.Frequency = request.Frequency;
        entity.IntervalDays = normalizedIntervalDays;
        entity.IntervalUnit = normalizedSchedule.Unit;
        entity.IntervalValue = normalizedSchedule.Interval;
        entity.DaysOfWeek = normalizedSchedule.DaysOfWeekMask;
        entity.DayOfMonth = normalizedSchedule.DayOfMonth;
        entity.MonthlyPattern = normalizedSchedule.MonthlyPattern;
        entity.MonthlyOrdinal = normalizedSchedule.MonthlyOrdinal;
        entity.MonthlyDayType = normalizedSchedule.MonthlyDayType;
        entity.IsEnabled = request.IsEnabled;
        if (request.NextRunAt.HasValue)
        {
            entity.NextRunAt = request.NextRunAt.Value;
        }
        else if (scheduleChanged && entity.Frequency != RecurrenceFrequency.OnMoveToDone)
        {
            var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                board,
                cancellationToken
            );
            entity.NextRunAt = CalculateNextRunAt(
                entity.Frequency,
                entity.IntervalDays,
                entity.IntervalUnit,
                entity.IntervalValue,
                entity.DaysOfWeek,
                entity.DayOfMonth,
                entity.MonthlyPattern,
                entity.MonthlyOrdinal,
                entity.MonthlyDayType,
                DateTimeOffset.UtcNow,
                boardTimeZone
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity, columnTitle);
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
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.RecurringCardRules.FirstOrDefaultAsync(
                r => r.Id == ruleId && r.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Recurring rule '{ruleId}' was not found.");

        dbContext.RecurringCardRules.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<CardDetailDto> RunRuleNowAsync(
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
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var rule =
            await dbContext.RecurringCardRules.FirstOrDefaultAsync(
                r => r.Id == ruleId && r.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Recurring rule '{ruleId}' was not found.");

        var cardId =
            await InstantiateFromRuleAsync(
                rule,
                userId,
                DateTimeOffset.UtcNow,
                advanceSchedule: true,
                cancellationToken
            )
            ?? throw new DomainValidationException(
                "Target column for recurring rule is archived or missing.",
                "Invalid recurring target"
            );

        return await KanbanAccessHelper.LoadCardDetailAsync(dbContext, cardId, cancellationToken);
    }

    public async Task<int> ProcessDueRulesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var dueRules = await dbContext
            .RecurringCardRules.Include(r => r.Board)
            .Where(r =>
                r.IsEnabled
                && !r.Board.IsArchived
                && r.Frequency != RecurrenceFrequency.OnMoveToDone
                && r.NextRunAt <= now
            )
            .OrderBy(r => r.NextRunAt)
            .ToListAsync(cancellationToken);

        var created = 0;
        await notificationService.RunBatchedAsync(
            async () =>
            {
                foreach (var rule in dueRules)
                {
                    try
                    {
                        var cardId = await InstantiateFromRuleAsync(
                            rule,
                            rule.CreatedByUserId,
                            now,
                            advanceSchedule: true,
                            cancellationToken
                        );
                        if (cardId.HasValue)
                        {
                            created++;
                        }
                        else
                        {
                            rule.IsEnabled = false;
                            await dbContext.SaveChangesAsync(cancellationToken);
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogWarning(
                            ex,
                            "Failed processing due recurring card rule {RuleId} on board {BoardId}.",
                            rule.Id,
                            rule.BoardId
                        );
                    }
                }
            },
            cancellationToken
        );

        return created;
    }

    public async Task TriggerOnCardCompletedAsync(
        Guid boardId,
        Guid cardId,
        Guid actorUserId,
        CancellationToken cancellationToken = default
    )
    {
        var rules = await dbContext
            .RecurringCardRules.Where(r =>
                r.BoardId == boardId
                && r.IsEnabled
                && r.Frequency == RecurrenceFrequency.OnMoveToDone
                && (r.SourceCardId == null || r.SourceCardId == cardId)
            )
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var rule in rules)
        {
            await InstantiateFromRuleAsync(
                rule,
                actorUserId,
                now,
                advanceSchedule: false,
                cancellationToken
            );
        }
    }

    private async Task<Guid?> InstantiateFromRuleAsync(
        RecurringCardRule rule,
        Guid actorUserId,
        DateTimeOffset now,
        bool advanceSchedule,
        CancellationToken cancellationToken
    )
    {
        var board = await dbContext.Boards.FirstOrDefaultAsync(
            b => b.Id == rule.BoardId && !b.IsArchived,
            cancellationToken
        );
        var column = await dbContext.BoardColumns.FirstOrDefaultAsync(
            c => c.Id == rule.TargetColumnId && c.BoardId == rule.BoardId && !c.IsArchived,
            cancellationToken
        );

        if (board is null || column is null)
        {
            return null;
        }

        Guid? swimlaneId = rule.TargetSwimlaneId;
        if (swimlaneId.HasValue)
        {
            var swimlaneActive = await dbContext
                .BoardSwimlanes.AsNoTracking()
                .AnyAsync(
                    s => s.Id == swimlaneId.Value && s.BoardId == rule.BoardId && !s.IsArchived,
                    cancellationToken
                );
            if (!swimlaneActive)
            {
                swimlaneId = null;
            }
        }

        CardTemplate? template = null;
        if (rule.CardTemplateId.HasValue)
        {
            template = await dbContext
                .CardTemplates.AsNoTracking()
                .FirstOrDefaultAsync(
                    t => t.Id == rule.CardTemplateId.Value && t.BoardId == rule.BoardId,
                    cancellationToken
                );
        }

        var position = await KanbanAccessHelper.NextCardPositionInColumnAsync(
            dbContext,
            board.Id,
            column.Id,
            swimlaneId,
            cancellationToken
        );

        var cardNumber = await KanbanAccessHelper.AllocateCardNumbersAsync(
            dbContext,
            board.Id,
            1,
            cancellationToken
        );
        var cardKey = $"{board.KeyPrefix}-{cardNumber}";

        var title = KanbanAccessHelper.ExpandTitleTokens(rule.TitlePattern, now);
        var description = !string.IsNullOrWhiteSpace(rule.DescriptionMarkdown)
            ? rule.DescriptionMarkdown
            : template?.DescriptionMarkdown;
        var priority =
            rule.Priority != CardPriority.None
                ? rule.Priority
                : template?.Priority ?? CardPriority.None;

        var workItemTypes = await dbContext
            .WorkItemTypes.AsNoTracking()
            .Include(t => t.AllowedStatuses)
            .Where(t => t.BoardId == board.Id)
            .ToListAsync(cancellationToken);

        var resolvedWorkType =
            workItemTypes
                .OrderByDescending(t => t.IsDefault)
                .ThenBy(t => t.HierarchyLevel)
                .ThenBy(t => t.Position, StringComparer.Ordinal)
                .FirstOrDefault(t =>
                    t.AllowedStatuses.Count == 0
                    || t.AllowedStatuses.Any(s => s.StatusColumnId == column.Id)
                )
            ?? workItemTypes
                .OrderByDescending(t => t.IsDefault)
                .ThenBy(t => t.Position, StringComparer.Ordinal)
                .FirstOrDefault();

        var card = new Card
        {
            Id = Guid.NewGuid(),
            BoardId = board.Id,
            ColumnId = column.Id,
            SwimlaneId = swimlaneId,
            WorkItemTypeId = resolvedWorkType?.Id,
            CardNumber = cardNumber,
            CardKey = cardKey,
            Title = title,
            DescriptionMarkdown = description,
            Position = position,
            Priority = priority,
            CompletedAt = column.Stage == ColumnStage.Done ? now : null,
            ColumnEnteredAt = now,
            StoryPoints = template?.StoryPoints,
            CoverColor = template?.CoverColor,
        };

        dbContext.Cards.Add(card);

        if (template is not null)
        {
            await KanbanAccessHelper.ApplyTemplateLabelsAndChecklistsAsync(
                dbContext,
                board.Id,
                card.Id,
                DeserializeList<Guid>(template.LabelIdsJson),
                DeserializeList<CardTemplateChecklistDef>(template.ChecklistsJson),
                cancellationToken
            );
        }

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = board.Id,
                CardId = card.Id,
                ActorUserId = actorUserId,
                EventType = CardActivityType.RecurringCreated,
                ToColumnId = column.Id,
                ToStage = column.Stage,
                Summary = $"Created {cardKey} by recurring rule '{rule.Name}'",
                OccurredAt = now,
            }
        );

        rule.LastRunAt = now;
        if (advanceSchedule && rule.Frequency != RecurrenceFrequency.OnMoveToDone)
        {
            var boardTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                board,
                cancellationToken
            );
            rule.NextRunAt = CalculateNextRunAt(
                rule.Frequency,
                rule.IntervalDays,
                rule.IntervalUnit,
                rule.IntervalValue,
                rule.DaysOfWeek,
                rule.DayOfMonth,
                rule.MonthlyPattern,
                rule.MonthlyOrdinal,
                rule.MonthlyDayType,
                now,
                boardTimeZone
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await automationRuleEngine.EvaluateAsync(
            new AutomationTriggerContext(
                board.Id,
                card.Id,
                actorUserId,
                AutomationTriggerType.CardCreated,
                column.Id,
                column.Stage
            ),
            depth: 0,
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            board.Id,
            BoardRealtimeEvents.CardCreated,
            card.Id,
            actorUserId,
            includePublicShare: true,
            detail: cardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            board.Id,
            BoardRealtimeEvents.CardCreated,
            $"Recurring card {cardKey} created from rule '{rule.Name}'",
            new
            {
                cardId = card.Id,
                cardKey,
                title = card.Title,
                recurringRuleId = rule.Id,
            },
            cancellationToken
        );

        return card.Id;
    }

    private async Task<string> ValidateRuleRequestAsync(
        Guid boardId,
        string name,
        string titlePattern,
        Guid targetColumnId,
        Guid? targetSwimlaneId,
        Guid? cardTemplateId,
        Guid? sourceCardId,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException(
                "Recurring rule name cannot be empty.",
                "Invalid rule name"
            );
        }

        if (string.IsNullOrWhiteSpace(titlePattern))
        {
            throw new DomainValidationException(
                "Title pattern cannot be empty.",
                "Invalid title pattern"
            );
        }

        var column =
            await dbContext
                .BoardColumns.AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == targetColumnId && c.BoardId == boardId && !c.IsArchived,
                    cancellationToken
                )
            ?? throw new DomainValidationException(
                $"Column '{targetColumnId}' was not found on this board.",
                "Invalid target column"
            );

        if (targetSwimlaneId.HasValue)
        {
            var swimlaneExists = await dbContext
                .BoardSwimlanes.AsNoTracking()
                .AnyAsync(
                    s => s.Id == targetSwimlaneId.Value && s.BoardId == boardId && !s.IsArchived,
                    cancellationToken
                );
            if (!swimlaneExists)
            {
                throw new DomainValidationException(
                    $"Swimlane '{targetSwimlaneId.Value}' was not found on this board.",
                    "Invalid target swimlane"
                );
            }
        }

        if (cardTemplateId.HasValue)
        {
            var templateExists = await dbContext
                .CardTemplates.AsNoTracking()
                .AnyAsync(
                    t => t.Id == cardTemplateId.Value && t.BoardId == boardId,
                    cancellationToken
                );
            if (!templateExists)
            {
                throw new DomainValidationException(
                    $"Card template '{cardTemplateId.Value}' was not found on this board.",
                    "Invalid card template"
                );
            }
        }

        if (sourceCardId.HasValue)
        {
            var sourceExists = await dbContext
                .Cards.AsNoTracking()
                .AnyAsync(
                    c => c.Id == sourceCardId.Value && c.BoardId == boardId,
                    cancellationToken
                );
            if (!sourceExists)
            {
                throw new DomainValidationException(
                    $"Source card '{sourceCardId.Value}' was not found on this board.",
                    "Invalid source card"
                );
            }
        }

        return column.Title;
    }

    internal static CardRecurrenceSchedule NormalizeRuleSchedule(
        RecurrenceFrequency frequency,
        int intervalDays,
        RecurrenceIntervalUnit intervalUnit,
        int intervalValue,
        int daysOfWeek,
        int? dayOfMonth,
        RecurrenceMonthlyPattern monthlyPattern,
        RecurrenceMonthlyOrdinal? monthlyOrdinal,
        RecurrenceMonthlyDayType? monthlyDayType
    )
    {
        if (frequency == RecurrenceFrequency.OnMoveToDone)
        {
            return new CardRecurrenceSchedule(RecurrenceIntervalUnit.Days, 1, 0, null);
        }

        var mappedFrequency = frequency switch
        {
            RecurrenceFrequency.Daily => CardRecurrenceFrequency.Daily,
            RecurrenceFrequency.Weekly => CardRecurrenceFrequency.Weekly,
            RecurrenceFrequency.Monthly => CardRecurrenceFrequency.Monthly,
            RecurrenceFrequency.CustomDays => CardRecurrenceFrequency.CustomDays,
            RecurrenceFrequency.Custom => CardRecurrenceFrequency.Custom,
            _ => CardRecurrenceFrequency.Weekly,
        };

        return CardRecurrenceHelper.NormalizeSchedule(
            mappedFrequency,
            intervalDays,
            intervalUnit,
            intervalValue,
            daysOfWeek,
            dayOfMonth,
            monthlyPattern,
            monthlyOrdinal,
            monthlyDayType
        );
    }

    private static int EstimateRuleIntervalDays(CardRecurrenceSchedule schedule)
    {
        var approx = schedule.Unit switch
        {
            RecurrenceIntervalUnit.Weeks => (long)schedule.Interval * 7,
            RecurrenceIntervalUnit.Months => (long)schedule.Interval * 30,
            RecurrenceIntervalUnit.Years => (long)schedule.Interval * 365,
            _ => schedule.Interval,
        };
        return (int)Math.Clamp(approx, 1, 3650);
    }

    internal static DateTimeOffset CalculateNextRunAt(
        RecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset from
    ) =>
        CalculateNextRunAt(
            frequency,
            intervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            dayOfMonth: null,
            RecurrenceMonthlyPattern.DayOfMonth,
            monthlyOrdinal: null,
            monthlyDayType: null,
            from,
            timeZone: null
        );

    internal static DateTimeOffset CalculateNextRunAt(
        RecurrenceFrequency frequency,
        int intervalDays,
        int? dayOfMonth,
        RecurrenceMonthlyPattern monthlyPattern,
        RecurrenceMonthlyOrdinal? monthlyOrdinal,
        RecurrenceMonthlyDayType? monthlyDayType,
        DateTimeOffset from,
        TimeZoneInfo? timeZone = null
    ) =>
        CalculateNextRunAt(
            frequency,
            intervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            dayOfMonth,
            monthlyPattern,
            monthlyOrdinal,
            monthlyDayType,
            from,
            timeZone
        );

    internal static DateTimeOffset CalculateNextRunAt(
        RecurrenceFrequency frequency,
        int intervalDays,
        RecurrenceIntervalUnit intervalUnit,
        int intervalValue,
        int daysOfWeek,
        int? dayOfMonth,
        RecurrenceMonthlyPattern monthlyPattern,
        RecurrenceMonthlyOrdinal? monthlyOrdinal,
        RecurrenceMonthlyDayType? monthlyDayType,
        DateTimeOffset from,
        TimeZoneInfo? timeZone = null
    )
    {
        if (frequency == RecurrenceFrequency.OnMoveToDone)
        {
            return from.AddYears(10);
        }

        var normalizedMask = daysOfWeek & 127;
        var useCalendarHelper =
            frequency == RecurrenceFrequency.Custom
            || (frequency == RecurrenceFrequency.Weekly && normalizedMask != 0)
            || (
                frequency == RecurrenceFrequency.Monthly
                && (dayOfMonth.HasValue || monthlyPattern != RecurrenceMonthlyPattern.DayOfMonth)
            );

        if (useCalendarHelper)
        {
            var mappedFrequency = frequency switch
            {
                RecurrenceFrequency.Daily => CardRecurrenceFrequency.Daily,
                RecurrenceFrequency.Weekly => CardRecurrenceFrequency.Weekly,
                RecurrenceFrequency.Monthly => CardRecurrenceFrequency.Monthly,
                RecurrenceFrequency.CustomDays => CardRecurrenceFrequency.CustomDays,
                RecurrenceFrequency.Custom => CardRecurrenceFrequency.Custom,
                _ => CardRecurrenceFrequency.Weekly,
            };
            return CardRecurrenceHelper
                .CalculateNextRequeueAt(
                    mappedFrequency,
                    intervalDays,
                    intervalUnit,
                    intervalValue,
                    normalizedMask,
                    dayOfMonth,
                    from,
                    explicitAnchor: null,
                    mode: CardRecurrenceMode.FixedSchedule,
                    timeZone: timeZone,
                    monthlyPattern: monthlyPattern,
                    monthlyOrdinal: monthlyOrdinal,
                    monthlyDayType: monthlyDayType
                )!
                .Value;
        }

        return frequency switch
        {
            RecurrenceFrequency.Daily => from.AddDays(1),
            RecurrenceFrequency.Weekly => from.AddDays(7),
            RecurrenceFrequency.Monthly => from.AddMonths(1),
            RecurrenceFrequency.CustomDays => from.AddDays(Math.Max(1, intervalDays)),
            _ => from.AddDays(7),
        };
    }

    private static IReadOnlyList<T> DeserializeList<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static RecurringCardRuleDto MapDto(RecurringCardRule rule, string columnTitle) =>
        new(
            rule.Id,
            rule.BoardId,
            rule.Name,
            rule.TitlePattern,
            rule.DescriptionMarkdown,
            rule.Priority,
            rule.TargetColumnId,
            columnTitle,
            rule.TargetSwimlaneId,
            rule.CardTemplateId,
            rule.SourceCardId,
            rule.Frequency,
            rule.IntervalDays,
            rule.NextRunAt,
            rule.LastRunAt,
            rule.IsEnabled,
            rule.CreatedAt,
            rule.ModifiedAt,
            rule.DayOfMonth,
            rule.MonthlyPattern,
            rule.MonthlyOrdinal,
            rule.MonthlyDayType,
            rule.IntervalUnit,
            rule.IntervalValue,
            rule.DaysOfWeek
        );
}
