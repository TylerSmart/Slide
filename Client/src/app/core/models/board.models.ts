import type { CardSummaryDto } from './card.models';

export type BoardRole = 0 | 1 | 2;

export const BoardRoles = {
  Owner: 0 as BoardRole,
  Editor: 1 as BoardRole,
  Viewer: 2 as BoardRole,
} as const;

export type BoardBackgroundType = 0 | 1 | 2 | 3 | 4;

export const BoardBackgroundTypes = {
  Default: 0 as BoardBackgroundType,
  Tint: 1 as BoardBackgroundType,
  Dots: 2 as BoardBackgroundType,
  Grid: 3 as BoardBackgroundType,
  CoverImage: 4 as BoardBackgroundType,
} as const;

export type CardDensity = 0 | 1 | 2;

export const CardDensities = {
  Compact: 0 as CardDensity,
  Comfortable: 1 as CardDensity,
  Detailed: 2 as CardDensity,
} as const;

export type ColumnStage = 0 | 1 | 2;

export const ColumnStages = {
  Backlog: 0 as ColumnStage,
  Active: 1 as ColumnStage,
  Done: 2 as ColumnStage,
} as const;

export type CardPriority = 0 | 1 | 2 | 3 | 4;

export const CardPriorities = {
  None: 0 as CardPriority,
  Low: 1 as CardPriority,
  Medium: 2 as CardPriority,
  High: 3 as CardPriority,
  Urgent: 4 as CardPriority,
} as const;

export type CardActivityType =
  | 0
  | 1
  | 2
  | 3
  | 4
  | 5
  | 6
  | 7
  | 8
  | 9
  | 10
  | 11
  | 12
  | 13
  | 14
  | 15
  | 16
  | 17
  | 18
  | 19
  | 20
  | 21
  | 22;

export const CardActivityTypes = {
  Created: 0 as CardActivityType,
  Updated: 1 as CardActivityType,
  Moved: 2 as CardActivityType,
  Archived: 3 as CardActivityType,
  Restored: 4 as CardActivityType,
  Commented: 5 as CardActivityType,
  Assigned: 6 as CardActivityType,
  Unassigned: 7 as CardActivityType,
  ChecklistCompleted: 8 as CardActivityType,
  LabelChanged: 9 as CardActivityType,
  AttachmentAdded: 10 as CardActivityType,
  AttachmentDeleted: 11 as CardActivityType,
  LinkAdded: 12 as CardActivityType,
  LinkRemoved: 13 as CardActivityType,
  MemberAdded: 14 as CardActivityType,
  MemberRemoved: 15 as CardActivityType,
  CustomFieldUpdated: 16 as CardActivityType,
  TimeLogged: 17 as CardActivityType,
  AutomationApplied: 18 as CardActivityType,
  RecurringCreated: 19 as CardActivityType,
  Requeued: 20 as CardActivityType,
  Flagged: 21 as CardActivityType,
  Unflagged: 22 as CardActivityType,
} as const;

export type CardRecurrenceFrequency = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7;

export const CardRecurrenceFrequencies = {
  None: 0 as CardRecurrenceFrequency,
  Daily: 1 as CardRecurrenceFrequency,
  Weekly: 2 as CardRecurrenceFrequency,
  Biweekly: 3 as CardRecurrenceFrequency,
  Monthly: 4 as CardRecurrenceFrequency,
  CustomDays: 5 as CardRecurrenceFrequency,
  Custom: 6 as CardRecurrenceFrequency,
  Yearly: 7 as CardRecurrenceFrequency,
} as const;

export type RecurrenceIntervalUnit = 0 | 1 | 2 | 3;

export const RecurrenceIntervalUnits = {
  Days: 0 as RecurrenceIntervalUnit,
  Weeks: 1 as RecurrenceIntervalUnit,
  Months: 2 as RecurrenceIntervalUnit,
  Years: 3 as RecurrenceIntervalUnit,
} as const;

export type RecurrenceMonthlyPattern = 0 | 1 | 2;

export const RecurrenceMonthlyPatterns = {
  DayOfMonth: 0 as RecurrenceMonthlyPattern,
  OrdinalWeekday: 1 as RecurrenceMonthlyPattern,
  LastDayOfMonth: 2 as RecurrenceMonthlyPattern,
} as const;

export type RecurrenceMonthlyOrdinal = 1 | 2 | 3 | 4 | 5;

