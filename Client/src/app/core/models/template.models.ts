import type { AutomationActionType, AutomationTriggerType } from './automation.models';
import type {
  BoardBackgroundType,
  BoardFeatureSettingsDto,
  CardDensity,
  CardPriority,
  ColumnStage,
  CustomFieldType,
} from './board.models';

export interface BoardTemplateColumnDef {
  readonly title: string;
  readonly stage: ColumnStage;
  readonly color: string | null;
  readonly wipLimit: number | null;
  readonly enforceWipLimit: boolean;
}

export interface BoardTemplateLabelDef {
  readonly name: string;
  readonly color: string;
}

export interface BoardTemplateCustomFieldDef {
  readonly name: string;
  readonly fieldType: CustomFieldType;
  readonly options: readonly string[];
  readonly showOnCardFace: boolean;
}

export interface BoardTemplateAutomationDef {
  readonly name: string;
  readonly triggerType: AutomationTriggerType;
  readonly triggerStage: ColumnStage | null;
  readonly actionType: AutomationActionType;
  readonly actionPriority?: CardPriority | null;
  readonly actionMessage?: string | null;
}

export interface BoardTemplateDto {
  readonly templateKey: string;
  readonly id: string | null;
  readonly isBuiltIn: boolean;
  readonly name: string;
  readonly description: string | null;
  readonly icon: string;
  readonly accentColor: string;
  readonly backgroundType: BoardBackgroundType;
  readonly defaultCardDensity: CardDensity;
  readonly columns: readonly BoardTemplateColumnDef[];
  readonly labels: readonly BoardTemplateLabelDef[];
  readonly customFields: readonly BoardTemplateCustomFieldDef[];
  readonly createdAt: string | null;
  readonly featureSettings?: BoardFeatureSettingsDto | null;
  readonly automations?: readonly BoardTemplateAutomationDef[] | null;
}

export interface SaveBoardAsTemplateRequest {
  readonly name: string;
  readonly description?: string | null;
}

export interface CreateBoardFromTemplateRequest {
  readonly templateKey: string;
  readonly title: string;
  readonly keyPrefix?: string | null;
  readonly folderId?: string | null;
  readonly timeZoneId?: string | null;
}

export interface CardTemplateChecklistDef {
  readonly title: string;
  readonly items: readonly string[];
}

export interface CardTemplateDto {
  readonly id: string;
  readonly boardId: string;
  readonly name: string;
  readonly titlePattern: string;
  readonly descriptionMarkdown: string | null;
  readonly priority: CardPriority;
  readonly storyPoints: number | null;
  readonly coverColor: string | null;
  readonly labelIds: readonly string[];
  readonly checklists: readonly CardTemplateChecklistDef[];
  readonly createdAt: string;
  readonly modifiedAt: string;
}

export interface CreateCardTemplateRequest {
  readonly name: string;
  readonly titlePattern: string;
  readonly descriptionMarkdown?: string | null;
  readonly priority: CardPriority;
  readonly storyPoints?: number | null;
  readonly coverColor?: string | null;
  readonly labelIds?: readonly string[];
  readonly checklists?: readonly CardTemplateChecklistDef[];
}

export type UpdateCardTemplateRequest = CreateCardTemplateRequest;

export interface InstantiateCardTemplateRequest {
  readonly columnId: string;
  readonly swimlaneId?: string | null;
  readonly titleOverride?: string | null;
}
