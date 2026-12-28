import type {
  BulkCardActionType,
  CardActivityType,
  CardLinkDirection,
  CardPriority,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  ColumnStage,
  RecurrenceIntervalUnit,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyPattern,
} from './board.models';

export interface CardAssigneeDto {
  readonly userId: string;
  readonly username: string;
}

export interface CardChecklistItemDto {
  readonly id: string;
  readonly checklistId: string;
  readonly title: string;
  readonly isCompleted: boolean;
  readonly position: string;
  readonly dueDate: string | null;
  readonly assigneeId: string | null;
  readonly assigneeUsername: string | null;
}

export interface CardChecklistDto {
  readonly id: string;
  readonly cardId: string;
  readonly title: string;
  readonly position: string;
  readonly items: readonly CardChecklistItemDto[];
}

export interface CardCommentDto {
  readonly id: string;
  readonly cardId: string;
  readonly authorId: string;
  readonly authorUsername: string;
  readonly bodyMarkdown: string;
  readonly isEdited: boolean;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export type CardActivityChangeKind = 'field' | 'text' | 'color' | 'list';

export interface CardActivityChangeDto {
  readonly field: string;
  readonly oldValue: string | null;
  readonly newValue: string | null;
  readonly kind?: CardActivityChangeKind | string;
  readonly added?: readonly string[] | null;
  readonly removed?: readonly string[] | null;
}

export interface CardActivityDto {
  readonly id: string;
  readonly boardId: string;
  readonly cardId: string;
  readonly actorUserId: string;
  readonly actorUsername: string;
  readonly eventType: CardActivityType;
  readonly fromColumnId: string | null;
  readonly toColumnId: string | null;
  readonly fromStage: ColumnStage | null;
  readonly toStage: ColumnStage | null;
  readonly summary: string;
  readonly occurredAt: string;
  readonly changes?: readonly CardActivityChangeDto[] | null;
  readonly clientAttribution?: string | null;
}

export interface CardAttachmentDto {
  readonly id: string;
  readonly cardId: string;
  readonly boardId: string;
  readonly uploadedByUserId: string;
  readonly uploadedByUsername: string;
  readonly originalFileName: string;
  readonly contentType: string;
  readonly byteSize: number;
  readonly isImage: boolean;
  readonly hasThumbnail: boolean;
  readonly isCover: boolean;
  readonly createdAt: string;
}

export interface CardLinkViewDto {
  readonly id: string;
  readonly otherCardId: string;
  readonly otherCardKey: string;
  readonly otherCardTitle: string;
  readonly otherCardStage: ColumnStage;
  readonly otherCardIsArchived: boolean;
  readonly direction: CardLinkDirection;
  readonly createdAt: string;
  readonly otherBoardId?: string | null;
  readonly otherBoardTitle?: string | null;
  readonly isRestricted?: boolean;
}

export interface CreateCardLinkRequest {
  readonly targetCardId: string;
  readonly direction: CardLinkDirection;
}

export interface CardCustomFieldValueDto {
  readonly customFieldId: string;
  readonly textValue: string | null;
  readonly numberValue: number | null;
  readonly dateValue: string | null;
  readonly boolValue: boolean | null;
}

export interface SetCardCustomFieldValueItem {
  readonly customFieldId: string;
  readonly textValue?: string | null;
  readonly numberValue?: number | null;
  readonly dateValue?: string | null;
  readonly boolValue?: boolean | null;
}

export interface SetCardCustomFieldValuesRequest {
  readonly values: readonly SetCardCustomFieldValueItem[];
}

export interface CardTimeEntryDto {
  readonly id: string;
  readonly boardId: string;
  readonly cardId: string;
  readonly userId: string;
  readonly username: string;
  readonly startedAt: string;
  readonly endedAt: string | null;
  readonly durationSeconds: number;
  readonly note: string | null;
  readonly isManual: boolean;
  readonly createdAt: string;
}

export interface ActiveTimerDto {
  readonly entryId: string;
  readonly boardId: string;
  readonly boardTitle: string;
  readonly cardId: string;
  readonly cardKey: string;
  readonly cardTitle: string;
  readonly startedAt: string;
  readonly note: string | null;
}

export interface StartTimerRequest {
  readonly note?: string | null;
}

export interface CreateManualTimeEntryRequest {
  readonly durationSeconds: number;
  readonly startedAt?: string | null;
  readonly note?: string | null;
}

export interface UpdateTimeEntryRequest {
  readonly durationSeconds?: number | null;
  readonly startedAt?: string | null;
  readonly endedAt?: string | null;
  readonly note?: string | null;
  readonly updateNote?: boolean;
}

export interface UserTimeTotalDto {
  readonly userId: string;
  readonly username: string;
  readonly totalSeconds: number;
  readonly entryCount: number;
}

export interface WorkTypeTimeTotalDto {
  readonly workItemTypeName: string;
  readonly color: string;
  readonly totalSeconds: number;
  readonly cardCount: number;
}

export interface CardTimeSummaryDto {
  readonly cardId: string;
  readonly cardKey: string;
  readonly title: string;
  readonly totalSeconds: number;
  readonly estimatedMinutes: number | null;
}

export interface BoardTimeSummaryDto {
  readonly boardId: string;
  readonly totalTrackedSeconds: number;
  readonly totalEstimatedMinutes: number;
  readonly byUser: readonly UserTimeTotalDto[];
  readonly byWorkType: readonly WorkTypeTimeTotalDto[];
  readonly topCards: readonly CardTimeSummaryDto[];
}

export interface BulkCardActionRequest {
  readonly cardIds: readonly string[];
  readonly action: BulkCardActionType;
  readonly targetColumnId?: string | null;
  readonly targetSwimlaneId?: string | null;
  readonly priority?: CardPriority | null;
  readonly labelId?: string | null;
  readonly assigneeUserId?: string | null;
  readonly resolution?: string | null;
  readonly closingCommentMarkdown?: string | null;
  readonly dueDate?: string | null;
}

export interface BulkCardActionResultDto {
  readonly affectedCount: number;
  readonly affectedCardIds: readonly string[];
}

export interface BulkEditCardsRequest {
  readonly cardIds: readonly string[];
  readonly updateColumn?: boolean;
  readonly targetColumnId?: string | null;
  readonly updateSwimlane?: boolean;
  readonly targetSwimlaneId?: string | null;
  readonly updateWorkItemType?: boolean;
  readonly workItemTypeId?: string | null;
  readonly updateParentCard?: boolean;
  readonly parentCardId?: string | null;
  readonly updatePriority?: boolean;
  readonly priority?: CardPriority;
  readonly updateStartDate?: boolean;
  readonly startDate?: string | null;
  readonly updateDueDate?: boolean;
  readonly dueDate?: string | null;
  readonly updateStoryPoints?: boolean;
  readonly storyPoints?: number | null;
  readonly updateCoverColor?: boolean;
  readonly coverColor?: string | null;
  readonly updateResolution?: boolean;
  readonly resolution?: string | null;
  readonly addLabelIds?: readonly string[];
  readonly removeLabelIds?: readonly string[];
  readonly addAssigneeIds?: readonly string[];
  readonly removeAssigneeIds?: readonly string[];
  readonly updateRecurrence?: boolean;
  readonly recurrenceFrequency?: CardRecurrenceFrequency;
  readonly recurrenceIntervalDays?: number;
  readonly recurrenceIntervalUnit?: RecurrenceIntervalUnit;
  readonly recurrenceIntervalValue?: number;
  readonly recurrenceDaysOfWeek?: number;
  readonly recurrenceDayOfMonth?: number | null;
  readonly recurrenceMonthlyPattern?: RecurrenceMonthlyPattern;
  readonly recurrenceMonthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly recurrenceMonthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly recurrenceMode?: CardRecurrenceMode;
  readonly recurrenceRequeueImmediately?: boolean;
  readonly recurrenceTargetColumnId?: string | null;
  readonly recurrenceResetChecklists?: boolean;
  readonly customFieldUpdates?: readonly SetCardCustomFieldValueItem[];
}

export interface ChildCardSummaryDto {
  readonly id: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnId: string;
  readonly columnTitle: string;
  readonly stage: ColumnStage;
  readonly workItemTypeName: string;
  readonly workItemTypeIcon: string;
  readonly workItemTypeColor: string;
  readonly priority: CardPriority;
}

export interface CardSummaryDto {
  readonly id: string;
  readonly boardId: string;
  readonly columnId: string;
  readonly swimlaneId: string | null;
  readonly cardNumber: number;
  readonly cardKey: string;
  readonly title: string;
  readonly position: string;
  readonly priority: CardPriority;
  readonly startDate: string | null;
  readonly dueDate: string | null;
  readonly completedAt: string | null;
  readonly storyPoints: number | null;
  readonly estimatedMinutes?: number | null;
  readonly coverColor: string | null;
  readonly coverAttachmentId: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly labelIds: readonly string[];
  readonly assignees: readonly CardAssigneeDto[];
  readonly checklistItemCount: number;
  readonly completedChecklistItemCount: number;
  readonly commentCount: number;
  readonly attachmentCount: number;
  readonly linkCount: number;
  readonly isBlocked: boolean;
  readonly activeBlockerCount: number;
  readonly createdAt: string;
  readonly modifiedAt: string;
  readonly columnEnteredAt?: string | null;
  readonly customFieldValues: readonly CardCustomFieldValueDto[];
  readonly totalTrackedSeconds: number;
  readonly workItemTypeId?: string | null;
  readonly workItemTypeName?: string | null;
  readonly workItemTypeIcon?: string | null;
  readonly workItemTypeColor?: string | null;
  readonly workItemTypeHierarchyLevel?: number;
  readonly parentCardId?: string | null;
  readonly parentCardKey?: string | null;
  readonly parentCardTitle?: string | null;
  readonly parentCardColor?: string | null;
  readonly recurrenceFrequency?: CardRecurrenceFrequency;
  readonly recurrenceIntervalDays?: number;
  readonly recurrenceIntervalUnit?: RecurrenceIntervalUnit;
  readonly recurrenceIntervalValue?: number;
  readonly recurrenceDaysOfWeek?: number;
  readonly recurrenceDayOfMonth?: number | null;
  readonly recurrenceMonthlyPattern?: RecurrenceMonthlyPattern;
  readonly recurrenceMonthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly recurrenceMonthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly recurrenceMode?: CardRecurrenceMode;
  readonly recurrenceRequeueImmediately?: boolean;
  readonly recurrenceTargetColumnId?: string | null;
  readonly nextRequeueAt?: string | null;
  readonly lastRequeuedAt?: string | null;
  readonly recurrenceResetChecklists?: boolean;
  readonly resolution?: string | null;
  readonly isFlagged?: boolean;
  readonly flagNote?: string | null;
  readonly flaggedAt?: string | null;
  readonly childCardCount?: number;
  readonly completedChildCardCount?: number;
  readonly childStoryPointsTotal?: number;
  readonly completedChildStoryPoints?: number;
}

export interface CardDetailDto {
  readonly id: string;
  readonly boardId: string;
  readonly columnId: string;
  readonly swimlaneId: string | null;
  readonly cardNumber: number;
  readonly cardKey: string;
  readonly title: string;
  readonly descriptionMarkdown: string | null;
  readonly position: string;
  readonly priority: CardPriority;
  readonly startDate: string | null;
  readonly dueDate: string | null;
  readonly completedAt: string | null;
  readonly storyPoints: number | null;
  readonly estimatedMinutes?: number | null;
  readonly coverColor: string | null;
  readonly coverAttachmentId: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly isBlocked: boolean;
  readonly activeBlockerCount: number;
  readonly labelIds: readonly string[];
  readonly assignees: readonly CardAssigneeDto[];
  readonly checklists: readonly CardChecklistDto[];
  readonly comments: readonly CardCommentDto[];
  readonly activities: readonly CardActivityDto[];
  readonly attachments: readonly CardAttachmentDto[];
  readonly links: readonly CardLinkViewDto[];
  readonly createdAt: string;
  readonly modifiedAt: string;
  readonly columnEnteredAt?: string | null;
  readonly customFieldValues: readonly CardCustomFieldValueDto[];
  readonly timeEntries: readonly CardTimeEntryDto[];
  readonly totalTrackedSeconds: number;
  readonly workItemTypeId?: string | null;
  readonly workItemTypeName?: string | null;
  readonly workItemTypeIcon?: string | null;
  readonly workItemTypeColor?: string | null;
  readonly workItemTypeHierarchyLevel?: number;
  readonly parentCardId?: string | null;
  readonly parentCardKey?: string | null;
  readonly parentCardTitle?: string | null;
  readonly parentCardColor?: string | null;
  readonly childCards?: readonly ChildCardSummaryDto[];
  readonly recurrenceFrequency?: CardRecurrenceFrequency;
  readonly recurrenceIntervalDays?: number;
  readonly recurrenceIntervalUnit?: RecurrenceIntervalUnit;
  readonly recurrenceIntervalValue?: number;
  readonly recurrenceDaysOfWeek?: number;
  readonly recurrenceDayOfMonth?: number | null;
  readonly recurrenceMonthlyPattern?: RecurrenceMonthlyPattern;
  readonly recurrenceMonthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly recurrenceMonthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly recurrenceMode?: CardRecurrenceMode;
  readonly recurrenceRequeueImmediately?: boolean;
  readonly recurrenceTargetColumnId?: string | null;
  readonly nextRequeueAt?: string | null;
  readonly lastRequeuedAt?: string | null;
  readonly recurrenceResetChecklists?: boolean;
  readonly resolution?: string | null;
  readonly isFlagged?: boolean;
  readonly flagNote?: string | null;
  readonly flaggedAt?: string | null;
  readonly totalActivityCount?: number;
}

export interface CardActivitiesPageDto {
  readonly items: readonly CardActivityDto[];
  readonly totalCount: number;
  readonly skip: number;
  readonly take: number;
  readonly hasMore: boolean;
}

export interface CreateCardRequest {
  readonly columnId: string;
  readonly swimlaneId?: string | null;
  readonly title: string;
  readonly descriptionMarkdown?: string | null;
  readonly priority?: CardPriority;
  readonly startDate?: string | null;
  readonly dueDate?: string | null;
  readonly storyPoints?: number | null;
  readonly estimatedMinutes?: number | null;
  readonly coverColor?: string | null;
  readonly labelIds?: readonly string[];
  readonly assigneeIds?: readonly string[];
  readonly insertAtTop?: boolean;
  readonly workItemTypeId?: string | null;
  readonly parentCardId?: string | null;
  readonly recurrenceFrequency?: CardRecurrenceFrequency;
  readonly recurrenceIntervalDays?: number;
  readonly recurrenceIntervalUnit?: RecurrenceIntervalUnit;
  readonly recurrenceIntervalValue?: number;
  readonly recurrenceDaysOfWeek?: number;
  readonly recurrenceDayOfMonth?: number | null;
  readonly recurrenceMonthlyPattern?: RecurrenceMonthlyPattern;
  readonly recurrenceMonthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly recurrenceMonthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly recurrenceMode?: CardRecurrenceMode;
  readonly recurrenceRequeueImmediately?: boolean;
  readonly recurrenceTargetColumnId?: string | null;
  readonly recurrenceResetChecklists?: boolean;
  readonly resolution?: string | null;
}

export interface UpdateCardRequest {
  readonly title: string;
  readonly descriptionMarkdown?: string | null;
  readonly priority: CardPriority;
  readonly startDate?: string | null;
  readonly dueDate?: string | null;
  readonly storyPoints?: number | null;
  readonly estimatedMinutes?: number | null;
  readonly updateEstimatedMinutes?: boolean;
  readonly coverColor?: string | null;
  readonly labelIds?: readonly string[];
  readonly assigneeIds?: readonly string[];
  readonly workItemTypeId?: string | null;
  readonly parentCardId?: string | null;
  readonly clearParentCard?: boolean;
  readonly recurrenceFrequency?: CardRecurrenceFrequency;
  readonly recurrenceIntervalDays?: number;
  readonly recurrenceIntervalUnit?: RecurrenceIntervalUnit;
  readonly recurrenceIntervalValue?: number;
  readonly recurrenceDaysOfWeek?: number;
  readonly recurrenceDayOfMonth?: number | null;
  readonly recurrenceMonthlyPattern?: RecurrenceMonthlyPattern;
  readonly recurrenceMonthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly recurrenceMonthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly recurrenceMode?: CardRecurrenceMode;
  readonly recurrenceRequeueImmediately?: boolean;
  readonly recurrenceTargetColumnId?: string | null;
  readonly recurrenceResetChecklists?: boolean;
  readonly resolution?: string | null;
  readonly updateResolution?: boolean;
}

export interface ColumnCardsPageDto {
  readonly cards: readonly CardSummaryDto[];
  readonly totalCount: number;
  readonly skip: number;
  readonly take: number;
  readonly hasMore: boolean;
}

export interface ApplyBoardSortOrderRequest {
  readonly sortField: string;
  readonly sortDirection?: string | null;
  readonly columnIds?: readonly string[] | null;
}

export interface ApplyBoardSortOrderResultDto {
  readonly updatedCardCount: number;
  readonly updatedColumnCount: number;
  readonly sortField: string;
  readonly sortDirection: string;
}

export interface MoveCardRequest {
  readonly targetColumnId: string;
  readonly targetSwimlaneId?: string | null;
  readonly beforeCardId?: string | null;
  readonly afterCardId?: string | null;
  readonly resolution?: string | null;
  readonly closingCommentMarkdown?: string | null;
  readonly duplicateOfCardId?: string | null;
}

export interface SetCardFlagRequest {
  readonly isFlagged: boolean;
  readonly noteMarkdown?: string | null;
}

export interface CreateChecklistRequest {
  readonly title: string;
}

export interface UpdateChecklistRequest {
  readonly title: string;
}

export interface CreateChecklistItemRequest {
  readonly title: string;
  readonly dueDate?: string | null;
  readonly assigneeId?: string | null;
}

export interface UpdateChecklistItemRequest {
  readonly title: string;
  readonly isCompleted: boolean;
  readonly dueDate?: string | null;
  readonly assigneeId?: string | null;
}

export interface CreateCommentRequest {
  readonly bodyMarkdown: string;
}

export interface UpdateCommentRequest {
  readonly bodyMarkdown: string;
}