export const RecurrenceMonthlyOrdinals = {
  First: 1 as RecurrenceMonthlyOrdinal,
  Second: 2 as RecurrenceMonthlyOrdinal,
  Third: 3 as RecurrenceMonthlyOrdinal,
  Fourth: 4 as RecurrenceMonthlyOrdinal,
  Last: 5 as RecurrenceMonthlyOrdinal,
} as const;

export type RecurrenceMonthlyDayType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8;

export const RecurrenceMonthlyDayTypes = {
  Sunday: 0 as RecurrenceMonthlyDayType,
  Monday: 1 as RecurrenceMonthlyDayType,
  Tuesday: 2 as RecurrenceMonthlyDayType,
  Wednesday: 3 as RecurrenceMonthlyDayType,
  Thursday: 4 as RecurrenceMonthlyDayType,
  Friday: 5 as RecurrenceMonthlyDayType,
  Saturday: 6 as RecurrenceMonthlyDayType,
  Weekday: 7 as RecurrenceMonthlyDayType,
  WeekendDay: 8 as RecurrenceMonthlyDayType,
} as const;

export type CardRecurrenceMode = 0 | 1;

export const CardRecurrenceModes = {
  AfterCompletion: 0 as CardRecurrenceMode,
  FixedSchedule: 1 as CardRecurrenceMode,
} as const;

export type BoardCardSortField =
  | 'manual'
  | 'createdAt'
  | 'dueDate'
  | 'modifiedAt'
  | 'priority'
  | 'title'
  | 'cardKey'
  | 'inColumn'
  | 'storyPoints';

export type BoardCardSortDirection = 'asc' | 'desc';

export interface BoardFeatureSettingsDto {
  readonly priority: boolean;
  readonly storyPoints: boolean;
  readonly dates: boolean;
  readonly coverBanner: boolean;
  readonly labels: boolean;
  readonly assignees: boolean;
  readonly workItemTypes: boolean;
  readonly hierarchy: boolean;
  readonly checklists: boolean;
  readonly timeTracking: boolean;
  readonly attachments: boolean;
  readonly links: boolean;
  readonly comments: boolean;
  readonly activity: boolean;
  readonly columnAge: boolean;
  readonly recurrence: boolean;
  readonly treeView: boolean;
  readonly calendarView: boolean;
  readonly analyticsView: boolean;
  readonly promptForResolutionOnDone?: boolean;
  readonly resolutionOptions?: readonly string[] | null;
  readonly initialColumnCardLimit?: number | null;
  readonly defaultCardSortField?: BoardCardSortField | null;
  readonly defaultCardSortDirection?: BoardCardSortDirection | null;
  readonly defaultViewMode?:
    'board' | 'list' | 'tree' | 'calendar' | 'timeline' | 'analytics' | null;
  readonly doneCardRetentionDays?: number | null;
  readonly includeUnassignedInFocus?: boolean;
  readonly autoStopTimersOnDone?: boolean;
  readonly strictHierarchyLevels?: boolean;
  readonly warnOnCompleteBlocked?: boolean;
  readonly timelineView?: boolean;
}

export type CustomFieldType = 0 | 1 | 2 | 3 | 4 | 5;

export const CustomFieldTypes = {
  Text: 0 as CustomFieldType,
  Number: 1 as CustomFieldType,
  Dropdown: 2 as CustomFieldType,
  Date: 3 as CustomFieldType,
  Checkbox: 4 as CustomFieldType,
  Url: 5 as CustomFieldType,
} as const;

export type BulkCardActionType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8;

export const BulkCardActionTypes = {
  MoveToColumn: 0 as BulkCardActionType,
  SetPriority: 1 as BulkCardActionType,
  AddLabel: 2 as BulkCardActionType,
  RemoveLabel: 3 as BulkCardActionType,
  AddAssignee: 4 as BulkCardActionType,
  RemoveAssignee: 5 as BulkCardActionType,
  Archive: 6 as BulkCardActionType,
  Delete: 7 as BulkCardActionType,
  SetDueDate: 8 as BulkCardActionType,
} as const;

export type CardLinkDirection = 0 | 1 | 2 | 3 | 4 | 5 | 6;

export const CardLinkDirections = {
  Blocks: 0 as CardLinkDirection,
  BlockedBy: 1 as CardLinkDirection,
  RelatedTo: 2 as CardLinkDirection,
  ParentOf: 3 as CardLinkDirection,
  SubCardOf: 4 as CardLinkDirection,
  Duplicates: 5 as CardLinkDirection,
  DuplicatedBy: 6 as CardLinkDirection,
} as const;

