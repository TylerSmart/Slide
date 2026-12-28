using System.ComponentModel;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using App.Core.Workspace;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerToolType]
public sealed class CardMcpTools(
    ICardService cardService,
    ICardCollaborationService collaborationService,
    ICustomFieldService customFieldService,
    ITimeTrackingService timeTrackingService,
    IWorkspaceQueryService workspaceQueryService,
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
                $"Multiple accessible boards contain card key '{normalizedKey}'. Specify boardId to disambiguate.",
                "Ambiguous cardKey"
            );
        }

        McpAuthorizationGuard.RequireBoardAllowed(userContext, allowedHits[0].BoardId);
        return (allowedHits[0].BoardId, allowedHits[0].CardId);
    }

    [McpServerTool(
        Name = "get_card",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch complete details of a card by cardId or global cardKey (checklists, comments, activities, attachments, links, custom fields, time entries)."
    )]
    public Task<CallToolResult> GetCardAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await cardService.GetCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "create_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Create a new card in a specified board column.")]
    public Task<CallToolResult> CreateCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Target column ID (Guid)")] Guid columnId,
        [Description("Card title (max 300 chars)")] string title,
        [Description("Optional Markdown description")] string? descriptionMarkdown = null,
        [Description("Optional swimlane ID (Guid)")] Guid? swimlaneId = null,
        [Description("Priority: None, Low, Medium, High, Urgent")]
            CardPriority priority = CardPriority.None,
        [Description("Optional ISO start date")] DateTimeOffset? startDate = null,
        [Description("Optional ISO due date")] DateTimeOffset? dueDate = null,
        [Description("Optional story points estimate (0-9999)")] decimal? storyPoints = null,
        [Description("Optional hex cover color")] string? coverColor = null,
        [Description("Optional label IDs")] IReadOnlyList<Guid>? labelIds = null,
        [Description("Optional assignee user IDs")] IReadOnlyList<Guid>? assigneeIds = null,
        [Description("Insert at top of column when true")] bool insertAtTop = false,
        [Description("Optional Work Item Type ID (Guid)")] Guid? workItemTypeId = null,
        [Description("Optional parent Epic/Card ID (Guid)")] Guid? parentCardId = null,
        [Description("Optional estimated minutes (0-100000)")] int? estimatedMinutes = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException("Card title cannot be empty.", "Invalid title");
            }

            return await cardService.CreateCardAsync(
                CurrentUserId,
                boardId,
                new CreateCardRequest(
                    columnId,
                    swimlaneId,
                    title.Trim(),
                    descriptionMarkdown,
                    priority,
                    startDate,
                    dueDate,
                    storyPoints,
                    coverColor,
                    labelIds,
                    assigneeIds,
                    insertAtTop,
                    workItemTypeId,
                    parentCardId,
                    EstimatedMinutes: estimatedMinutes
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Partially update card properties by cardId or cardKey while preserving unspecified fields."
    )]
    public Task<CallToolResult> UpdateCardAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Optional updated title")] string? title = null,
        [Description("Optional updated Markdown description")] string? descriptionMarkdown = null,
        [Description("Clear existing description when true")] bool clearDescription = false,
        [Description("Optional updated priority")] CardPriority? priority = null,
        [Description("Optional updated start date")] DateTimeOffset? startDate = null,
        [Description("Clear start date when true")] bool clearStartDate = false,
        [Description("Optional updated due date")] DateTimeOffset? dueDate = null,
        [Description("Clear due date when true")] bool clearDueDate = false,
        [Description("Optional updated story points")] decimal? storyPoints = null,
        [Description("Clear story points when true")] bool clearStoryPoints = false,
        [Description("Optional updated cover color")] string? coverColor = null,
        [Description("Clear cover color when true")] bool clearCoverColor = false,
        [Description("Optional full replacement list of label IDs")]
            IReadOnlyList<Guid>? labelIds = null,
        [Description("Optional full replacement list of assignee user IDs")]
            IReadOnlyList<Guid>? assigneeIds = null,
        [Description("Optional updated Work Item Type ID (Guid)")] Guid? workItemTypeId = null,
        [Description("Optional updated parent Epic/Card ID (Guid)")] Guid? parentCardId = null,
        [Description("Clear parent card link when true")] bool clearParentCard = false,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        [Description("Optional updated estimated minutes (0-100000)")] int? estimatedMinutes = null,
        [Description("Clear estimated minutes when true")] bool clearEstimatedMinutes = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);

            if (title is not null && string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Card title cannot be whitespace.",
                    "Invalid title"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            var existing = await cardService.GetCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );

            return await cardService.UpdateCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new UpdateCardRequest(
                    string.IsNullOrWhiteSpace(title) ? existing.Title : title.Trim(),
                    clearDescription ? null : (descriptionMarkdown ?? existing.DescriptionMarkdown),
                    priority ?? existing.Priority,
                    clearStartDate ? null : (startDate ?? existing.StartDate),
                    clearDueDate ? null : (dueDate ?? existing.DueDate),
                    clearStoryPoints ? null : (storyPoints ?? existing.StoryPoints),
                    clearCoverColor ? null : (coverColor ?? existing.CoverColor),
                    labelIds ?? existing.LabelIds,
                    assigneeIds ?? existing.Assignees.Select(a => a.UserId).ToList(),
                    workItemTypeId,
                    parentCardId,
                    clearParentCard,
                    existing.RecurrenceFrequency,
                    existing.RecurrenceIntervalDays,
                    existing.RecurrenceMode,
                    existing.RecurrenceTargetColumnId,
                    existing.RecurrenceResetChecklists,
                    existing.Resolution,
                    UpdateResolution: false,
                    existing.RecurrenceIntervalUnit,
                    existing.RecurrenceIntervalValue,
                    existing.RecurrenceDaysOfWeek,
                    existing.RecurrenceDayOfMonth,
                    existing.RecurrenceRequeueImmediately,
                    existing.RecurrenceMonthlyPattern,
                    existing.RecurrenceMonthlyOrdinal,
                    existing.RecurrenceMonthlyDayType,
                    EstimatedMinutes: clearEstimatedMinutes
                        ? null
                        : (estimatedMinutes ?? existing.EstimatedMinutes),
                    UpdateEstimatedMinutes: clearEstimatedMinutes || estimatedMinutes.HasValue
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "move_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Move a card (by cardId or global cardKey) to a target column, optional swimlane, or relative card position (evaluates board automation rules)."
    )]
    public Task<CallToolResult> MoveCardAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Target column ID (Guid)")] Guid? targetColumnId = null,
        [Description("Optional target swimlane ID (Guid)")] Guid? targetSwimlaneId = null,
        [Description("Optional preceding card ID for ordering")] Guid? beforeCardId = null,
        [Description("Optional following card ID for ordering")] Guid? afterCardId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        [Description("Optional resolution when moving to Done (e.g. Done, Won't Do, Duplicate)")]
            string? resolution = null,
        [Description("Optional closing comment Markdown when moving to Done")]
            string? closingCommentMarkdown = null,
        [Description("Optional duplicate target card ID when resolution is Duplicate")]
            Guid? duplicateOfCardId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (targetColumnId is not Guid colId || colId == Guid.Empty)
            {
                throw new DomainValidationException(
                    "targetColumnId is required.",
                    "Missing target column"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await cardService.MoveCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new MoveCardRequest(
                    colId,
                    targetSwimlaneId,
                    beforeCardId,
                    afterCardId,
                    resolution,
                    closingCommentMarkdown,
                    duplicateOfCardId
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "archive_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Archive an active card by cardId or cardKey.")]
    public Task<CallToolResult> ArchiveCardAsync(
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
            return await cardService.ArchiveCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "restore_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Restore an archived card back onto its board.")]
    public Task<CallToolResult> RestoreCardAsync(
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
            return await cardService.RestoreCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_card",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Permanently delete a card and its checklists, comments, and attachments.")]
    public Task<CallToolResult> DeleteCardAsync(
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
            await cardService.DeleteCardPermanentlyAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId = resolvedBoardId,
                cardId = resolvedCardId,
            };
        });

    [McpServerTool(
        Name = "bulk_update_cards",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description(
        "Apply a batch action across multiple cards on a board (MoveToColumn, SetPriority, AddLabel, RemoveLabel, AddAssignee, RemoveAssignee, Archive, Delete, SetDueDate)."
    )]
    public Task<CallToolResult> BulkUpdateCardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("List of card IDs to update")] IReadOnlyList<Guid> cardIds,
        [Description("Bulk action type")] BulkCardActionType action,
        [Description("Target column ID for MoveToColumn")] Guid? targetColumnId = null,
        [Description("Optional target swimlane ID for MoveToColumn")] Guid? targetSwimlaneId = null,
        [Description("Priority value for SetPriority")] CardPriority? priority = null,
        [Description("Label ID for AddLabel/RemoveLabel")] Guid? labelId = null,
        [Description("User ID for AddAssignee/RemoveAssignee")] Guid? assigneeUserId = null,
        [Description("Due date (ISO 8601) for SetDueDate; omit or null to clear")]
            DateTimeOffset? dueDate = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await cardService.BulkActionAsync(
                CurrentUserId,
                boardId,
                new BulkCardActionRequest(
                    cardIds,
                    action,
                    targetColumnId,
                    targetSwimlaneId,
                    priority,
                    labelId,
                    assigneeUserId,
                    DueDate: dueDate
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "create_checklist",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Add a named checklist to a card (by cardId or global cardKey).")]
    public Task<CallToolResult> CreateChecklistAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Checklist title (max 160 chars)")] string? title = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Checklist title cannot be empty.",
                    "Invalid title"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            return await cardService.CreateChecklistAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new CreateChecklistRequest(title.Trim()),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_checklist",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Delete a checklist and its items from a card.")]
    public Task<CallToolResult> DeleteChecklistAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Checklist unique ID (Guid)")] Guid? checklistId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (checklistId is not Guid clId || clId == Guid.Empty)
            {
                throw new DomainValidationException(
                    "checklistId is required.",
                    "Missing checklistId"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            await cardService.DeleteChecklistAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                clId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId = resolvedBoardId,
                cardId = resolvedCardId,
                checklistId = clId,
            };
        });

    [McpServerTool(
        Name = "add_checklist_item",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Append a new item to an existing checklist on a card.")]
    public Task<CallToolResult> AddChecklistItemAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Checklist unique ID (Guid)")] Guid? checklistId = null,
        [Description("Item title (max 300 chars)")] string? title = null,
        [Description("Optional ISO due date")] DateTimeOffset? dueDate = null,
        [Description("Optional assignee user ID")] Guid? assigneeId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (checklistId is not Guid clId || clId == Guid.Empty)
            {
                throw new DomainValidationException(
                    "checklistId is required.",
                    "Missing checklistId"
                );
            }
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Checklist item title cannot be empty.",
                    "Invalid title"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            return await cardService.CreateChecklistItemAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                clId,
                new CreateChecklistItemRequest(title.Trim(), dueDate, assigneeId),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_checklist_item",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Update or toggle completion of a checklist item while preserving unspecified fields."
    )]
    public Task<CallToolResult> UpdateChecklistItemAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Checklist unique ID (Guid)")] Guid? checklistId = null,
        [Description("Checklist item unique ID (Guid)")] Guid? itemId = null,
        [Description("Optional updated item title")] string? title = null,
        [Description("Optional completion state")] bool? isCompleted = null,
        [Description("Optional ISO due date")] DateTimeOffset? dueDate = null,
        [Description("Clear due date when true")] bool clearDueDate = false,
        [Description("Optional assignee user ID")] Guid? assigneeId = null,
        [Description("Clear assignee when true")] bool clearAssignee = false,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (checklistId is not Guid clId || clId == Guid.Empty)
            {
                throw new DomainValidationException(
                    "checklistId is required.",
                    "Missing checklistId"
                );
            }
            if (itemId is not Guid targetItemId || targetItemId == Guid.Empty)
            {
                throw new DomainValidationException("itemId is required.", "Missing itemId");
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            var card = await cardService.GetCardAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cancellationToken
            );
            var checklist =
                card.Checklists.FirstOrDefault(cl => cl.Id == clId)
                ?? throw new NotFoundException(
                    $"Checklist '{clId}' was not found on card '{resolvedCardId}'."
                );
            var existingItem =
                checklist.Items.FirstOrDefault(i => i.Id == targetItemId)
                ?? throw new NotFoundException(
                    $"Checklist item '{targetItemId}' was not found in checklist '{clId}'."
                );

            return await cardService.UpdateChecklistItemAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                clId,
                targetItemId,
                new UpdateChecklistItemRequest(
                    string.IsNullOrWhiteSpace(title) ? existingItem.Title : title.Trim(),
                    isCompleted ?? existingItem.IsCompleted,
                    clearDueDate ? null : (dueDate ?? existingItem.DueDate),
                    clearAssignee ? null : (assigneeId ?? existingItem.AssigneeId)
                ),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_checklist_item",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Delete an item from a card checklist.")]
    public Task<CallToolResult> DeleteChecklistItemAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Checklist unique ID (Guid)")] Guid? checklistId = null,
        [Description("Checklist item unique ID (Guid)")] Guid? itemId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (checklistId is not Guid clId || clId == Guid.Empty)
            {
                throw new DomainValidationException(
                    "checklistId is required.",
                    "Missing checklistId"
                );
            }
            if (itemId is not Guid targetItemId || targetItemId == Guid.Empty)
            {
                throw new DomainValidationException("itemId is required.", "Missing itemId");
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            await cardService.DeleteChecklistItemAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                clId,
                targetItemId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId = resolvedBoardId,
                cardId = resolvedCardId,
                checklistId = clId,
                itemId = targetItemId,
            };
        });

    [McpServerTool(
        Name = "add_comment",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Post a Markdown comment on a card (supports @username mentions).")]
    public Task<CallToolResult> AddCommentAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Comment Markdown body")] string? bodyMarkdown = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (string.IsNullOrWhiteSpace(bodyMarkdown))
            {
                throw new DomainValidationException(
                    "Comment body cannot be empty.",
                    "Invalid comment"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            return await cardService.CreateCommentAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new CreateCommentRequest(bodyMarkdown.Trim()),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "update_comment",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Edit an existing comment on a card.")]
    public Task<CallToolResult> UpdateCommentAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Comment unique ID (Guid)")] Guid? commentId = null,
        [Description("Updated Markdown body")] string? bodyMarkdown = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (commentId is not Guid cId || cId == Guid.Empty)
            {
                throw new DomainValidationException("commentId is required.", "Missing commentId");
            }
            if (string.IsNullOrWhiteSpace(bodyMarkdown))
            {
                throw new DomainValidationException(
                    "Comment body cannot be empty.",
                    "Invalid comment"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );

            return await cardService.UpdateCommentAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cId,
                new UpdateCommentRequest(bodyMarkdown.Trim()),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "delete_comment",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Delete a comment from a card.")]
    public Task<CallToolResult> DeleteCommentAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Comment unique ID (Guid)")] Guid? commentId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (commentId is not Guid cId || cId == Guid.Empty)
            {
                throw new DomainValidationException("commentId is required.", "Missing commentId");
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            await cardService.DeleteCommentAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                cId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId = resolvedBoardId,
                cardId = resolvedCardId,
                commentId = cId,
            };
        });

    [McpServerTool(
        Name = "link_cards",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description(
        "Link two cards with a dependency or relationship (Blocks, BlockedBy, RelatedTo, ParentOf, SubCardOf), including cross-board links."
    )]
    public Task<CallToolResult> LinkCardsAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Source card unique ID (Guid)")] Guid? cardId = null,
        [Description("Target card unique ID (Guid)")] Guid? targetCardId = null,
        [Description("Link direction (default Blocks)")]
            CardLinkDirection direction = CardLinkDirection.Blocks,
        [Description("Source card key (e.g. SLD-12) when cardId is omitted")]
            string? cardKey = null,
        [Description("Target card key (e.g. SLD-15) when targetCardId is omitted")]
            string? targetCardKey = null,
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

            Guid resolvedTargetId;
            if (targetCardId is Guid tId && tId != Guid.Empty)
            {
                resolvedTargetId = tId;
            }
            else if (!string.IsNullOrWhiteSpace(targetCardKey))
            {
                var (_, foundTargetId) = await ResolveBoardAndCardAsync(
                    null,
                    null,
                    targetCardKey,
                    cancellationToken
                );
                resolvedTargetId = foundTargetId;
            }
            else
            {
                throw new DomainValidationException(
                    "Provide targetCardId or targetCardKey.",
                    "Missing target card"
                );
            }

            return await collaborationService.CreateLinkAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new CreateCardLinkRequest(resolvedTargetId, direction),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "unlink_cards",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Remove an existing dependency or relationship link between cards.")]
    public Task<CallToolResult> UnlinkCardsAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Link unique ID (Guid)")] Guid? linkId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (linkId is not Guid targetLinkId || targetLinkId == Guid.Empty)
            {
                throw new DomainValidationException("linkId is required.", "Missing linkId");
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            await collaborationService.DeleteLinkAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                targetLinkId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId = resolvedBoardId,
                cardId = resolvedCardId,
                linkId = targetLinkId,
            };
        });

    [McpServerTool(
        Name = "list_custom_fields",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("List all custom field definitions configured on a board.")]
    public Task<CallToolResult> ListCustomFieldsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            return await customFieldService.ListFieldsAsync(
                CurrentUserId,
                boardId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "create_custom_field",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Create a new typed custom field definition on a board (Owner required).")]
    public Task<CallToolResult> CreateCustomFieldAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Field name (max 80 chars)")] string name,
        [Description("Field type: Text, Number, Dropdown, Date, Checkbox, Url")]
            CustomFieldType fieldType,
        [Description("Dropdown option values when fieldType is Dropdown")]
            IReadOnlyList<string>? options = null,
        [Description("Show value on board card face when true")] bool showOnCardFace = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new DomainValidationException(
                    "Custom field name cannot be empty.",
                    "Invalid name"
                );
            }

            return await customFieldService.CreateFieldAsync(
                CurrentUserId,
                boardId,
                new CreateBoardCustomFieldRequest(name.Trim(), fieldType, options, showOnCardFace),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "set_card_custom_fields",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Set custom field values on a card (by cardId or global cardKey).")]
    public Task<CallToolResult> SetCardCustomFieldsAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("List of field value updates")]
            IReadOnlyList<SetCardCustomFieldValueItem>? values = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            ArgumentNullException.ThrowIfNull(values);
            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await customFieldService.SetCardValuesAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new SetCardCustomFieldValuesRequest(values),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "get_active_timer",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Get the authenticated user's currently running card work timer, if any.")]
    public Task<CallToolResult> GetActiveTimerAsync(
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            var timer = await timeTrackingService.GetActiveTimerAsync(
                CurrentUserId,
                cancellationToken
            );
            if (
                timer is not null
                && userContext.AllowedBoardIds is { Count: > 0 } allowed
                && !allowed.Contains(timer.BoardId)
            )
            {
                return null;
            }
            return timer;
        });

    [McpServerTool(
        Name = "start_timer",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Start a live work timer on a card for the authenticated user.")]
    public Task<CallToolResult> StartTimerAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Optional session note")] string? note = null,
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
            return await timeTrackingService.StartTimerAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new StartTimerRequest(note),
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "stop_timer",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Stop a running work timer entry on a card.")]
    public Task<CallToolResult> StopTimerAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description(
            "Time entry unique ID (optional; defaults to caller's running timer on the card)"
        )]
            Guid? entryId = null,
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

            Guid resolvedEntryId;
            if (entryId is Guid eId && eId != Guid.Empty)
            {
                resolvedEntryId = eId;
            }
            else
            {
                var card = await cardService.GetCardAsync(
                    CurrentUserId,
                    resolvedBoardId,
                    resolvedCardId,
                    cancellationToken
                );
                resolvedEntryId =
                    card.TimeEntries.FirstOrDefault(t =>
                        t.UserId == CurrentUserId && !t.EndedAt.HasValue
                    )?.Id
                    ?? throw new NotFoundException(
                        "No active running timer found for your user on this card."
                    );
            }

            return await timeTrackingService.StopTimerAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                resolvedEntryId,
                cancellationToken
            );
        });

    [McpServerTool(
        Name = "log_time",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Log a completed manual work duration (in seconds) onto a card.")]
    public Task<CallToolResult> LogTimeAsync(
        [Description("Board unique ID (optional if unique cardKey is supplied)")]
            Guid? boardId = null,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Duration in seconds (1-604800)")] int durationSeconds = 0,
        [Description("Optional note")] string? note = null,
        [Description("Optional ISO start timestamp")] DateTimeOffset? startedAt = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            McpAuthorizationGuard.RequireWriteScope(userContext);
            if (durationSeconds < 1 || durationSeconds > 604800)
            {
                throw new DomainValidationException(
                    "durationSeconds must be between 1 and 604800.",
                    "Invalid duration"
                );
            }

            var (resolvedBoardId, resolvedCardId) = await ResolveBoardAndCardAsync(
                boardId,
                cardId,
                cardKey,
                cancellationToken
            );
            return await timeTrackingService.LogManualTimeAsync(
                CurrentUserId,
                resolvedBoardId,
                resolvedCardId,
                new CreateManualTimeEntryRequest(durationSeconds, startedAt, note),
                cancellationToken
            );
        });
}
