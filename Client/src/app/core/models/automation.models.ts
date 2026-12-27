import type {
  CardPriority,
  ColumnStage,
  RecurrenceIntervalUnit,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyPattern,
} from './board.models';

export type RecurrenceFrequency = 0 | 1 | 2 | 3 | 4 | 5;

export const RecurrenceFrequencies = {
  Daily: 0 as RecurrenceFrequency,
  Weekly: 1 as RecurrenceFrequency,
  Monthly: 2 as RecurrenceFrequency,
  CustomDays: 3 as RecurrenceFrequency,
  OnMoveToDone: 4 as RecurrenceFrequency,
  Custom: 5 as RecurrenceFrequency,
} as const;

export type AutomationTriggerType = 0 | 1 | 2 | 3 | 4;

export const AutomationTriggerTypes = {
  CardCreated: 0 as AutomationTriggerType,
  CardMovedToColumn: 1 as AutomationTriggerType,
  CardMovedToStage: 2 as AutomationTriggerType,
  ChecklistCompleted: 3 as AutomationTriggerType,
  DueDateApproaching: 4 as AutomationTriggerType,
} as const;

export type AutomationActionType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7;

export const AutomationActionTypes = {
  MoveToColumn: 0 as AutomationActionType,
  AddLabel: 1 as AutomationActionType,
  AssignMember: 2 as AutomationActionType,
  SetPriority: 3 as AutomationActionType,
  StopActiveTimers: 4 as AutomationActionType,
  ArchiveCard: 5 as AutomationActionType,
  SendNotification: 6 as AutomationActionType,
  AssignActorIfUnassigned: 7 as AutomationActionType,
} as const;

export type WebhookFormat = 0 | 1;

export const WebhookFormats = {
  GenericJson: 0 as WebhookFormat,
  Discord: 1 as WebhookFormat,
} as const;

export interface RecurringCardRuleDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly titlePattern: string;
  readonly descriptionMarkdown: string | null;
  readonly priority: CardPriority;
  readonly targetColumnId: string;
  readonly targetColumnTitle: string;
  readonly targetSwimlaneId: string | null;
  readonly cardTemplateId: string | null;
  readonly sourceCardId: string | null;
  readonly frequency: RecurrenceFrequency;
  readonly intervalDays: number;
  readonly intervalUnit?: RecurrenceIntervalUnit;
  readonly intervalValue?: number;
  readonly daysOfWeek?: number;
  readonly dayOfMonth?: number | null;
  readonly monthlyPattern?: RecurrenceMonthlyPattern;
  readonly monthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly monthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly nextRunAt: string;
  readonly lastRunAt: string | null;
  readonly isEnabled: boolean;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateRecurringCardRuleRequest {
  readonly name: string;
  readonly titlePattern: string;
  readonly descriptionMarkdown?: string | null;
  readonly priority: CardPriority;
  readonly targetColumnId: string;
  readonly targetSwimlaneId?: string | null;
  readonly cardTemplateId?: string | null;
  readonly sourceCardId?: string | null;
  readonly frequency: RecurrenceFrequency;
  readonly intervalDays: number;
  readonly intervalUnit?: RecurrenceIntervalUnit;
  readonly intervalValue?: number;
  readonly daysOfWeek?: number;
  readonly dayOfMonth?: number | null;
  readonly monthlyPattern?: RecurrenceMonthlyPattern;
  readonly monthlyOrdinal?: RecurrenceMonthlyOrdinal | null;
  readonly monthlyDayType?: RecurrenceMonthlyDayType | null;
  readonly nextRunAt?: string | null;
  readonly isEnabled?: boolean;
}

export type UpdateRecurringCardRuleRequest = CreateRecurringCardRuleRequest;

export interface BoardAutomationRuleDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly isEnabled: boolean;
  readonly triggerType: AutomationTriggerType;
  readonly triggerColumnId: string | null;
  readonly triggerStage: ColumnStage | null;
  readonly actionType: AutomationActionType;
  readonly actionColumnId: string | null;
  readonly actionLabelId: string | null;
  readonly actionUserId: string | null;
  readonly actionPriority: CardPriority | null;
  readonly actionMessage: string | null;
  readonly executionCount: number;
  readonly lastTriggeredAt: string | null;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateBoardAutomationRuleRequest {
  readonly name: string;
  readonly isEnabled: boolean;
  readonly triggerType: AutomationTriggerType;
  readonly triggerColumnId?: string | null;
  readonly triggerStage?: ColumnStage | null;
  readonly actionType: AutomationActionType;
  readonly actionColumnId?: string | null;
  readonly actionLabelId?: string | null;
  readonly actionUserId?: string | null;
  readonly actionPriority?: CardPriority | null;
  readonly actionMessage?: string | null;
}

export type UpdateBoardAutomationRuleRequest = CreateBoardAutomationRuleRequest;

export interface BoardWebhookDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly url: string;
  readonly format: WebhookFormat;
  readonly isEnabled: boolean;
  readonly hasSecret: boolean;
  readonly events: readonly string[];
  readonly lastDeliveredAt: string | null;
  readonly lastStatusCode: number | null;
  readonly lastError: string | null;
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateBoardWebhookRequest {
  readonly name: string;
  readonly url: string;
  readonly format: WebhookFormat;
  readonly isEnabled: boolean;
  readonly secret?: string | null;
  readonly events?: readonly string[];
}

export interface UpdateBoardWebhookRequest {
  readonly name: string;
  readonly url: string;
  readonly format: WebhookFormat;
  readonly isEnabled: boolean;
  readonly secret?: string | null;
  readonly clearSecret?: boolean;
  readonly events?: readonly string[];
}

export interface WebhookSendResult {
  readonly success: boolean;
  readonly statusCode: number;
  readonly error: string | null;
}