export interface BoardFolderDto {
  readonly id: string;
  readonly name: string;
  readonly color: string | null;
  readonly sortOrder: number;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateBoardFolderRequest {
  readonly name: string;
  readonly color?: string | null;
  readonly sortOrder?: number | null;
}

export interface UpdateBoardFolderRequest {
  readonly name: string;
  readonly color?: string | null;
  readonly sortOrder: number;
}

export interface BoardMemberSummaryDto {
  readonly userId: string;
  readonly username: string;
  readonly role: BoardRole;
  readonly isFavorite: boolean;
  readonly folderId: string | null;
}

export interface BoardDueCardPreviewDto {
  readonly cardId: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnTitle: string;
  readonly dueDate: string;
}

export interface BoardSummaryDto {
  readonly id: string;
  readonly title: string;
  readonly description: string | null;
  readonly keyPrefix: string;
  readonly icon: string;
  readonly accentColor: string;
  readonly backgroundType: BoardBackgroundType;
  readonly backgroundValue: string | null;
  readonly defaultCardDensity: CardDensity;
  readonly role: BoardRole;
  readonly isSharedWithMe: boolean;
  readonly memberCount: number;
  readonly isFavorite: boolean;
  readonly folderId: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly activeCardCount: number;
  readonly overdueCardCount: number;
  readonly dueTodayCardCount?: number;
  readonly overdueCards?: readonly BoardDueCardPreviewDto[];
  readonly dueTodayCards?: readonly BoardDueCardPreviewDto[];
  readonly columnCount: number;
  readonly subBoardCount?: number;
  readonly updatedAt: string;
  readonly featureSettings?: BoardFeatureSettingsDto | null;
  readonly timeZoneId?: string | null;
}

export interface BoardColumnDto {
  readonly id: string;
  readonly boardId: string;
  readonly title: string;
  readonly position: string;
  readonly color: string | null;
  readonly icon: string | null;
  readonly wipLimit: number | null;
  readonly enforceWipLimit: boolean;
  readonly stage: ColumnStage;
  readonly isCollapsed: boolean;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
}

export interface BoardSwimlaneDto {
  readonly id: string;
  readonly boardId: string;
  readonly title: string;
  readonly position: string;
  readonly color: string | null;
  readonly isCollapsed: boolean;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
}

export interface BoardLabelDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly color: string;
  readonly position?: number;
}

export interface ReorderBoardLabelsRequest {
  readonly labelIds: readonly string[];
}

export interface BoardCustomFieldDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly fieldType: CustomFieldType;
  readonly options: readonly string[];
  readonly showOnCardFace: boolean;
  readonly position: string;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateBoardCustomFieldRequest {
  readonly name: string;
  readonly fieldType: CustomFieldType;
  readonly options?: readonly string[] | null;
  readonly showOnCardFace?: boolean;
}

export interface UpdateBoardCustomFieldRequest {
  readonly name: string;
  readonly options?: readonly string[] | null;
  readonly showOnCardFace?: boolean;
}

export interface SavedBoardViewDto {
  readonly id: string;
  readonly boardId: string;
  readonly createdByUserId: string;
  readonly createdByUsername: string;
  readonly name: string;
  readonly viewMode: 'board' | 'list' | 'calendar' | 'timeline' | 'analytics' | 'tree' | string;
  readonly filterJson: string;
  readonly isShared: boolean;
  readonly createdAt: string;
  readonly modifiedAt: string;
  readonly isDefault?: boolean;
}

export interface CreateSavedBoardViewRequest {
  readonly name: string;
  readonly viewMode: string;
  readonly filterJson: string;
  readonly isShared?: boolean;
  readonly isDefault?: boolean;
}

export interface UpdateSavedBoardViewRequest {
  readonly name: string;
  readonly viewMode: string;
  readonly filterJson: string;
  readonly isShared?: boolean;
  readonly isDefault?: boolean;
}

export interface BoardDetailDto {
  readonly id: string;
  readonly title: string;
  readonly description: string | null;
  readonly keyPrefix: string;
  readonly icon: string;
  readonly accentColor: string;
  readonly backgroundType: BoardBackgroundType;
  readonly backgroundValue: string | null;
  readonly defaultCardDensity: CardDensity;
  readonly role: BoardRole;
  readonly isFavorite: boolean;
  readonly folderId: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly createdAt: string;
  readonly modifiedAt: string;
  readonly members: readonly BoardMemberSummaryDto[];
  readonly columns: readonly BoardColumnDto[];
  readonly swimlanes: readonly BoardSwimlaneDto[];
  readonly labels: readonly BoardLabelDto[];
  readonly cards: readonly CardSummaryDto[];
  readonly customFields: readonly BoardCustomFieldDto[];
  readonly savedViews: readonly SavedBoardViewDto[];
  readonly workItemTypes?: readonly WorkItemTypeDto[];
  readonly projectBoards?: readonly ProjectBoardDto[];
  readonly featureSettings?: BoardFeatureSettingsDto | null;
  readonly columnCardCounts?: Readonly<Record<string, number>> | null;
  readonly hiddenDoneColumnCardCounts?: Readonly<Record<string, number>> | null;
  readonly timeZoneId?: string | null;
  readonly dependencyEdges?: readonly BoardDependencyEdgeDto[];
}

