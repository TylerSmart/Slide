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

export type AutomationTriggerType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10;

export const AutomationTriggerTypes = {
  CardCreated: 0 as AutomationTriggerType,
  CardMovedToColumn: 1 as AutomationTriggerType,
  CardMovedToStage: 2 as AutomationTriggerType,
  ChecklistCompleted: 3 as AutomationTriggerType,
  DueDateApproaching: 4 as AutomationTriggerType,
  AllChildCardsCompleted: 5 as AutomationTriggerType,
  CardStaleInColumn: 6 as AutomationTriggerType,
  CardUnblocked: 7 as AutomationTriggerType,
  LabelAdded: 8 as AutomationTriggerType,
  CardFlagged: 9 as AutomationTriggerType,
  CardOverdue: 10 as AutomationTriggerType,
} as const;

export type AutomationActionType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12;

export const AutomationActionTypes = {
  MoveToColumn: 0 as AutomationActionType,
  AddLabel: 1 as AutomationActionType,
  AssignMember: 2 as AutomationActionType,
  SetPriority: 3 as AutomationActionType,
  StopActiveTimers: 4 as AutomationActionType,
  ArchiveCard: 5 as AutomationActionType,
  SendNotification: 6 as AutomationActionType,
  AssignActorIfUnassigned: 7 as AutomationActionType,
  RemoveLabel: 8 as AutomationActionType,
  SetDueDateOffset: 9 as AutomationActionType,
  AddComment: 10 as AutomationActionType,
  SetFlag: 11 as AutomationActionType,
  SetCustomField: 12 as AutomationActionType,
} as const;

export type WebhookFormat = 0 | 1 | 2 | 3 | 4 | 5;

export const WebhookFormats = {
  GenericJson: 0 as WebhookFormat,
  Discord: 1 as WebhookFormat,
  Slack: 2 as WebhookFormat,
  Ntfy: 3 as WebhookFormat,
  Gotify: 4 as WebhookFormat,
  Mattermost: 5 as WebhookFormat,
} as const;

export type WebhookDeliveryStatus = 0 | 1 | 2 | 3;

export const WebhookDeliveryStatuses = {
  Pending: 0 as WebhookDeliveryStatus,
  Succeeded: 1 as WebhookDeliveryStatus,
  Failed: 2 as WebhookDeliveryStatus,
  DeadLettered: 3 as WebhookDeliveryStatus,
} as const;

export type InboundWebhookProvider = 0 | 1 | 2 | 3;

export const InboundWebhookProviders = {
  Generic: 0 as InboundWebhookProvider,
  GitHub: 1 as InboundWebhookProvider,
  GitLab: 2 as InboundWebhookProvider,
  UptimeKuma: 3 as InboundWebhookProvider,
} as const;

export interface AutomationConditionDto {
  readonly field: string;
  readonly operator: string;
  readonly value?: string | null;
}

export interface AutomationActionSpecDto {
  readonly actionType: AutomationActionType;
  readonly actionColumnId?: string | null;
  readonly actionLabelId?: string | null;
  readonly actionUserId?: string | null;
  readonly actionPriority?: CardPriority | null;
  readonly actionMessage?: string | null;
  readonly actionDueDateOffsetDays?: number | null;
  readonly actionFlagValue?: boolean | null;
  readonly actionCustomFieldId?: string | null;
  readonly actionCustomFieldValue?: string | null;
}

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
  readonly triggerStaleHours?: number | null;
  readonly triggerLabelId?: string | null;
  readonly conditions?: readonly AutomationConditionDto[] | null;
  readonly actions?: readonly AutomationActionSpecDto[] | null;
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

export interface BoardAutomationExecutionDto {
  readonly id: string;
  readonly boardId: string;
  readonly ruleId: string;
  readonly ruleName: string;
  readonly cardId: string | null;
  readonly cardKey: string | null;
  readonly triggerType: string;
  readonly summary: string;
  readonly succeeded: boolean;
  readonly errorMessage: string | null;
  readonly executedAt: string;
}

export interface CreateBoardAutomationRuleRequest {
  readonly name: string;
  readonly isEnabled: boolean;
  readonly triggerType: AutomationTriggerType;
  readonly triggerColumnId?: string | null;
  readonly triggerStage?: ColumnStage | null;
  readonly triggerStaleHours?: number | null;
  readonly triggerLabelId?: string | null;
  readonly conditions?: readonly AutomationConditionDto[] | null;
  readonly actions?: readonly AutomationActionSpecDto[] | null;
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

export interface BoardWebhookDeliveryDto {
  readonly id: string;
  readonly boardId: string;
  readonly webhookId: string;
  readonly webhookName: string;
  readonly eventType: string;
  readonly status: WebhookDeliveryStatus;
  readonly attemptCount: number;
  readonly nextAttemptAt: string;
  readonly lastStatusCode: number | null;
  readonly lastError: string | null;
  readonly createdAt: string;
  readonly completedAt: string | null;
}

export interface BoardInboundWebhookDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly provider: InboundWebhookProvider;
  readonly targetColumnId: string;
  readonly targetColumnTitle: string;
  readonly defaultWorkItemTypeId: string | null;
  readonly hasSecret: boolean;
  readonly isEnabled: boolean;
  readonly lastReceivedAt: string | null;
  readonly createdAt: string;
}

export interface CreatedBoardInboundWebhookDto {
  readonly webhook: BoardInboundWebhookDto;
  readonly plaintextToken: string;
  readonly endpointPath: string;
}

export interface CreateBoardInboundWebhookRequest {
  readonly name: string;
  readonly provider: InboundWebhookProvider;
  readonly targetColumnId: string;
  readonly defaultWorkItemTypeId?: string | null;
  readonly secret?: string | null;
  readonly isEnabled?: boolean;
}
