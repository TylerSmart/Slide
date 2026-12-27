using System.ComponentModel;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerToolType]
public sealed class CardMcpTools(
    ICardService cardService,
    ICardCollaborationService collaborationService,
    ICustomFieldService customFieldService,
    ITimeTrackingService timeTrackingService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerTool(
        Name = "get_card",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Fetch complete details of a card by cardId or cardKey (checklists, comments, activities, attachments, links, custom fields, time entries)."
    )]
    public Task<CallToolResult> GetCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid? cardId = null,
        [Description("Card key (e.g. SLD-12) when cardId is omitted")] string? cardKey = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (cardId is Guid id && id != Guid.Empty)
            {
                return await cardService.GetCardAsync(
                    CurrentUserId,
                    boardId,
                    id,
                    cancellationToken
                );
            }

            if (!string.IsNullOrWhiteSpace(cardKey))
            {
                return await cardService.GetCardByKeyAsync(
                    CurrentUserId,
                    boardId,
                    cardKey.Trim(),
                    cancellationToken
                );
            }

            throw new DomainValidationException(
                "Provide either cardId or cardKey to fetch a card.",
                "Missing card identifier"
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
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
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
                    parentCardId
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
        "Partially update card properties (title, description, priority, dates, storyPoints, coverColor, labels, assignees) while preserving unspecified fields."
    )]
    public Task<CallToolResult> UpdateCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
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
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (title is not null && string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Card title cannot be whitespace.",
                    "Invalid title"
                );
            }

            var existing = await cardService.GetCardAsync(
                CurrentUserId,
                boardId,
                cardId,
                cancellationToken
            );

            return await cardService.UpdateCardAsync(
                CurrentUserId,
                boardId,
                cardId,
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
                    existing.RecurrenceMonthlyDayType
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
        "Move a card to a target column, optional swimlane, or relative card position (evaluates board automation rules)."
    )]
    public Task<CallToolResult> MoveCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Target column ID (Guid)")] Guid targetColumnId,
        [Description("Optional target swimlane ID (Guid)")] Guid? targetSwimlaneId = null,
        [Description("Optional preceding card ID for ordering")] Guid? beforeCardId = null,
        [Description("Optional following card ID for ordering")] Guid? afterCardId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await cardService.MoveCardAsync(
                CurrentUserId,
                boardId,
                cardId,
                new MoveCardRequest(targetColumnId, targetSwimlaneId, beforeCardId, afterCardId),
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "archive_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Archive an active card by ID.")]
    public Task<CallToolResult> ArchiveCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await cardService.ArchiveCardAsync(CurrentUserId, boardId, cardId, cancellationToken)
        );

    [McpServerTool(
        Name = "restore_card",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Restore an archived card back onto its board.")]
    public Task<CallToolResult> RestoreCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await cardService.RestoreCardAsync(CurrentUserId, boardId, cardId, cancellationToken)
        );

    [McpServerTool(
        Name = "delete_card",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Permanently delete a card and its checklists, comments, and attachments.")]
    public Task<CallToolResult> DeleteCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            await cardService.DeleteCardPermanentlyAsync(
                CurrentUserId,
                boardId,
                cardId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                cardId,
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
            await cardService.BulkActionAsync(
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
            )
        );

    [McpServerTool(
        Name = "create_checklist",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Add a named checklist to a card.")]
    public Task<CallToolResult> CreateChecklistAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Checklist title (max 160 chars)")] string title,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Checklist title cannot be empty.",
                    "Invalid title"
                );
            }

            return await cardService.CreateChecklistAsync(
                CurrentUserId,
                boardId,
                cardId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Checklist unique ID (Guid)")] Guid checklistId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            await cardService.DeleteChecklistAsync(
                CurrentUserId,
                boardId,
                cardId,
                checklistId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                cardId,
                checklistId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Checklist unique ID (Guid)")] Guid checklistId,
        [Description("Item title (max 300 chars)")] string title,
        [Description("Optional ISO due date")] DateTimeOffset? dueDate = null,
        [Description("Optional assignee user ID")] Guid? assigneeId = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new DomainValidationException(
                    "Checklist item title cannot be empty.",
                    "Invalid title"
                );
            }

            return await cardService.CreateChecklistItemAsync(
                CurrentUserId,
                boardId,
                cardId,
                checklistId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Checklist unique ID (Guid)")] Guid checklistId,
        [Description("Checklist item unique ID (Guid)")] Guid itemId,
        [Description("Optional updated item title")] string? title = null,
        [Description("Optional completion state")] bool? isCompleted = null,
        [Description("Optional ISO due date")] DateTimeOffset? dueDate = null,
        [Description("Clear due date when true")] bool clearDueDate = false,
        [Description("Optional assignee user ID")] Guid? assigneeId = null,
        [Description("Clear assignee when true")] bool clearAssignee = false,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            var card = await cardService.GetCardAsync(
                CurrentUserId,
                boardId,
                cardId,
                cancellationToken
            );
            var checklist =
                card.Checklists.FirstOrDefault(cl => cl.Id == checklistId)
                ?? throw new NotFoundException(
                    $"Checklist '{checklistId}' was not found on card '{cardId}'."
                );
            var existingItem =
                checklist.Items.FirstOrDefault(i => i.Id == itemId)
                ?? throw new NotFoundException(
                    $"Checklist item '{itemId}' was not found in checklist '{checklistId}'."
                );

            return await cardService.UpdateChecklistItemAsync(
                CurrentUserId,
                boardId,
                cardId,
                checklistId,
                itemId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Checklist unique ID (Guid)")] Guid checklistId,
        [Description("Checklist item unique ID (Guid)")] Guid itemId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            await cardService.DeleteChecklistItemAsync(
                CurrentUserId,
                boardId,
                cardId,
                checklistId,
                itemId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                cardId,
                checklistId,
                itemId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Comment Markdown body")] string bodyMarkdown,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(bodyMarkdown))
            {
                throw new DomainValidationException(
                    "Comment body cannot be empty.",
                    "Invalid comment"
                );
            }

            return await cardService.CreateCommentAsync(
                CurrentUserId,
                boardId,
                cardId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Comment unique ID (Guid)")] Guid commentId,
        [Description("Updated Markdown body")] string bodyMarkdown,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(bodyMarkdown))
            {
                throw new DomainValidationException(
                    "Comment body cannot be empty.",
                    "Invalid comment"
                );
            }

            return await cardService.UpdateCommentAsync(
                CurrentUserId,
                boardId,
                cardId,
                commentId,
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
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Comment unique ID (Guid)")] Guid commentId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            await cardService.DeleteCommentAsync(
                CurrentUserId,
                boardId,
                cardId,
                commentId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                cardId,
                commentId,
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
        "Link two cards with a dependency or relationship (Blocks, BlockedBy, RelatedTo, ParentOf, SubCardOf)."
    )]
    public Task<CallToolResult> LinkCardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Source card unique ID (Guid)")] Guid cardId,
        [Description("Target card unique ID (Guid)")] Guid targetCardId,
        [Description("Link direction (default Blocks)")]
            CardLinkDirection direction = CardLinkDirection.Blocks,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await collaborationService.CreateLinkAsync(
                CurrentUserId,
                boardId,
                cardId,
                new CreateCardLinkRequest(targetCardId, direction),
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "unlink_cards",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Remove an existing dependency or relationship link between cards.")]
    public Task<CallToolResult> UnlinkCardsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Link unique ID (Guid)")] Guid linkId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            await collaborationService.DeleteLinkAsync(
                CurrentUserId,
                boardId,
                cardId,
                linkId,
                cancellationToken
            );
            return new
            {
                deleted = true,
                boardId,
                cardId,
                linkId,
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
            await customFieldService.ListFieldsAsync(CurrentUserId, boardId, cancellationToken)
        );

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
    [Description("Set custom field values on a card.")]
    public Task<CallToolResult> SetCardCustomFieldsAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("List of field value updates")]
            IReadOnlyList<SetCardCustomFieldValueItem> values,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(values);
            return await customFieldService.SetCardValuesAsync(
                CurrentUserId,
                boardId,
                cardId,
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
            await timeTrackingService.GetActiveTimerAsync(CurrentUserId, cancellationToken)
        );

    [McpServerTool(
        Name = "start_timer",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Start a live work timer on a card for the authenticated user.")]
    public Task<CallToolResult> StartTimerAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Optional session note")] string? note = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await timeTrackingService.StartTimerAsync(
                CurrentUserId,
                boardId,
                cardId,
                new StartTimerRequest(note),
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "stop_timer",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Stop a running work timer entry on a card.")]
    public Task<CallToolResult> StopTimerAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Time entry unique ID (Guid)")] Guid entryId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await timeTrackingService.StopTimerAsync(
                CurrentUserId,
                boardId,
                cardId,
                entryId,
                cancellationToken
            )
        );

    [McpServerTool(
        Name = "log_time",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false
    )]
    [Description("Log a completed manual work duration (in seconds) onto a card.")]
    public Task<CallToolResult> LogTimeAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card unique ID (Guid)")] Guid cardId,
        [Description("Duration in seconds (1-604800)")] int durationSeconds,
        [Description("Optional note")] string? note = null,
        [Description("Optional ISO start timestamp")] DateTimeOffset? startedAt = null,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteAsync(async () =>
            await timeTrackingService.LogManualTimeAsync(
                CurrentUserId,
                boardId,
                cardId,
                new CreateManualTimeEntryRequest(durationSeconds, startedAt, note),
                cancellationToken
            )
        );
}