export interface BoardDependencyEdgeDto {
  readonly linkId: string;
  readonly sourceCardId: string;
  readonly targetCardId: string;
}

export interface WorkItemTypeDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly icon: string;
  readonly color: string;
  readonly description: string | null;
  readonly hierarchyLevel: number;
  readonly isDefault: boolean;
  readonly position: string;
  readonly allowedStatusIds: readonly string[];
}

export interface CreateWorkItemTypeRequest {
  readonly name: string;
  readonly icon?: string | null;
  readonly color?: string | null;
  readonly description?: string | null;
  readonly hierarchyLevel?: number;
  readonly allowedStatusIds?: readonly string[] | null;
}

export interface UpdateWorkItemTypeRequest {
  readonly name: string;
  readonly icon?: string | null;
  readonly color?: string | null;
  readonly description?: string | null;
  readonly hierarchyLevel?: number;
  readonly isDefault?: boolean;
  readonly allowedStatusIds?: readonly string[] | null;
}

export interface ProjectBoardColumnDto {
  readonly id: string;
  readonly projectBoardId: string;
  readonly title: string;
  readonly position: string;
  readonly wipLimit: number | null;
  readonly enforceWipLimit: boolean;
  readonly isCollapsed: boolean;
  readonly mappedStatusIds: readonly string[];
}

export interface ProjectBoardColumnInput {
  readonly title: string;
  readonly mappedStatusIds: readonly string[];
  readonly wipLimit?: number | null;
  readonly enforceWipLimit?: boolean;
  readonly isCollapsed?: boolean;
}

export interface ProjectBoardDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly description: string | null;
  readonly icon: string;
  readonly isDefault: boolean;
  readonly position: string;
  readonly filteredWorkItemTypeIds: readonly string[];
  readonly columns: readonly ProjectBoardColumnDto[];
}

export interface CreateProjectBoardRequest {
  readonly name: string;
  readonly description?: string | null;
  readonly icon?: string | null;
  readonly filteredWorkItemTypeIds?: readonly string[] | null;
  readonly columns?: readonly ProjectBoardColumnInput[] | null;
}

export interface UpdateProjectBoardRequest {
  readonly name: string;
  readonly description?: string | null;
  readonly icon?: string | null;
  readonly filteredWorkItemTypeIds?: readonly string[] | null;
  readonly columns?: readonly ProjectBoardColumnInput[] | null;
}

export interface FocusCardPreviewDto {
  readonly cardId: string;
  readonly boardId: string;
  readonly boardTitle: string;
  readonly boardAccentColor: string;
  readonly cardKey: string;
  readonly title: string;
  readonly priority: CardPriority;
  readonly dueDate: string | null;
  readonly columnTitle: string;
  readonly isOverdue: boolean;
}

export interface BoardHubSummaryDto {
  readonly folders: readonly BoardFolderDto[];
  readonly boards: readonly BoardSummaryDto[];
  readonly focusCards: readonly FocusCardPreviewDto[];
}

export interface CreateBoardRequest {
  readonly title: string;
  readonly description?: string | null;
  readonly keyPrefix?: string | null;
  readonly icon?: string | null;
  readonly accentColor?: string | null;
  readonly backgroundType?: BoardBackgroundType;
  readonly backgroundValue?: string | null;
  readonly defaultCardDensity?: CardDensity;
  readonly folderId?: string | null;
  readonly createDefaultColumns?: boolean;
  readonly featureSettings?: BoardFeatureSettingsDto | null;
  readonly timeZoneId?: string | null;
}

export interface UpdateBoardRequest {
  readonly title: string;
  readonly description?: string | null;
  readonly keyPrefix?: string | null;
  readonly icon?: string | null;
  readonly accentColor?: string | null;
  readonly backgroundType?: BoardBackgroundType;
  readonly backgroundValue?: string | null;
  readonly defaultCardDensity?: CardDensity;
  readonly featureSettings?: BoardFeatureSettingsDto | null;
  readonly timeZoneId?: string | null;
}

