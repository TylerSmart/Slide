import type { CardActivityType, CardPriority, ColumnStage } from './board.models';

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
  readonly coverColor: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly labelIds: readonly string[];
  readonly assignees: readonly CardAssigneeDto[];
  readonly checklistItemCount: number;
  readonly completedChecklistItemCount: number;
  readonly commentCount: number;
  readonly createdAt: string;
  readonly modifiedAt: string;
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
  readonly coverColor: string | null;
  readonly isArchived: boolean;
  readonly archivedAt: string | null;
  readonly labelIds: readonly string[];
  readonly assignees: readonly CardAssigneeDto[];
  readonly checklists: readonly CardChecklistDto[];
  readonly comments: readonly CardCommentDto[];
  readonly activities: readonly CardActivityDto[];
  readonly createdAt: string;
  readonly modifiedAt: string;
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
  readonly coverColor?: string | null;
  readonly labelIds?: readonly string[];
  readonly assigneeIds?: readonly string[];
  readonly insertAtTop?: boolean;
}

export interface UpdateCardRequest {
  readonly title: string;
  readonly descriptionMarkdown?: string | null;
  readonly priority: CardPriority;
  readonly startDate?: string | null;
  readonly dueDate?: string | null;
  readonly storyPoints?: number | null;
  readonly coverColor?: string | null;
  readonly labelIds?: readonly string[];
  readonly assigneeIds?: readonly string[];
}

export interface MoveCardRequest {
  readonly targetColumnId: string;
  readonly targetSwimlaneId?: string | null;
  readonly beforeCardId?: string | null;
  readonly afterCardId?: string | null;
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
