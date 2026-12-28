using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Core.Templates;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class TemplateService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    IAutomationRuleEngine automationRuleEngine,
    IBoardWebhookService boardWebhookService
) : ITemplateService
{
    private const string CustomPrefix = "custom:";

    private static readonly IReadOnlyList<BoardTemplateDto> BuiltInTemplates =
    [
        new(
            "personal-sprint",
            null,
            true,
            "Personal Sprint",
            "Organize weekly focus with a disciplined WIP limit and fast labels.",
            "bolt",
            "#2563eb",
            BoardBackgroundType.Tint,
            CardDensity.Comfortable,
            [
                new("Backlog", ColumnStage.Backlog, "#64748b"),
                new("This Week", ColumnStage.Active, "#2563eb"),
                new(
                    "In Progress",
                    ColumnStage.Active,
                    "#d97706",
                    WipLimit: 3,
                    EnforceWipLimit: true
                ),
                new("Done", ColumnStage.Done, "#16a34a"),
            ],
            [
                new("Deep Work", "#7c3aed"),
                new("Quick Win", "#16a34a"),
                new("Blocked", "#dc2626"),
                new("Routine", "#0891b2"),
            ],
            [
                new(
                    "Estimate",
                    CustomFieldType.Dropdown,
                    ["XS", "S", "M", "L"],
                    ShowOnCardFace: true
                ),
            ],
            null
        ),
        new(
            "home-projects",
            null,
            true,
            "Home Projects",
            "Track repairs, errands, weekend tasks, and budgets in one place.",
            "home_work",
            "#059669",
            BoardBackgroundType.Default,
            CardDensity.Comfortable,
            [
                new("Ideas", ColumnStage.Backlog, "#64748b"),
                new("Ready", ColumnStage.Active, "#0284c7"),
                new("Doing", ColumnStage.Active, "#d97706", WipLimit: 2, EnforceWipLimit: false),
                new("Completed", ColumnStage.Done, "#16a34a"),
            ],
            [
                new("Maintenance", "#ea580c"),
                new("Shopping", "#2563eb"),
                new("Weekend", "#7c3aed"),
                new("Urgent", "#dc2626"),
            ],
            [
                new("Budget", CustomFieldType.Number, [], ShowOnCardFace: true),
                new("Room", CustomFieldType.Text, [], ShowOnCardFace: false),
            ],
            null
        ),
        new(
            "bug-triage",
            null,
            true,
            "Bug Triage",
            "Intake, reproduce, patch, and verify issues with environment tracking.",
            "bug_report",
            "#dc2626",
            BoardBackgroundType.Grid,
            CardDensity.Compact,
            [
                new("Incoming", ColumnStage.Backlog, "#64748b"),
                new("Reproducing", ColumnStage.Active, "#ca8a04"),
                new("Fixing", ColumnStage.Active, "#ea580c", WipLimit: 4, EnforceWipLimit: false),
                new("Verified", ColumnStage.Done, "#16a34a"),
            ],
            [
                new("Critical", "#dc2626"),
                new("Regression", "#ea580c"),
                new("UI", "#2563eb"),
                new("Backend", "#7c3aed"),
            ],
            [
                new(
                    "Environment",
                    CustomFieldType.Dropdown,
                    ["Production", "Staging", "Local"],
                    ShowOnCardFace: true
                ),
                new("Build", CustomFieldType.Text, [], ShowOnCardFace: false),
            ],
            null,
            BoardFeatureSettingsDto.FullDefault with
            {
                PromptForResolutionOnDone = true,
            }
        ),
        new(
            "content-pipeline",
            null,
            true,
            "Content Pipeline",
            "Move articles and videos smoothly from pitch to publish.",
            "edit_note",
            "#7c3aed",
            BoardBackgroundType.Dots,
            CardDensity.Comfortable,
            [
                new("Pitch", ColumnStage.Backlog, "#64748b"),
                new("Drafting", ColumnStage.Active, "#2563eb"),
                new("Review", ColumnStage.Active, "#d97706"),
                new("Published", ColumnStage.Done, "#16a34a"),
            ],
            [
                new("Blog", "#2563eb"),
                new("Video", "#dc2626"),
                new("Social", "#db2777"),
                new("Evergreen", "#16a34a"),
            ],
            [
                new(
                    "Channel",
                    CustomFieldType.Dropdown,
                    ["Blog", "YouTube", "Newsletter"],
                    ShowOnCardFace: true
                ),
                new("Sponsor", CustomFieldType.Checkbox, [], ShowOnCardFace: false),
            ],
            null
        ),
        new(
            "household-chores",
            null,
            true,
            "Household Chores",
            "Lightweight space for recurring home chores with room labels for grouping by location, auto-assign on completion, and history-preserving requeue with due dates.",
            "cleaning_services",
            "#0d9488",
            BoardBackgroundType.Tint,
            CardDensity.Comfortable,
            [new("To Do", ColumnStage.Active, "#0d9488"), new("Done", ColumnStage.Done, "#16a34a")],
            [
                new("Kitchen", "#f59e0b"),
                new("Master Bathroom", "#0ea5e9"),
                new("Guest Bathroom", "#38bdf8"),
                new("Living Room", "#10b981"),
                new("Master Bedroom", "#8b5cf6"),
                new("Laundry Room", "#ec4899"),
                new("Garage", "#64748b"),
                new("Yard & Exterior", "#16a34a"),
            ],
            [],
            null,
            BoardFeatureSettingsDto.MinimalChores,
            [new("Chore", "cleaning_services", "#0d9488", 0, IsDefault: true)],
            [
                new BoardTemplateAutomationDef(
                    Name: "Auto-assign completer on Done",
                    TriggerType: AutomationTriggerType.CardMovedToStage,
                    TriggerStage: ColumnStage.Done,
                    ActionType: AutomationActionType.AssignActorIfUnassigned
                ),
            ]
        ),
    ];

    public async Task<IReadOnlyList<BoardTemplateDto>> ListBoardTemplatesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var customEntities = await dbContext
            .BoardTemplates.AsNoTracking()
            .Where(t => t.OwnerId == userId)
            .ToListAsync(cancellationToken);

        var customDtos = customEntities
            .OrderByDescending(t => t.CreatedAt)
            .Select(MapBoardTemplate)
            .ToList();

        return [.. BuiltInTemplates, .. customDtos];
    }

    public async Task<BoardTemplateDto> SaveBoardAsTemplateAsync(
        Guid userId,
        Guid boardId,
        SaveBoardAsTemplateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Template name cannot be empty.",
                "Invalid template name"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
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
                .Include(b => b.Columns)
                .Include(b => b.Labels)
                .Include(b => b.CustomFields)
                .FirstOrDefaultAsync(b => b.Id == boardId, cancellationToken)
            ?? throw new NotFoundException($"Board '{boardId}' was not found.");

        var columns = board
            .Columns.Where(c => !c.IsArchived)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c => new BoardTemplateColumnDef(
                c.Title,
                c.Stage,
                c.Color,
                c.WipLimit,
                c.EnforceWipLimit
            ))
            .ToList();

        var labels = board
            .Labels.OrderBy(l => l.Position)
            .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(l => new BoardTemplateLabelDef(l.Name, l.Color))
            .ToList();

        var customFields = board
            .CustomFields.OrderBy(f => f.Position, StringComparer.Ordinal)
            .Select(f => new BoardTemplateCustomFieldDef(
                f.Name,
                f.FieldType,
                KanbanAccessHelper.DeserializeFieldOptions(f.OptionsJson),
                f.ShowOnCardFace
            ))
            .ToList();

        var entity = new BoardTemplate
        {
            Id = Guid.NewGuid(),
            OwnerId = userId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim(),
            Icon = board.Icon,
            AccentColor = board.AccentColor,
            BackgroundType = board.BackgroundType,
            DefaultCardDensity = board.DefaultCardDensity,
            ColumnsJson = JsonSerializer.Serialize(columns),
            LabelsJson = JsonSerializer.Serialize(labels),
            CustomFieldsJson = JsonSerializer.Serialize(customFields),
            FeatureSettingsJson = board.FeatureSettingsJson,
        };

        dbContext.BoardTemplates.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapBoardTemplate(entity);
    }

    public async Task<BoardDetailDto> CreateBoardFromTemplateAsync(
        Guid userId,
        CreateBoardFromTemplateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Board title cannot be empty.",
                "Invalid board title"
            );
        }

        if (request.FolderId.HasValue)
        {
            var folderExists = await dbContext
                .BoardFolders.AsNoTracking()
                .AnyAsync(
                    f => f.Id == request.FolderId.Value && f.OwnerId == userId,
                    cancellationToken
                );
            if (!folderExists)
            {
                throw new NotFoundException($"Folder '{request.FolderId.Value}' was not found.");
            }
        }

        var template = await ResolveBoardTemplateAsync(
            userId,
            request.TemplateKey,
            cancellationToken
        );
        var trimmedTitle = request.Title.Trim();
        var keyPrefix = KanbanAccessHelper.NormalizeOrDeriveKeyPrefix(
            request.KeyPrefix,
            trimmedTitle
        );

        var timeZoneId = await KanbanAccessHelper.ResolveInitialBoardTimeZoneIdAsync(
            dbContext,
            userId,
            request.TimeZoneId,
            cancellationToken
        );

        var board = new Board
        {
            Id = Guid.NewGuid(),
            Title = trimmedTitle,
            Description = template.Description,
            KeyPrefix = keyPrefix,
            NextCardNumber = 1,
            Icon = template.Icon,
            AccentColor = template.AccentColor,
            BackgroundType = template.BackgroundType,
            DefaultCardDensity = template.DefaultCardDensity,
            FeatureSettingsJson = BoardFeatureSettingsSerializer.Serialize(
                template.FeatureSettings
            ),
            TimeZoneId = timeZoneId,
            OwnerId = userId,
        };

        var membership = new BoardMember
        {
            Id = Guid.NewGuid(),
            BoardId = board.Id,
            UserId = userId,
            Role = BoardRole.Owner,
            IsFavorite = false,
            FolderId = request.FolderId,
        };

        dbContext.Boards.Add(board);
        dbContext.BoardMembers.Add(membership);

        var createdColumns = new List<BoardColumn>();
        if (template.Columns.Count > 0)
        {
            var keys = FractionalIndex.GenerateNKeysBetween(null, null, template.Columns.Count);
            for (var i = 0; i < template.Columns.Count; i++)
            {
                var col = template.Columns[i];
                var colEntity = new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Title = col.Title,
                    Position = keys[i],
                    Stage = col.Stage,
                    Color = col.Color,
                    WipLimit = col.WipLimit,
                    EnforceWipLimit = col.EnforceWipLimit,
                };
                createdColumns.Add(colEntity);
                dbContext.BoardColumns.Add(colEntity);
            }
        }

        if (template.WorkItemTypes is { Count: > 0 } templateTypes)
        {
            var witKeys = FractionalIndex.GenerateNKeysBetween(null, null, templateTypes.Count);
            for (var i = 0; i < templateTypes.Count; i++)
            {
                var wit = templateTypes[i];
                dbContext.WorkItemTypes.Add(
                    new WorkItemType
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        Name = wit.Name,
                        Icon = string.IsNullOrWhiteSpace(wit.Icon) ? "check_box" : wit.Icon.Trim(),
                        Color = string.IsNullOrWhiteSpace(wit.Color) ? "#2563eb" : wit.Color.Trim(),
                        HierarchyLevel = wit.HierarchyLevel,
                        IsDefault = wit.IsDefault,
                        Position = witKeys[i],
                    }
                );
            }

            dbContext.ProjectBoards.Add(
                ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(board.Id, createdColumns)
            );
        }
        else
        {
            dbContext.WorkItemTypes.AddRange(
                ProjectWorkflowDefaultsHelper.BuildDefaultWorkItemTypes(board.Id)
            );
            dbContext.ProjectBoards.Add(
                ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(board.Id, createdColumns)
            );
        }

        var seenLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var labelPos = 0;
        foreach (var label in template.Labels)
        {
            if (seenLabels.Add(label.Name))
            {
                dbContext.BoardLabels.Add(
                    new BoardLabel
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        Name = label.Name,
                        Color = label.Color,
                        Position = labelPos++,
                    }
                );
            }
        }

        if (template.CustomFields.Count > 0)
        {
            var fieldKeys = FractionalIndex.GenerateNKeysBetween(
                null,
                null,
                template.CustomFields.Count
            );
            var seenFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < template.CustomFields.Count; i++)
            {
                var field = template.CustomFields[i];
                if (!seenFields.Add(field.Name))
                {
                    continue;
                }

                dbContext.BoardCustomFields.Add(
                    new BoardCustomField
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        Name = field.Name,
                        FieldType = field.FieldType,
                        OptionsJson = JsonSerializer.Serialize(field.Options ?? []),
                        ShowOnCardFace = field.ShowOnCardFace,
                        Position = fieldKeys[i],
                    }
                );
            }
        }

        if (template.Automations is { Count: > 0 } templateAutomations)
        {
            foreach (var auto in templateAutomations)
            {
                dbContext.BoardAutomationRules.Add(
                    new BoardAutomationRule
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        Name = auto.Name,
                        IsEnabled = true,
                        TriggerType = auto.TriggerType,
                        TriggerStage = auto.TriggerStage,
                        ActionType = auto.ActionType,
                        ActionPriority = auto.ActionPriority,
                        ActionMessage = auto.ActionMessage,
                        ExecutionCount = 0,
                    }
                );
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await KanbanAccessHelper.LoadBoardDetailAsync(
            dbContext,
            userId,
            board.Id,
            includeArchivedCards: false,
            cancellationToken
        );
    }

    public async Task DeleteBoardTemplateAsync(
        Guid userId,
        Guid templateId,
        CancellationToken cancellationToken = default
    )
    {
        var template =
            await dbContext.BoardTemplates.FirstOrDefaultAsync(
                t => t.Id == templateId,
                cancellationToken
            ) ?? throw new NotFoundException($"Board template '{templateId}' was not found.");

        if (template.OwnerId != userId)
        {
            throw new ForbiddenException("You do not own this board template.");
        }

        dbContext.BoardTemplates.Remove(template);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CardTemplateDto>> ListCardTemplatesAsync(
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

        var templates = await dbContext
            .CardTemplates.AsNoTracking()
            .Where(t => t.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return templates
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(MapCardTemplate)
            .ToList();
    }

    public async Task<CardTemplateDto> CreateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        CreateCardTemplateRequest request,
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

        var (name, titlePattern, labelIds, checklists) = await ValidateCardTemplatePayloadAsync(
            boardId,
            request.Name,
            request.TitlePattern,
            request.LabelIds,
            request.Checklists,
            cancellationToken
        );

        var entity = new CardTemplate
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = name,
            TitlePattern = titlePattern,
            DescriptionMarkdown = string.IsNullOrWhiteSpace(request.DescriptionMarkdown)
                ? null
                : request.DescriptionMarkdown.Trim(),
            Priority = request.Priority,
            StoryPoints = request.StoryPoints,
            CoverColor = string.IsNullOrWhiteSpace(request.CoverColor)
                ? null
                : request.CoverColor.Trim(),
            LabelIdsJson = JsonSerializer.Serialize(labelIds),
            ChecklistsJson = JsonSerializer.Serialize(checklists),
        };

        dbContext.CardTemplates.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapCardTemplate(entity);
    }

    public async Task<CardTemplateDto> UpdateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
        UpdateCardTemplateRequest request,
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
            await dbContext.CardTemplates.FirstOrDefaultAsync(
                t => t.Id == templateId && t.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card template '{templateId}' was not found.");

        var (name, titlePattern, labelIds, checklists) = await ValidateCardTemplatePayloadAsync(
            boardId,
            request.Name,
            request.TitlePattern,
            request.LabelIds,
            request.Checklists,
            cancellationToken
        );

        entity.Name = name;
        entity.TitlePattern = titlePattern;
        entity.DescriptionMarkdown = string.IsNullOrWhiteSpace(request.DescriptionMarkdown)
            ? null
            : request.DescriptionMarkdown.Trim();
        entity.Priority = request.Priority;
        entity.StoryPoints = request.StoryPoints;
        entity.CoverColor = string.IsNullOrWhiteSpace(request.CoverColor)
            ? null
            : request.CoverColor.Trim();
        entity.LabelIdsJson = JsonSerializer.Serialize(labelIds);
        entity.ChecklistsJson = JsonSerializer.Serialize(checklists);

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapCardTemplate(entity);
    }

    public async Task DeleteCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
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
            await dbContext.CardTemplates.FirstOrDefaultAsync(
                t => t.Id == templateId && t.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card template '{templateId}' was not found.");

        var referencingRules = await dbContext
            .RecurringCardRules.Where(r => r.CardTemplateId == templateId)
            .ToListAsync(cancellationToken);
        foreach (var rule in referencingRules)
        {
            rule.CardTemplateId = null;
        }

        dbContext.CardTemplates.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<CardDetailDto> InstantiateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
        InstantiateCardTemplateRequest request,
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

        var template =
            await dbContext
                .CardTemplates.AsNoTracking()
                .FirstOrDefaultAsync(
                    t => t.Id == templateId && t.BoardId == boardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Card template '{templateId}' was not found.");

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
            var swimlaneExists = await dbContext
                .BoardSwimlanes.AsNoTracking()
                .AnyAsync(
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

        if (column.EnforceWipLimit && column.WipLimit.HasValue)
        {
            var activeCount = await dbContext.Cards.CountAsync(
                c => c.BoardId == boardId && c.ColumnId == column.Id && !c.IsArchived,
                cancellationToken
            );
            if (activeCount >= column.WipLimit.Value)
            {
                throw new DomainValidationException(
                    $"Column '{column.Title}' has reached its WIP limit of {column.WipLimit.Value}.",
                    "WIP limit reached"
                );
            }
        }

        var now = DateTimeOffset.UtcNow;
        var title = string.IsNullOrWhiteSpace(request.TitleOverride)
            ? KanbanAccessHelper.ExpandTitleTokens(template.TitlePattern, now)
            : request.TitleOverride.Trim();
        var position = await KanbanAccessHelper.NextCardPositionInColumnAsync(
            dbContext,
            boardId,
            column.Id,
            request.SwimlaneId,
            cancellationToken
        );

        var cardNumber = await KanbanAccessHelper.AllocateCardNumbersAsync(
            dbContext,
            boardId,
            1,
            cancellationToken
        );
        var cardKey = $"{board.KeyPrefix}-{cardNumber}";

        var card = new Card
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            ColumnId = column.Id,
            SwimlaneId = request.SwimlaneId,
            CardNumber = cardNumber,
            CardKey = cardKey,
            Title = title,
            DescriptionMarkdown = template.DescriptionMarkdown,
            Position = position,
            Priority = template.Priority,
            CompletedAt = column.Stage == ColumnStage.Done ? now : null,
            ColumnEnteredAt = now,
            StoryPoints = template.StoryPoints,
            CoverColor = template.CoverColor,
        };

        dbContext.Cards.Add(card);

        await KanbanAccessHelper.ApplyTemplateLabelsAndChecklistsAsync(
            dbContext,
            boardId,
            card.Id,
            DeserializeGuidList(template.LabelIdsJson),
            DeserializeChecklists(template.ChecklistsJson),
            cancellationToken
        );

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
                Summary = $"Created {cardKey} from template '{template.Name}'",
                OccurredAt = now,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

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

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardCreated,
            card.Id,
            userId,
            includePublicShare: true,
            detail: cardKey,
            cancellationToken
        );

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.CardCreated,
            $"Card {cardKey} created from template '{template.Name}'",
            new
            {
                cardId = card.Id,
                cardKey,
                title = card.Title,
            },
            cancellationToken
        );

        return await KanbanAccessHelper.LoadCardDetailAsync(dbContext, card.Id, cancellationToken);
    }

    private async Task<BoardTemplateDto> ResolveBoardTemplateAsync(
        Guid userId,
        string templateKey,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(templateKey))
        {
            throw new DomainValidationException(
                "Template key is required.",
                "Invalid template key"
            );
        }

        var trimmedKey = templateKey.Trim();
        var builtIn = BuiltInTemplates.FirstOrDefault(t =>
            string.Equals(t.TemplateKey, trimmedKey, StringComparison.OrdinalIgnoreCase)
        );
        if (builtIn is not null)
        {
            return builtIn;
        }

        if (
            trimmedKey.StartsWith(CustomPrefix, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(trimmedKey[CustomPrefix.Length..], out var customId)
        )
        {
            var custom = await dbContext
                .BoardTemplates.AsNoTracking()
                .FirstOrDefaultAsync(
                    t => t.Id == customId && t.OwnerId == userId,
                    cancellationToken
                );
            if (custom is not null)
            {
                return MapBoardTemplate(custom);
            }
        }

        throw new NotFoundException($"Board template '{trimmedKey}' was not found.");
    }

    private async Task<(
        string Name,
        string TitlePattern,
        IReadOnlyList<Guid> LabelIds,
        IReadOnlyList<CardTemplateChecklistDef> Checklists
    )> ValidateCardTemplatePayloadAsync(
        Guid boardId,
        string name,
        string titlePattern,
        IReadOnlyList<Guid>? labelIds,
        IReadOnlyList<CardTemplateChecklistDef>? checklists,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException(
                "Card template name cannot be empty.",
                "Invalid template name"
            );
        }

        if (string.IsNullOrWhiteSpace(titlePattern))
        {
            throw new DomainValidationException(
                "Card template title pattern cannot be empty.",
                "Invalid title pattern"
            );
        }

        var normalizedLabelIds = (labelIds ?? []).Distinct().ToList();
        if (normalizedLabelIds.Count > 0)
        {
            var matchingCount = await dbContext
                .BoardLabels.AsNoTracking()
                .CountAsync(
                    l => l.BoardId == boardId && normalizedLabelIds.Contains(l.Id),
                    cancellationToken
                );
            if (matchingCount != normalizedLabelIds.Count)
            {
                throw new DomainValidationException(
                    "One or more labels do not belong to this board.",
                    "Invalid template labels"
                );
            }
        }

        var normalizedChecklists = new List<CardTemplateChecklistDef>();
        foreach (var cl in checklists ?? [])
        {
            if (string.IsNullOrWhiteSpace(cl.Title))
            {
                throw new DomainValidationException(
                    "Checklist title in card template cannot be empty.",
                    "Invalid template checklist"
                );
            }

            var items = (cl.Items ?? [])
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item.Trim())
                .ToList();

            normalizedChecklists.Add(new CardTemplateChecklistDef(cl.Title.Trim(), items));
        }

        return (name.Trim(), titlePattern.Trim(), normalizedLabelIds, normalizedChecklists);
    }

    private static BoardTemplateDto MapBoardTemplate(BoardTemplate entity) =>
        new(
            $"{CustomPrefix}{entity.Id}",
            entity.Id,
            false,
            entity.Name,
            entity.Description,
            entity.Icon,
            entity.AccentColor,
            entity.BackgroundType,
            entity.DefaultCardDensity,
            DeserializeList<BoardTemplateColumnDef>(entity.ColumnsJson),
            DeserializeList<BoardTemplateLabelDef>(entity.LabelsJson),
            DeserializeList<BoardTemplateCustomFieldDef>(entity.CustomFieldsJson),
            entity.CreatedAt,
            BoardFeatureSettingsSerializer.Deserialize(entity.FeatureSettingsJson)
        );

    private static CardTemplateDto MapCardTemplate(CardTemplate entity) =>
        new(
            entity.Id,
            entity.BoardId,
            entity.Name,
            entity.TitlePattern,
            entity.DescriptionMarkdown,
            entity.Priority,
            entity.StoryPoints,
            entity.CoverColor,
            DeserializeGuidList(entity.LabelIdsJson),
            DeserializeChecklists(entity.ChecklistsJson),
            entity.CreatedAt,
            entity.ModifiedAt
        );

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

    private static IReadOnlyList<Guid> DeserializeGuidList(string json) =>
        DeserializeList<Guid>(json);

    private static IReadOnlyList<CardTemplateChecklistDef> DeserializeChecklists(string json) =>
        DeserializeList<CardTemplateChecklistDef>(json);
}