export interface UpdateBoardMembershipPreferencesRequest {
  readonly isFavorite?: boolean | null;
  readonly folderId?: string | null;
  readonly clearFolder?: boolean;
}

export interface CreateBoardColumnRequest {
  readonly title: string;
  readonly stage?: ColumnStage;
  readonly color?: string | null;
  readonly icon?: string | null;
  readonly wipLimit?: number | null;
  readonly enforceWipLimit?: boolean;
}

export interface UpdateBoardColumnRequest {
  readonly title: string;
  readonly stage?: ColumnStage;
  readonly color?: string | null;
  readonly icon?: string | null;
  readonly wipLimit?: number | null;
  readonly enforceWipLimit?: boolean;
  readonly isCollapsed?: boolean;
}

export interface MoveBoardColumnRequest {
  readonly beforeColumnId?: string | null;
  readonly afterColumnId?: string | null;
}

export interface CreateBoardSwimlaneRequest {
  readonly title: string;
  readonly color?: string | null;
}

export interface UpdateBoardSwimlaneRequest {
  readonly title: string;
  readonly color?: string | null;
  readonly isCollapsed?: boolean;
}

export interface MoveBoardSwimlaneRequest {
  readonly beforeSwimlaneId?: string | null;
  readonly afterSwimlaneId?: string | null;
}

export interface CreateBoardLabelRequest {
  readonly name: string;
  readonly color: string;
}

export interface UpdateBoardLabelRequest {
  readonly name: string;
  readonly color: string;
}

export interface BoardMemberDetailDto {
  readonly userId: string;
  readonly username: string;
  readonly email: string | null;
  readonly role: BoardRole;
  readonly isOwnerCreator: boolean;
  readonly joinedAt: string;
}

export interface AddBoardMemberRequest {
  readonly identifier: string;
  readonly role: BoardRole;
}

export interface UpdateBoardMemberRoleRequest {
  readonly role: BoardRole;
}

export interface BoardShareLinkDto {
  readonly id: string;
  readonly boardId: string;
  readonly token: string;
  readonly isActive: boolean;
  readonly expiresAt: string | null;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface UpsertBoardShareLinkRequest {
  readonly isActive: boolean;
  readonly expiresAt?: string | null;
}

export interface PublicColumnDto {
  readonly id: string;
  readonly title: string;
  readonly position: string;
  readonly color: string | null;
  readonly icon: string | null;
  readonly wipLimit: number | null;
  readonly enforceWipLimit: boolean;
  readonly stage: ColumnStage;
  readonly isCollapsed: boolean;
}

export interface PublicSwimlaneDto {
  readonly id: string;
  readonly title: string;
  readonly position: string;
  readonly color: string | null;
  readonly isCollapsed: boolean;
}

export interface PublicLabelDto {
  readonly id: string;
  readonly name: string;
  readonly color: string;
}

export interface PublicCardSummaryDto {
  readonly id: string;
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
  readonly coverColor: string | null;
  readonly coverAttachmentId: string | null;
  readonly labelIds: readonly string[];
  readonly assigneeUsernames: readonly string[];
  readonly checklistItemCount: number;
  readonly completedChecklistItemCount: number;
  readonly attachmentCount: number;
  readonly linkCount: number;
  readonly isBlocked: boolean;
  readonly activeBlockerCount: number;
  readonly createdAt?: string;
  readonly columnEnteredAt?: string | null;
}

export interface PublicBoardDto {
  readonly id: string;
  readonly title: string;
  readonly description: string | null;
  readonly keyPrefix: string;
  readonly icon: string;
  readonly accentColor: string;
  readonly backgroundType: BoardBackgroundType;
  readonly backgroundValue: string | null;
  readonly defaultCardDensity: CardDensity;
  readonly updatedAt: string;
  readonly columns: readonly PublicColumnDto[];
  readonly swimlanes: readonly PublicSwimlaneDto[];
  readonly labels: readonly PublicLabelDto[];
  readonly cards: readonly PublicCardSummaryDto[];
}

export interface BoardEventEnvelope {
  readonly boardId: string;
  readonly eventType: string;
  readonly entityId: string | null;
  readonly actorUserId: string | null;
  readonly actorUsername: string | null;
  readonly occurredAt: string;
  readonly detail: string | null;
}

export interface BoardPresenceUserDto {
  readonly userId: string;
  readonly username: string;
  readonly connectionCount: number;
}
