using System.ComponentModel;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using App.Core.Templates;
using App.Core.Workspace;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

public sealed record CreateCardTreeChildSpec(
    string Title,
    string? DescriptionMarkdown = null,
    Guid? ColumnId = null,
    Guid? WorkItemTypeId = null,
    CardPriority Priority = CardPriority.None,
    decimal? StoryPoints = null,
    IReadOnlyList<Guid>? LabelIds = null,
    IReadOnlyList<Guid>? AssigneeIds = null,
    DateTimeOffset? DueDate = null
);

[McpServerToolType]
public sealed class WorkflowMcpTools(
    IBoardService boardService,
    ICardService cardService,
    ITemplateService templateService,
    IProjectWorkflowService projectWorkflowService,
    IBoardAutomationService automationService,
    IWorkspaceQueryService workspaceQueryService,
    ITimeTrackingService timeTrackingService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    private async Task<(Guid BoardId, Guid CardId)> ResolveBoardAndCardAsync(
        Guid? boardId,
        Guid? cardId,
        string? cardKey,
        CancellationToken cancellationToken
    )
    {
        if (boardId is Guid explicitBoardId && explicitBoardId != Guid.Empty)
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, explicitBoardId);

            if (cardId is Guid explicitCardId && explicitCardId != Guid.Empty)
            {
                return (explicitBoardId, explicitCardId);
            }

            if (!string.IsNullOrWhiteSpace(cardKey))
            {
                var found = await cardService.GetCardByKeyAsync(
                    CurrentUserId,
                    explicitBoardId,
                    cardKey.Trim(),
                    cancellationToken
                );
                return (explicitBoardId, found.Id);
            }

            throw new DomainValidationException(
                "Provide either cardId or cardKey to identify a card.",
                "Missing card identifier"
            );
        }

        if (string.IsNullOrWhiteSpace(cardKey))
        {
            throw new DomainValidationException(
                "Provide boardId (and cardId/cardKey) or a global cardKey (e.g. SLD-12).",
                "Missing card identifier"
            );
        }

        var normalizedKey = cardKey.Trim();
        var hits = await workspaceQueryService.SearchAsync(
            CurrentUserId,
            normalizedKey,
            boardId: null,
            limit: 25,
            cancellationToken
        );

        var allowedHits = McpAuthorizationGuard
            .FilterAllowedBoards(userContext, hits.Cards, c => c.BoardId)
            .Where(c => string.Equals(c.CardKey, normalizedKey, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (allowedHits.Count == 0)
        {
            throw new NotFoundException($"Card '{normalizedKey}' was not found.");
        }

        if (allowedHits.Count > 1)
        {
            throw new DomainValidationException(
                $"Multiple accessible boards contain card key '{normalizedKey}'. Specify boardId.",
                "Ambiguous cardKey"
            );
        }

        McpAuthorizationGuard.RequireBoardAllowed(userContext, allowedHits[0].BoardId);
        return (allowedHits[0].BoardId, allowedHits[0].CardId);
    }

    [McpServerTool(
        Name = "get_board_schema",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch lightweight board configuration schema (columns, swimlanes, labels, work item types, project boards, members, custom fields, saved views, and card templates) without loading all cards."
    )]
    public Task<CallToolResult> GetBoardSchemaAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                includeArchivedCards: false,
                cancellationToken
            );
            var templates = await templateService.ListCardTemplatesAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );

            return new
            {
                board.Id,
                board.Title,
                board.Description,
                board.KeyPrefix,
                board.Icon,
                board.AccentColor,
                board.DefaultCardDensity,
                board.TimeZoneId,
                board.FeatureSettings,
                board.Role,
                board.Members,
                board.Columns,
                board.Swimlanes,
                board.Labels,
                board.WorkItemTypes,
                board.ProjectBoards,
                board.CustomFields,
                board.SavedViews,
                board.ColumnCardCounts,
                cardTemplates = templates,
            };
        });

    [McpServerTool(
        Name = "query_cards",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Search and filter cards within a board by text, column, stage, priority, label, assignee, work item type, parent, blocked/flagged/overdue state, with pagination."
    )]
    public Task<CallToolResult> QueryCardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Optional keyword match on cardKey or title")] string? search = null,
        [Description("Optional column ID filter")] Guid? columnId = null,
        [Description("Optional semantic stage filter (Backlog, Active, Done)")]
            ColumnStage? stage = null,
        [Description("Optional priority filter")] CardPriority? priority = null,
        [Description("Optional label ID filter")] Guid? labelId = null,
        [Description("Optional assignee user ID filter")] Guid? assigneeId = null,
        [Description("Optional work item type ID filter")] Guid? workItemTypeId = null,
        [Description("Optional parent Epic/Card ID filter")] Guid? parentCardId = null,
        [Description("Optional blocked state filter")] bool? isBlocked = null,
        [Description("Optional flagged state filter")] bool? isFlagged = null,
        [Description("Optional overdue state filter")] bool? isOverdue = null,
        [Description("Include archived cards (default false)")] bool includeArchived = false,
        [Description("Max cards to return (1-200, default 50)")] int limit = 50,
        [Description("Pagination offset (default 0)")] int offset = 0,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                includeArchived,
                cancellationToken
            );

            var columnsById = board.Columns.ToDictionary(c => c.Id);
            var columnOrder = board
                .Columns.Select((c, idx) => (c.Id, idx))
                .ToDictionary(x => x.Id, x => x.idx);
            var localToday = DateOnly.FromDateTime(DateTime.UtcNow);
            var trimmedSearch = search?.Trim();

            var filtered = board
                .Cards.Where(c => includeArchived || !c.IsArchived)
                .Where(c =>
                    string.IsNullOrWhiteSpace(trimmedSearch)
                    || c.CardKey.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase)
                    || c.Title.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase)
                )
                .Where(c => columnId is null || c.ColumnId == columnId.Value)
                .Where(c =>
                    stage is null
                    || (
                        columnsById.TryGetValue(c.ColumnId, out var col) && col.Stage == stage.Value
                    )
                )
                .Where(c => priority is null || c.Priority == priority.Value)
                .Where(c => labelId is null || c.LabelIds.Contains(labelId.Value))
                .Where(c =>
                    assigneeId is null || c.Assignees.Any(a => a.UserId == assigneeId.Value)
                )
                .Where(c => workItemTypeId is null || c.WorkItemTypeId == workItemTypeId.Value)
                .Where(c => parentCardId is null || c.ParentCardId == parentCardId.Value)
                .Where(c => isBlocked is null || c.IsBlocked == isBlocked.Value)
                .Where(c => isFlagged is null || c.IsFlagged == isFlagged.Value)
                .Where(c =>
                    isOverdue is null
                    || (
                        CardDueDateHelper.IsOverdue(c.DueDate, localToday)
                        && (
                            !columnsById.TryGetValue(c.ColumnId, out var col)
                            || col.Stage != ColumnStage.Done
                        )
                    ) == isOverdue.Value
                )
                .OrderBy(c => columnOrder.GetValueOrDefault(c.ColumnId, int.MaxValue))
                .ThenBy(c => c.Position, StringComparer.Ordinal)
                .ThenBy(c => c.CardNumber)
                .ToList();

            var safeLimit = Math.Clamp(limit, 1, 200);
            var safeOffset = Math.Max(0, offset);
            var page = filtered.Skip(safeOffset).Take(safeLimit).ToList();

            return new
            {
                totalCount = filtered.Count,
                limit = safeLimit,
                offset = safeOffset,
                cards = page,
            };
        });

    [McpServerTool(
        Name = "create_card_tree",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description(
        "Atomically create a parent Epic/Story card together with linked child cards under it (rolls back all created cards if any child fails)."
    )]
    public Task<CallToolResult> CreateCardTreeAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Default column ID for the parent and children (Guid)")] Guid columnId,
        [Description("Parent card title (max 300 chars)")] string title,
        [Description("Optional parent Markdown description")] string? descriptionMarkdown = null,
        [Description("Optional parent Work Item Type ID (Guid)")] Guid? workItemTypeId = null,
        [Description("Optional parent priority")] CardPriority priority = CardPriority.None,
        [Description("Optional parent story points")] decimal? storyPoints = null,
        [Description("Optional child card specifications")]
            IReadOnlyList<CreateCardTreeChildSpec>? children = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Parent card title cannot be empty.",
                    "Invalid title"
                );
            }

            var createdIds = new List<Guid>();
            try
            {
                var parent = await cardService.CreateCardAsync(
                    CurrentUserId,
                    boardId,
                    new CreateCardRequest(
                        columnId,
                        Title: title.Trim(),
                        DescriptionMarkdown: descriptionMarkdown,
                        Priority: priority,
                        StoryPoints: storyPoints,
                        WorkItemTypeId: workItemTypeId
                    ),
                    cancellationToken
                );
                createdIds.Add(parent.Id);

                var createdChildren = new List<CardDetailDto>();
                if (children is { Count: > 0 })
                {
                    foreach (var spec in children)
                    {
                        if (string.IsNullOrWhiteSpace(spec.Title))
                        {
                            throw new DomainValidationException(
                                "Every child card in create_card_tree must have a non-empty title.",
                                "Invalid child title"
                            );
                        }

                        var child = await cardService.CreateCardAsync(
                            CurrentUserId,
                            boardId,
                            new CreateCardRequest(
                                spec.ColumnId ?? columnId,
                                Title: spec.Title.Trim(),
                                DescriptionMarkdown: spec.DescriptionMarkdown,
                                Priority: spec.Priority,
                                DueDate: spec.DueDate,
                                StoryPoints: spec.StoryPoints,
                                LabelIds: spec.LabelIds,
                                AssigneeIds: spec.AssigneeIds,
                                WorkItemTypeId: spec.WorkItemTypeId,
                                ParentCardId: parent.Id
                            ),
                            cancellationToken
                        );
                        createdIds.Add(child.Id);
                        createdChildren.Add(child);
                    }
                }

                return new { parent, children = createdChildren };
            }
            catch
            {
                for (var i = createdIds.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        await cardService.DeleteCardPermanentlyAsync(
                            CurrentUserId,
                            boardId,
                            createdIds[i],
                            CancellationToken.None
                        );
                    }
                    catch
                    {
                        // Best-effort compensation cleanup.
                    }
                }

                throw;
            }
        });

    [McpServerTool(
        Name = "claim_next_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description(
        "Autonomously claim the highest-priority unassigned, unblocked backlog card on a board, move it to Active, assign it to the caller, and optionally start the timer."
    )]
    public Task<CallToolResult> ClaimNextCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Optional source column ID (defaults to all active Backlog columns)")]
            Guid? sourceColumnId = null,
        [Description("Optional target Active column ID (defaults to first Active column)")]
            Guid? targetActiveColumnId = null,
        [Description("Optional work item type filter (Guid)")] Guid? workItemTypeId = null,
        [Description("Start a work timer immediately after claiming (default false)")]
            bool startTimer = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                includeArchivedCards: false,
                cancellationToken
            );

            var sourceColIds = sourceColumnId.HasValue
                ? [sourceColumnId.Value]
                : board
                    .Columns.Where(c => !c.IsArchived && c.Stage == ColumnStage.Backlog)
                    .Select(c => c.Id)
                    .ToHashSet();

            var targetCol =
                (
                    targetActiveColumnId.HasValue
                        ? board.Columns.FirstOrDefault(c =>
                            !c.IsArchived && c.Id == targetActiveColumnId.Value
                        )
                        : board
                            .Columns.Where(c => !c.IsArchived && c.Stage == ColumnStage.Active)
                            .OrderBy(c => c.Position, StringComparer.Ordinal)
                            .FirstOrDefault()
                )
                ?? throw new DomainValidationException(
                    "No active target column found on this board.",
                    "Missing Active column"
                );

            var candidate = board
                .Cards.Where(c =>
                    !c.IsArchived
                    && !c.IsBlocked
                    && c.Assignees.Count == 0
                    && sourceColIds.Contains(c.ColumnId)
                    && (workItemTypeId is null || c.WorkItemTypeId == workItemTypeId.Value)
                )
                .OrderByDescending(c => c.Priority)
                .ThenBy(c => c.DueDate ?? DateTimeOffset.MaxValue)
                .ThenBy(c => c.Position, StringComparer.Ordinal)
                .ThenBy(c => c.CardNumber)
                .FirstOrDefault();

            if (candidate is null)
            {
                return (object)
                    new
                    {
                        claimed = false,
                        message = "No eligible unassigned, unblocked card found to claim.",
                    };
            }

            if (candidate.ColumnId != targetCol.Id)
            {
                await cardService.MoveCardAsync(
                    CurrentUserId,
                    boardId,
                    candidate.Id,
                    new MoveCardRequest(targetCol.Id),
                    cancellationToken
                );
            }

            var detail = await cardService.GetCardAsync(
                CurrentUserId,
                boardId,
                candidate.Id,
                cancellationToken
            );

            var nextAssignees = detail
                .Assignees.Select(a => a.UserId)
                .Append(CurrentUserId)
                .Distinct()
                .ToList();

            var updated = await cardService.UpdateCardAsync(
                CurrentUserId,
                boardId,
                candidate.Id,
                new UpdateCardRequest(
                    detail.Title,
                    detail.DescriptionMarkdown,
                    detail.Priority,
                    detail.StartDate,
                    detail.DueDate,
                    detail.StoryPoints,
                    detail.CoverColor,
                    detail.LabelIds,
                    nextAssignees,
                    detail.WorkItemTypeId,
                    detail.ParentCardId,
                    false,
                    detail.RecurrenceFrequency,
                    detail.RecurrenceIntervalDays,
                    detail.RecurrenceMode,
                    detail.RecurrenceTargetColumnId,
                    detail.RecurrenceResetChecklists,
                    detail.Resolution,
                    false,
                    detail.RecurrenceIntervalUnit,
                    detail.RecurrenceIntervalValue,
                    detail.RecurrenceDaysOfWeek,
                    detail.RecurrenceDayOfMonth,
                    detail.RecurrenceRequeueImmediately,
                    detail.RecurrenceMonthlyPattern,
                    detail.RecurrenceMonthlyOrdinal,
                    detail.RecurrenceMonthlyDayType,
                    detail.EstimatedMinutes,
                    false
                ),
                cancellationToken
            );

            object? startedTimer = null;
            if (startTimer)
            {
                startedTimer = await timeTrackingService.StartTimerAsync(
                    CurrentUserId,
                    boardId,
                    candidate.Id,
                    new StartTimerRequest("Claimed via MCP"),
                    cancellationToken
                );
            }

            return new
            {
                claimed = true,
                card = updated,
                startedTimer,
            };
        });

    [McpServerTool(
        Name = "set_card_flag",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Flag or unflag a card with an optional note (resolves global cardKey).")]
    public Task<CallToolResult> SetCardFlagAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        [Description("Flagged state (default true)")] bool isFlagged = true,
        [Description("Optional flag note Markdown")] string? flagNote = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await cardService.SetCardFlagAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new SetCardFlagRequest(isFlagged, flagNote),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "requeue_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Trigger immediate recurring requeue on a recurring card.")]
    public Task<CallToolResult> RequeueCardAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await cardService.RequeueCardNowAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "bulk_edit_cards",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description(
        "Apply combined partial property updates (column, priority, work item type, parent, due date, labels, assignees, flag/unflag via actions) across multiple cards on a board."
    )]
    public Task<CallToolResult> BulkEditCardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("List of card IDs to edit")] IReadOnlyList<Guid> cardIds,
        [Description("Optional target column ID")] Guid? targetColumnId = null,
        [Description("Optional updated priority")] CardPriority? priority = null,
        [Description("Optional updated Work Item Type ID")] Guid? workItemTypeId = null,
        [Description("Set true to update/clear parentCardId")] bool updateParentCard = false,
        [Description("Optional parent card ID (null when clearing)")] Guid? parentCardId = null,
        [Description("Set true to update/clear dueDate")] bool updateDueDate = false,
        [Description("Optional due date (ISO 8601; null when clearing)")]
            DateTimeOffset? dueDate = null,
        [Description("Optional label ID to add")] Guid? addLabelId = null,
        [Description("Optional label ID to remove")] Guid? removeLabelId = null,
        [Description("Optional user ID to assign")] Guid? addAssigneeId = null,
        [Description("Optional user ID to unassign")] Guid? removeAssigneeId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            return await cardService.BulkEditCardsAsync(
                CurrentUserId,
                boardId,
                new BulkEditCardsRequest(
                    cardIds,
                    UpdateColumn: targetColumnId.HasValue,
                    TargetColumnId: targetColumnId,
                    UpdateWorkItemType: workItemTypeId.HasValue,
                    WorkItemTypeId: workItemTypeId,
                    UpdateParentCard: updateParentCard,
                    ParentCardId: parentCardId,
                    UpdatePriority: priority.HasValue,
                    Priority: priority ?? CardPriority.None,
                    UpdateDueDate: updateDueDate,
                    DueDate: dueDate,
                    AddLabelIds: addLabelId.HasValue ? [addLabelId.Value] : null,
                    RemoveLabelIds: removeLabelId.HasValue ? [removeLabelId.Value] : null,
                    AddAssigneeIds: addAssigneeId.HasValue ? [addAssigneeId.Value] : null,
                    RemoveAssigneeIds: removeAssigneeId.HasValue ? [removeAssigneeId.Value] : null
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "list_card_templates",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List reusable card templates defined on a board.")]
    public Task<CallToolResult> ListCardTemplatesAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await templateService.ListCardTemplatesAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "apply_card_template",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Instantiate a board card template into a column as a new card.")]
    public Task<CallToolResult> ApplyCardTemplateAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card template unique ID (Guid)")] Guid templateId,
        [Description("Target column ID (Guid)")] Guid columnId,
        [Description("Optional title override")] string? titleOverride = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await templateService.InstantiateCardTemplateAsync(
                CurrentUserId,
                boardId,
                templateId,
                new InstantiateCardTemplateRequest(columnId, TitleOverride: titleOverride),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "list_work_item_types",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List Work Item Types and allowed status mappings configured on a board.")]
    public Task<CallToolResult> ListWorkItemTypesAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await projectWorkflowService.ListWorkItemTypesAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "list_project_boards",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List sub-boards / specialized workflow views configured on a board.")]
    public Task<CallToolResult> ListProjectBoardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await projectWorkflowService.ListProjectBoardsAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "list_automations",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List automation rules configured on a board.")]
    public Task<CallToolResult> ListAutomationsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await automationService.ListRulesAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "list_automation_executions",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List recent automation rule execution logs on a board.")]
    public Task<CallToolResult> ListAutomationExecutionsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Max log records to return (1-200, default 25)")] int limit = 25,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await automationService.ListExecutionsAsync(
                CurrentUserId,
                boardId,
                limit,
                cancellationToken
            );
        });
}
