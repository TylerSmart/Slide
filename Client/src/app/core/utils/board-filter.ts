import { isIsoDateDueSoon, isIsoDateOverdue, isIsoDateToday, toDateOnly } from '../api/iso-date';
import {
  BoardCustomFieldDto,
  BoardDetailDto,
  CardPriorities,
  CardRecurrenceFrequencies,
  ColumnStage,
  ColumnStages,
  CustomFieldTypes,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import { resolveBoardFeatures, resolveResolutionOptions } from './board-features';
import { getDaysInColumn } from './column-age';
import { compareOrdinal } from './ordinal';

export type FilterLogic = 'and' | 'or';

export type FilterOperator =
  | 'is'
  | 'is_not'
  | 'in'
  | 'not_in'
  | 'contains'
  | 'not_contains'
  | 'starts_with'
  | 'has_any'
  | 'has_all'
  | 'has_none'
  | 'eq'
  | 'neq'
  | 'gt'
  | 'gte'
  | 'lt'
  | 'lte'
  | 'on'
  | 'before'
  | 'on_or_before'
  | 'after'
  | 'on_or_after'
  | 'is_true'
  | 'is_false'
  | 'is_empty'
  | 'is_not_empty';

export interface BoardFilterRule {
  readonly kind: 'rule';
  readonly id: string;
  readonly field: string;
  readonly operator: FilterOperator;
  readonly value?: string | number | boolean | null;
  readonly values?: readonly string[];
}

export interface BoardFilterGroup {
  readonly kind: 'group';
  readonly id: string;
  readonly logic: FilterLogic;
  readonly conditions: readonly BoardFilterCondition[];
}

export type BoardFilterCondition = BoardFilterRule | BoardFilterGroup;

export type FilterFieldGroup = 'core' | 'people' | 'planning' | 'activity' | 'custom';

export const FILTER_FIELD_GROUP_LABELS: Readonly<Record<FilterFieldGroup, string>> = {
  core: 'Core & Workflow',
  people: 'People & Tags',
  planning: 'Planning & Schedule',
  activity: 'Activity & Metrics',
  custom: 'Custom Fields',
};

export interface FilterOperatorOption {
  readonly value: FilterOperator;
  readonly label: string;
  readonly valueMode: 'none' | 'single' | 'multi';
}

export interface FilterFieldOption {
  readonly value: string;
  readonly label: string;
}

export type FilterFieldValueType =
  'text' | 'number' | 'date' | 'select' | 'multi' | 'boolean' | 'enum';

export interface FilterFieldDefinition {
  readonly id: string;
  readonly label: string;
  readonly group: FilterFieldGroup;
  readonly valueType: FilterFieldValueType;
  readonly operators: readonly FilterOperatorOption[];
  readonly options?: readonly FilterFieldOption[];
  readonly customField?: BoardCustomFieldDto;
  readonly placeholder?: string;
}

export interface FilterEvaluationContext {
  readonly board: BoardDetailDto;
  readonly columnStageMap: ReadonlyMap<string, ColumnStage>;
  readonly doneColIds: ReadonlySet<string>;
  readonly customFieldMap: ReadonlyMap<string, BoardCustomFieldDto>;
  readonly nowMs: number;
}

const VALID_OPERATORS = new Set<FilterOperator>([
  'is',
  'is_not',
  'in',
  'not_in',
  'contains',
  'not_contains',
  'starts_with',
  'has_any',
  'has_all',
  'has_none',
  'eq',
  'neq',
  'gt',
  'gte',
  'lt',
  'lte',
  'on',
  'before',
  'on_or_before',
  'after',
  'on_or_after',
  'is_true',
  'is_false',
  'is_empty',
  'is_not_empty',
]);

const UNARY_OPERATORS = new Set<FilterOperator>([
  'is_true',
  'is_false',
  'is_empty',
  'is_not_empty',
]);

const MULTI_VALUE_OPERATORS = new Set<FilterOperator>([
  'in',
  'not_in',
  'has_any',
  'has_all',
  'has_none',
]);

const TEXT_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'contains', label: 'contains', valueMode: 'single' },
  { value: 'not_contains', label: 'does not contain', valueMode: 'single' },
  { value: 'is', label: 'is', valueMode: 'single' },
  { value: 'is_not', label: 'is not', valueMode: 'single' },
  { value: 'starts_with', label: 'starts with', valueMode: 'single' },
  { value: 'is_empty', label: 'is empty', valueMode: 'none' },
  { value: 'is_not_empty', label: 'is not empty', valueMode: 'none' },
];

const SELECT_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'is', label: 'is', valueMode: 'single' },
  { value: 'is_not', label: 'is not', valueMode: 'single' },
  { value: 'in', label: 'is any of', valueMode: 'multi' },
  { value: 'not_in', label: 'is none of', valueMode: 'multi' },
];

const OPTIONAL_SELECT_OPERATORS: readonly FilterOperatorOption[] = [
  ...SELECT_OPERATORS,
  { value: 'is_empty', label: 'is empty', valueMode: 'none' },
  { value: 'is_not_empty', label: 'is not empty', valueMode: 'none' },
];

const COLLECTION_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'has_any', label: 'has any of', valueMode: 'multi' },
  { value: 'has_all', label: 'has all of', valueMode: 'multi' },
  { value: 'has_none', label: 'has none of', valueMode: 'multi' },
  { value: 'is_empty', label: 'is empty', valueMode: 'none' },
  { value: 'is_not_empty', label: 'is not empty', valueMode: 'none' },
];

const PRIORITY_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'is', label: 'is', valueMode: 'single' },
  { value: 'is_not', label: 'is not', valueMode: 'single' },
  { value: 'in', label: 'is any of', valueMode: 'multi' },
  { value: 'not_in', label: 'is none of', valueMode: 'multi' },
  { value: 'gte', label: 'is at least', valueMode: 'single' },
  { value: 'lte', label: 'is at most', valueMode: 'single' },
];

const NUMBER_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'eq', label: '=', valueMode: 'single' },
  { value: 'neq', label: '≠', valueMode: 'single' },
  { value: 'gt', label: '>', valueMode: 'single' },
  { value: 'gte', label: '≥', valueMode: 'single' },
  { value: 'lt', label: '<', valueMode: 'single' },
  { value: 'lte', label: '≤', valueMode: 'single' },
  { value: 'is_empty', label: 'is empty', valueMode: 'none' },
  { value: 'is_not_empty', label: 'is not empty', valueMode: 'none' },
];

const DATE_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'on', label: 'is on', valueMode: 'single' },
  { value: 'before', label: 'is before', valueMode: 'single' },
  { value: 'on_or_before', label: 'on or before', valueMode: 'single' },
  { value: 'after', label: 'is after', valueMode: 'single' },
  { value: 'on_or_after', label: 'on or after', valueMode: 'single' },
  { value: 'is_empty', label: 'is empty', valueMode: 'none' },
  { value: 'is_not_empty', label: 'is not empty', valueMode: 'none' },
];

const BOOLEAN_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'is_true', label: 'is yes', valueMode: 'none' },
  { value: 'is_false', label: 'is no', valueMode: 'none' },
];

const ENUM_ONLY_OPERATORS: readonly FilterOperatorOption[] = [
  { value: 'is', label: 'is', valueMode: 'single' },
  { value: 'is_not', label: 'is not', valueMode: 'single' },
];

let conditionCounter = 1;
function nextConditionId(prefix: 'r' | 'g'): string {
  conditionCounter += 1;
  return `${prefix}-${Date.now().toString(36)}-${conditionCounter.toString(36)}`;
}

const PRIORITY_OPTIONS: readonly FilterFieldOption[] = [
  { value: String(CardPriorities.Urgent), label: 'Urgent' },
  { value: String(CardPriorities.High), label: 'High' },
  { value: String(CardPriorities.Medium), label: 'Medium' },
  { value: String(CardPriorities.Low), label: 'Low' },
  { value: String(CardPriorities.None), label: 'None' },
];

const STAGE_OPTIONS: readonly FilterFieldOption[] = [
  { value: String(ColumnStages.Backlog), label: 'Backlog' },
  { value: String(ColumnStages.Active), label: 'Active' },
  { value: String(ColumnStages.Done), label: 'Done' },
];

const DUE_STATE_OPTIONS: readonly FilterFieldOption[] = [
  { value: 'overdue', label: 'Overdue' },
  { value: 'dueToday', label: 'Due Today' },
  { value: 'dueSoon', label: 'Due Next 7 Days' },
  { value: 'scheduled', label: 'Scheduled' },
  { value: 'unscheduled', label: 'Unscheduled' },
];

const RECURRENCE_OPTIONS: readonly FilterFieldOption[] = [
  { value: 'any', label: 'Any repeating' },
  { value: 'none', label: 'One-time' },
  { value: String(CardRecurrenceFrequencies.Daily), label: 'Daily' },
  { value: String(CardRecurrenceFrequencies.Weekly), label: 'Weekly' },
  { value: String(CardRecurrenceFrequencies.Biweekly), label: 'Biweekly' },
  { value: String(CardRecurrenceFrequencies.Monthly), label: 'Monthly' },
  { value: String(CardRecurrenceFrequencies.Yearly), label: 'Yearly' },
  { value: String(CardRecurrenceFrequencies.Custom), label: 'Custom' },
];

const CHECKLIST_STATE_OPTIONS: readonly FilterFieldOption[] = [
  { value: 'has_incomplete', label: 'Has incomplete items' },
  { value: 'all_complete', label: 'All items complete' },
  { value: 'has_items', label: 'Has checklist items' },
  { value: 'none', label: 'No checklist items' },
];

export function isUnaryOperator(op: FilterOperator): boolean {
  return UNARY_OPERATORS.has(op);
}

export function isMultiValueOperator(op: FilterOperator): boolean {
  return MULTI_VALUE_OPERATORS.has(op);
}

export function getFilterFieldDefinitions(board: BoardDetailDto): readonly FilterFieldDefinition[] {
  const f = resolveBoardFeatures(board);
  const columns = [...board.columns]
    .filter((c) => !c.isArchived)
    .sort((a, b) => compareOrdinal(a.position, b.position));
  const columnOptions: FilterFieldOption[] = columns.map((c) => ({ value: c.id, label: c.title }));

  const resolutionSet = new Set<string>(resolveResolutionOptions(board));
  for (const card of board.cards) {
    if (card.resolution?.trim()) {
      resolutionSet.add(card.resolution.trim());
    }
  }
  const resolutionOptions: FilterFieldOption[] = [...resolutionSet].map((res) => ({
    value: res,
    label: res,
  }));

  const fields: FilterFieldDefinition[] = [
    {
      id: 'column',
      label: 'Status',
      group: 'core',
      valueType: 'select',
      operators: SELECT_OPERATORS,
      options: columnOptions,
    },
    {
      id: 'stage',
      label: 'Stage',
      group: 'core',
      valueType: 'select',
      operators: SELECT_OPERATORS,
      options: STAGE_OPTIONS,
    },
    {
      id: 'title',
      label: 'Title',
      group: 'core',
      valueType: 'text',
      operators: TEXT_OPERATORS,
      placeholder: 'Text in title...',
    },
    {
      id: 'cardKey',
      label: 'Key',
      group: 'core',
      valueType: 'text',
      operators: TEXT_OPERATORS,
      placeholder: `e.g. ${board.keyPrefix}-12`,
    },
  ];

  if (f.workItemTypes && (board.workItemTypes?.length ?? 0) > 0) {
    const typeOptions = [...(board.workItemTypes ?? [])]
      .sort((a, b) => compareOrdinal(a.position, b.position))
      .map((t) => ({ value: t.id, label: t.name }));
    fields.push({
      id: 'workType',
      label: 'Work Type',
      group: 'core',
      valueType: 'select',
      operators: OPTIONAL_SELECT_OPERATORS,
      options: typeOptions,
    });
  }

  fields.push({
    id: 'blocked',
    label: 'Blocked',
    group: 'core',
    valueType: 'boolean',
    operators: BOOLEAN_OPERATORS,
  });

  fields.push({
    id: 'flagged',
    label: 'Flagged',
    group: 'core',
    valueType: 'boolean',
    operators: BOOLEAN_OPERATORS,
  });

  fields.push({
    id: 'resolution',
    label: 'Resolution',
    group: 'core',
    valueType: 'select',
    operators: OPTIONAL_SELECT_OPERATORS,
    options: resolutionOptions,
  });

  if (f.hierarchy) {
    const epicOptions = board.cards
      .filter((c) => !c.isArchived && (c.workItemTypeHierarchyLevel ?? 0) >= 1)
      .sort((a, b) => a.cardKey.localeCompare(b.cardKey))
      .map((c) => ({ value: c.id, label: `${c.cardKey} · ${c.title}` }));
    if (epicOptions.length > 0) {
      fields.push({
        id: 'parent',
        label: 'Parent Epic',
        group: 'core',
        valueType: 'select',
        operators: OPTIONAL_SELECT_OPERATORS,
        options: epicOptions,
      });
    }
  }

  if (board.swimlanes.length > 0) {
    const laneOptions = [...board.swimlanes]
      .filter((l) => !l.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position))
      .map((l) => ({ value: l.id, label: l.title }));
    fields.push({
      id: 'swimlane',
      label: 'Swimlane',
      group: 'core',
      valueType: 'select',
      operators: OPTIONAL_SELECT_OPERATORS,
      options: laneOptions,
    });
  }

  if (f.assignees) {
    fields.push({
      id: 'assignees',
      label: 'Assignees',
      group: 'people',
      valueType: 'multi',
      operators: COLLECTION_OPERATORS,
      options: board.members.map((m) => ({ value: m.userId, label: m.username })),
    });
  }

  if (f.labels) {
    fields.push({
      id: 'labels',
      label: 'Labels',
      group: 'people',
      valueType: 'multi',
      operators: COLLECTION_OPERATORS,
      options: board.labels.map((l) => ({ value: l.id, label: l.name })),
    });
  }

  if (f.priority) {
    fields.push({
      id: 'priority',
      label: 'Priority',
      group: 'planning',
      valueType: 'select',
      operators: PRIORITY_OPERATORS,
      options: PRIORITY_OPTIONS,
    });
  }

  if (f.dates || f.recurrence) {
    fields.push(
      {
        id: 'dueState',
        label: 'Due State',
        group: 'planning',
        valueType: 'enum',
        operators: ENUM_ONLY_OPERATORS,
        options: DUE_STATE_OPTIONS,
      },
      {
        id: 'dueDate',
        label: 'Due Date',
        group: 'planning',
        valueType: 'date',
        operators: DATE_OPERATORS,
      },
    );
  }

  if (f.dates) {
    fields.push({
      id: 'startDate',
      label: 'Start Date',
      group: 'planning',
      valueType: 'date',
      operators: DATE_OPERATORS,
    });
  }

  fields.push({
    id: 'completedAt',
    label: 'Completed Date',
    group: 'planning',
    valueType: 'date',
    operators: DATE_OPERATORS,
  });

  if (f.recurrence) {
    fields.push({
      id: 'recurrence',
      label: 'Repeat',
      group: 'planning',
      valueType: 'enum',
      operators: ENUM_ONLY_OPERATORS,
      options: RECURRENCE_OPTIONS,
    });
  }

  if (f.storyPoints) {
    fields.push({
      id: 'storyPoints',
      label: 'Story Points',
      group: 'planning',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Points',
    });
  }

  if (f.columnAge) {
    fields.push({
      id: 'inColumnDays',
      label: 'Days in Column',
      group: 'activity',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Days',
    });
  }

  if (f.timeTracking) {
    fields.push({
      id: 'trackedMinutes',
      label: 'Tracked Minutes',
      group: 'activity',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Minutes',
    });
  }

  if (f.checklists) {
    fields.push({
      id: 'checklist',
      label: 'Checklist',
      group: 'activity',
      valueType: 'enum',
      operators: ENUM_ONLY_OPERATORS,
      options: CHECKLIST_STATE_OPTIONS,
    });
  }

  if (f.comments) {
    fields.push({
      id: 'comments',
      label: 'Comment Count',
      group: 'activity',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Count',
    });
  }

  if (f.attachments) {
    fields.push({
      id: 'attachments',
      label: 'Attachment Count',
      group: 'activity',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Count',
    });
  }

  if (f.links) {
    fields.push({
      id: 'links',
      label: 'Link Count',
      group: 'activity',
      valueType: 'number',
      operators: NUMBER_OPERATORS,
      placeholder: 'Count',
    });
  }

  fields.push(
    {
      id: 'createdAt',
      label: 'Created Date',
      group: 'activity',
      valueType: 'date',
      operators: DATE_OPERATORS,
    },
    {
      id: 'modifiedAt',
      label: 'Updated Date',
      group: 'activity',
      valueType: 'date',
      operators: DATE_OPERATORS,
    },
  );

  for (const cf of board.customFields) {
    const id = `cf:${cf.id}`;
    switch (cf.fieldType) {
      case CustomFieldTypes.Number:
        fields.push({
          id,
          label: cf.name,
          group: 'custom',
          valueType: 'number',
          operators: NUMBER_OPERATORS,
          customField: cf,
          placeholder: cf.name,
        });
        break;
      case CustomFieldTypes.Date:
        fields.push({
          id,
          label: cf.name,
          group: 'custom',
          valueType: 'date',
          operators: DATE_OPERATORS,
          customField: cf,
        });
        break;
      case CustomFieldTypes.Checkbox:
        fields.push({
          id,
          label: cf.name,
          group: 'custom',
          valueType: 'boolean',
          operators: BOOLEAN_OPERATORS,
          customField: cf,
        });
        break;
      case CustomFieldTypes.Dropdown:
        fields.push({
          id,
          label: cf.name,
          group: 'custom',
          valueType: 'select',
          operators: OPTIONAL_SELECT_OPERATORS,
          options: cf.options.map((opt) => ({ value: opt, label: opt })),
          customField: cf,
        });
        break;
      default:
        fields.push({
          id,
          label: cf.name,
          group: 'custom',
          valueType: 'text',
          operators: TEXT_OPERATORS,
          customField: cf,
          placeholder: cf.name,
        });
        break;
    }
  }

  return fields;
}

export function defaultOperatorForField(def?: FilterFieldDefinition): FilterOperator {
  return def?.operators[0]?.value ?? 'is';
}

export function createEmptyFilterGroup(logic: FilterLogic = 'and'): BoardFilterGroup {
  return {
    kind: 'group',
    id: nextConditionId('g'),
    logic,
    conditions: [],
  };
}

export function createFilterRule(
  field: string,
  operator: FilterOperator = 'is',
  value?: string | number | boolean | null,
  values?: readonly string[],
): BoardFilterRule {
  return {
    kind: 'rule',
    id: nextConditionId('r'),
    field,
    operator,
    ...(value !== undefined ? { value } : {}),
    ...(values !== undefined ? { values } : {}),
  };
}

export function createNestedFilterGroup(
  logic: FilterLogic,
  initialField = 'column',
  initialOperator: FilterOperator = 'is',
): BoardFilterGroup {
  return {
    kind: 'group',
    id: nextConditionId('g'),
    logic,
    conditions: [createFilterRule(initialField, initialOperator)],
  };
}

export function isFilterRuleComplete(rule: BoardFilterRule): boolean {
  if (!rule.field || !VALID_OPERATORS.has(rule.operator)) {
    return false;
  }
  if (isUnaryOperator(rule.operator)) {
    return true;
  }
  if (isMultiValueOperator(rule.operator)) {
    return Boolean(rule.values && rule.values.length > 0);
  }
  if (rule.value === null || rule.value === undefined) {
    return false;
  }
  if (typeof rule.value === 'string') {
    return rule.value.trim().length > 0;
  }
  if (typeof rule.value === 'number') {
    return Number.isFinite(rule.value);
  }
  return true;
}

export function countActiveFilterRules(group: BoardFilterGroup | null | undefined): number {
  if (!group) {
    return 0;
  }
  let count = 0;
  for (const cond of group.conditions) {
    if (cond.kind === 'rule') {
      if (isFilterRuleComplete(cond)) {
        count += 1;
      }
    } else {
      count += countActiveFilterRules(cond);
    }
  }
  return count;
}

export function hasActiveFilterGroup(group: BoardFilterGroup | null | undefined): boolean {
  return countActiveFilterRules(group) > 0;
}

export function pruneFilterGroup(group: BoardFilterGroup): BoardFilterGroup {
  const next: BoardFilterCondition[] = [];
  for (const cond of group.conditions) {
    if (cond.kind === 'rule') {
      if (isFilterRuleComplete(cond)) {
        next.push(cond);
      }
    } else {
      const prunedChild = pruneFilterGroup(cond);
      if (prunedChild.conditions.length > 0) {
        next.push(prunedChild);
      }
    }
  }
  return {
    ...group,
    conditions: next,
  };
}

export function createFilterEvaluationContext(
  board: BoardDetailDto,
  nowMs: number = Date.now(),
): FilterEvaluationContext {
  const columnStageMap = new Map<string, ColumnStage>();
  const doneColIds = new Set<string>();
  for (const col of board.columns) {
    columnStageMap.set(col.id, col.stage);
    if (col.stage === ColumnStages.Done) {
      doneColIds.add(col.id);
    }
  }
  const customFieldMap = new Map<string, BoardCustomFieldDto>();
  for (const cf of board.customFields) {
    customFieldMap.set(cf.id, cf);
  }
  return {
    board,
    columnStageMap,
    doneColIds,
    customFieldMap,
    nowMs,
  };
}

export function evaluateFilterGroup(
  card: CardSummaryDto,
  group: BoardFilterGroup | null | undefined,
  ctx: FilterEvaluationContext,
): boolean {
  if (!group || group.conditions.length === 0) {
    return true;
  }

  const effectiveResults: boolean[] = [];
  for (const cond of group.conditions) {
    if (cond.kind === 'rule') {
      if (!isFilterRuleComplete(cond)) {
        continue;
      }
      effectiveResults.push(evaluateRule(card, cond, ctx));
    } else {
      if (!hasActiveFilterGroup(cond)) {
        continue;
      }
      effectiveResults.push(evaluateFilterGroup(card, cond, ctx));
    }
  }

  if (effectiveResults.length === 0) {
    return true;
  }
  return group.logic === 'or' ? effectiveResults.some(Boolean) : effectiveResults.every(Boolean);
}

function normalizeDayString(iso: string | null | undefined, isTimestamp: boolean): string | null {
  if (!iso) {
    return null;
  }
  const trimmed = iso.trim();
  if (!trimmed) {
    return null;
  }
  if (!isTimestamp && /^\d{4}-\d{2}-\d{2}/.test(trimmed)) {
    return trimmed.slice(0, 10);
  }
  const parsedMs = Date.parse(trimmed);
  if (Number.isNaN(parsedMs)) {
    return /^\d{4}-\d{2}-\d{2}/.test(trimmed) ? trimmed.slice(0, 10) : null;
  }
  return toDateOnly(new Date(parsedMs));
}

function matchText(actual: string | null | undefined, rule: BoardFilterRule): boolean {
  const str = actual ?? '';
  if (rule.operator === 'is_empty') {
    return str.trim().length === 0;
  }
  if (rule.operator === 'is_not_empty') {
    return str.trim().length > 0;
  }
  const needle = String(rule.value ?? '')
    .trim()
    .toLowerCase();
  const haystack = str.toLowerCase();
  switch (rule.operator) {
    case 'contains':
      return haystack.includes(needle);
    case 'not_contains':
      return !haystack.includes(needle);
    case 'is':
      return haystack === needle;
    case 'is_not':
      return haystack !== needle;
    case 'starts_with':
      return haystack.startsWith(needle);
    default:
      return true;
  }
}

function matchSingleSelect(actual: string | null | undefined, rule: BoardFilterRule): boolean {
  const val = actual ?? null;
  if (rule.operator === 'is_empty') {
    return val === null || val === '';
  }
  if (rule.operator === 'is_not_empty') {
    return val !== null && val !== '';
  }
  const target = rule.value !== null && rule.value !== undefined ? String(rule.value) : '';
  const values = rule.values ?? [];
  switch (rule.operator) {
    case 'is':
      return val === target;
    case 'is_not':
      return val !== target;
    case 'in':
      return val !== null && values.includes(val);
    case 'not_in':
      return val === null || !values.includes(val);
    default:
      return true;
  }
}

function matchCollection(actualIds: readonly string[], rule: BoardFilterRule): boolean {
  if (rule.operator === 'is_empty') {
    return actualIds.length === 0;
  }
  if (rule.operator === 'is_not_empty') {
    return actualIds.length > 0;
  }
  const targetIds = rule.values ?? [];
  switch (rule.operator) {
    case 'has_any':
      return targetIds.some((id) => actualIds.includes(id));
    case 'has_all':
      return targetIds.every((id) => actualIds.includes(id));
    case 'has_none':
      return !targetIds.some((id) => actualIds.includes(id));
    default:
      return true;
  }
}

function matchNumber(actual: number | null | undefined, rule: BoardFilterRule): boolean {
  if (rule.operator === 'is_empty') {
    return actual === null || actual === undefined;
  }
  if (rule.operator === 'is_not_empty') {
    return actual !== null && actual !== undefined;
  }
  const target = Number(rule.value);
  if (Number.isNaN(target)) {
    return true;
  }
  if (actual === null || actual === undefined) {
    return false;
  }
  switch (rule.operator) {
    case 'eq':
      return actual === target;
    case 'neq':
      return actual !== target;
    case 'gt':
      return actual > target;
    case 'gte':
      return actual >= target;
    case 'lt':
      return actual < target;
    case 'lte':
      return actual <= target;
    default:
      return true;
  }
}

function matchDate(
  actualIso: string | null | undefined,
  rule: BoardFilterRule,
  isTimestamp: boolean,
): boolean {
  const actualDay = normalizeDayString(actualIso, isTimestamp);
  if (rule.operator === 'is_empty') {
    return actualDay === null;
  }
  if (rule.operator === 'is_not_empty') {
    return actualDay !== null;
  }
  const targetDay = String(rule.value ?? '').slice(0, 10);
  if (!targetDay || actualDay === null) {
    return false;
  }
  switch (rule.operator) {
    case 'on':
      return actualDay === targetDay;
    case 'before':
      return actualDay < targetDay;
    case 'on_or_before':
      return actualDay <= targetDay;
    case 'after':
      return actualDay > targetDay;
    case 'on_or_after':
      return actualDay >= targetDay;
    default:
      return true;
  }
}

function matchBoolean(actual: boolean, rule: BoardFilterRule): boolean {
  return rule.operator === 'is_true' ? actual : !actual;
}

function evaluateRule(
  card: CardSummaryDto,
  rule: BoardFilterRule,
  ctx: FilterEvaluationContext,
): boolean {
  if (rule.field.startsWith('cf:')) {
    const fieldId = rule.field.slice(3);
    const cf = ctx.customFieldMap.get(fieldId);
    if (!cf) {
      return true;
    }
    const val = card.customFieldValues.find((v) => v.customFieldId === fieldId);
    switch (cf.fieldType) {
      case CustomFieldTypes.Number:
        return matchNumber(val?.numberValue ?? null, rule);
      case CustomFieldTypes.Date:
        return matchDate(val?.dateValue ?? null, rule, false);
      case CustomFieldTypes.Checkbox:
        return matchBoolean(val?.boolValue === true, rule);
      case CustomFieldTypes.Dropdown:
        return matchSingleSelect(val?.textValue ?? null, rule);
      default:
        return matchText(val?.textValue ?? null, rule);
    }
  }

  switch (rule.field) {
    case 'column':
      return matchSingleSelect(card.columnId, rule);
    case 'stage': {
      const stage = ctx.columnStageMap.get(card.columnId);
      return matchSingleSelect(stage !== undefined ? String(stage) : null, rule);
    }
    case 'title':
      return matchText(card.title, rule);
    case 'cardKey':
      return matchText(card.cardKey, rule);
    case 'workType':
      return matchSingleSelect(card.workItemTypeId ?? null, rule);
    case 'blocked':
      return matchBoolean(card.isBlocked, rule);
    case 'flagged':
      return matchBoolean(Boolean(card.isFlagged), rule);
    case 'resolution':
      return matchSingleSelect(card.resolution ?? null, rule);
    case 'parent':
      return matchSingleSelect(card.parentCardId ?? null, rule);
    case 'swimlane':
      return matchSingleSelect(card.swimlaneId ?? null, rule);
    case 'assignees':
      return matchCollection(
        card.assignees.map((a) => a.userId),
        rule,
      );
    case 'labels':
      return matchCollection(card.labelIds, rule);
    case 'priority': {
      if (rule.operator === 'gte' || rule.operator === 'lte') {
        const target = Number(rule.value);
        if (Number.isNaN(target)) {
          return true;
        }
        return rule.operator === 'gte' ? card.priority >= target : card.priority <= target;
      }
      return matchSingleSelect(String(card.priority), rule);
    }
    case 'dueState': {
      const target = String(rule.value ?? '');
      let matches = false;
      if (target === 'overdue') {
        matches =
          Boolean(card.dueDate) &&
          !ctx.doneColIds.has(card.columnId) &&
          isIsoDateOverdue(card.dueDate, ctx.nowMs);
      } else if (target === 'dueToday') {
        matches =
          Boolean(card.dueDate) &&
          !ctx.doneColIds.has(card.columnId) &&
          isIsoDateToday(card.dueDate, ctx.nowMs);
      } else if (target === 'dueSoon') {
        matches =
          Boolean(card.dueDate) &&
          !ctx.doneColIds.has(card.columnId) &&
          isIsoDateDueSoon(card.dueDate, 7, ctx.nowMs);
      } else if (target === 'scheduled') {
        matches = Boolean(card.dueDate || card.startDate);
      } else if (target === 'unscheduled') {
        matches = !card.dueDate && !card.startDate;
      }
      return rule.operator === 'is_not' ? !matches : matches;
    }
    case 'dueDate':
      return matchDate(card.dueDate, rule, false);
    case 'startDate':
      return matchDate(card.startDate, rule, false);
    case 'completedAt':
      return matchDate(card.completedAt, rule, true);
    case 'recurrence': {
      const freq = card.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
      const target = String(rule.value ?? '');
      let matches: boolean;
      if (target === 'any') {
        matches = freq !== CardRecurrenceFrequencies.None;
      } else if (target === 'none') {
        matches = freq === CardRecurrenceFrequencies.None;
      } else if (target === String(CardRecurrenceFrequencies.Custom)) {
        matches =
          freq === CardRecurrenceFrequencies.Custom ||
          freq === CardRecurrenceFrequencies.CustomDays;
      } else {
        matches = String(freq) === target;
      }
      return rule.operator === 'is_not' ? !matches : matches;
    }
    case 'storyPoints':
      return matchNumber(card.storyPoints, rule);
    case 'inColumnDays':
      return matchNumber(getDaysInColumn(card, ctx.nowMs), rule);
    case 'trackedMinutes':
      return matchNumber(Math.round(card.totalTrackedSeconds / 60), rule);
    case 'checklist': {
      const total = card.checklistItemCount;
      const done = card.completedChecklistItemCount;
      const target = String(rule.value ?? '');
      let matches: boolean;
      if (target === 'has_incomplete') {
        matches = total > 0 && done < total;
      } else if (target === 'all_complete') {
        matches = total > 0 && done >= total;
      } else if (target === 'has_items') {
        matches = total > 0;
      } else if (target === 'none') {
        matches = total === 0;
      } else {
        matches = false;
      }
      return rule.operator === 'is_not' ? !matches : matches;
    }
    case 'comments':
      return matchNumber(card.commentCount, rule);
    case 'attachments':
      return matchNumber(card.attachmentCount, rule);
    case 'links':
      return matchNumber(card.linkCount, rule);
    case 'createdAt':
      return matchDate(card.createdAt, rule, true);
    case 'modifiedAt':
      return matchDate(card.modifiedAt, rule, true);
    default:
      return true;
  }
}

export function formatFilterRuleLabel(
  rule: BoardFilterRule,
  fields: readonly FilterFieldDefinition[],
): string {
  const def = fields.find((f) => f.id === rule.field);
  const fieldLabel = def?.label ?? rule.field;
  const opLabel = def?.operators.find((o) => o.value === rule.operator)?.label ?? rule.operator;

  if (isUnaryOperator(rule.operator)) {
    return `${fieldLabel} ${opLabel}`;
  }

  const resolveOption = (raw: string): string =>
    def?.options?.find((opt) => opt.value === raw)?.label ?? raw;

  if (isMultiValueOperator(rule.operator)) {
    const labels = (rule.values ?? []).map(resolveOption);
    return `${fieldLabel} ${opLabel} ${labels.join(', ')}`;
  }

  const rawValue = rule.value !== null && rule.value !== undefined ? String(rule.value) : '';
  return `${fieldLabel} ${opLabel} ${resolveOption(rawValue)}`;
}

export function formatFilterGroupSummary(
  group: BoardFilterGroup,
  fields: readonly FilterFieldDefinition[],
): string {
  const joiner = group.logic === 'or' ? ' OR ' : ' AND ';
  const parts: string[] = [];
  for (const cond of group.conditions) {
    if (cond.kind === 'rule') {
      if (isFilterRuleComplete(cond)) {
        parts.push(formatFilterRuleLabel(cond, fields));
      }
    } else if (hasActiveFilterGroup(cond)) {
      const inner = formatFilterGroupSummary(cond, fields);
      if (inner) {
        parts.push(`(${inner})`);
      }
    }
  }
  return parts.join(joiner);
}

export function formatFilterConditionChip(
  cond: BoardFilterCondition,
  fields: readonly FilterFieldDefinition[],
): string {
  if (cond.kind === 'rule') {
    return formatFilterRuleLabel(cond, fields);
  }
  return `(${formatFilterGroupSummary(cond, fields)})`;
}

interface CompactRule {
  readonly f: string;
  readonly o: FilterOperator;
  readonly v?: string | number | boolean | null;
  readonly vs?: readonly string[];
}

interface CompactGroup {
  readonly l: FilterLogic;
  readonly c: readonly (CompactRule | CompactGroup)[];
}

function toCompactGroup(group: BoardFilterGroup): CompactGroup {
  const c: (CompactRule | CompactGroup)[] = [];
  for (const cond of group.conditions) {
    if (cond.kind === 'rule') {
      if (!isFilterRuleComplete(cond)) {
        continue;
      }
      const rule: CompactRule = {
        f: cond.field,
        o: cond.operator,
        ...(isUnaryOperator(cond.operator)
          ? {}
          : isMultiValueOperator(cond.operator)
            ? { vs: cond.values ?? [] }
            : { v: cond.value }),
      };
      c.push(rule);
    } else if (hasActiveFilterGroup(cond)) {
      c.push(toCompactGroup(cond));
    }
  }
  return { l: group.logic, c };
}

function fromCompactGroup(raw: unknown, depth: number): BoardFilterGroup | null {
  if (!raw || typeof raw !== 'object' || depth > 3) {
    return null;
  }
  const obj = raw as Record<string, unknown>;
  const logic: FilterLogic = obj['l'] === 'or' ? 'or' : 'and';
  const items = obj['c'];
  if (!Array.isArray(items)) {
    return null;
  }

  const conditions: BoardFilterCondition[] = [];
  for (const item of items) {
    if (!item || typeof item !== 'object') {
      continue;
    }
    const rec = item as Record<string, unknown>;
    if (Array.isArray(rec['c'])) {
      const nested = fromCompactGroup(rec, depth + 1);
      if (nested && nested.conditions.length > 0) {
        conditions.push(nested);
      }
    } else if (typeof rec['f'] === 'string' && typeof rec['o'] === 'string') {
      const op = rec['o'] as FilterOperator;
      if (!VALID_OPERATORS.has(op)) {
        continue;
      }
      const values = Array.isArray(rec['vs'])
        ? rec['vs'].filter((v): v is string => typeof v === 'string')
        : undefined;
      const valueRaw = rec['v'];
      const value =
        typeof valueRaw === 'string' ||
        typeof valueRaw === 'number' ||
        typeof valueRaw === 'boolean' ||
        valueRaw === null
          ? valueRaw
          : undefined;
      const rule = createFilterRule(rec['f'], op, value, values);
      if (isFilterRuleComplete(rule)) {
        conditions.push(rule);
      }
    }
  }

  return {
    kind: 'group',
    id: nextConditionId('g'),
    logic,
    conditions,
  };
}

export function encodeFilterGroupParam(group: BoardFilterGroup | null | undefined): string {
  if (!group || !hasActiveFilterGroup(group)) {
    return '';
  }
  const compact = toCompactGroup(group);
  if (compact.c.length === 0) {
    return '';
  }
  return JSON.stringify(compact);
}

export function decodeFilterGroupParam(raw: string | null | undefined): BoardFilterGroup {
  if (!raw || !raw.trim()) {
    return createEmptyFilterGroup('and');
  }
  try {
    const parsed = JSON.parse(raw) as unknown;
    return fromCompactGroup(parsed, 0) ?? createEmptyFilterGroup('and');
  } catch {
    return createEmptyFilterGroup('and');
  }
}

function hydrateSavedCondition(raw: unknown, depth: number): BoardFilterCondition | null {
  if (!raw || typeof raw !== 'object' || depth > 3) {
    return null;
  }
  const obj = raw as Record<string, unknown>;
  if (obj['kind'] === 'group' || Array.isArray(obj['conditions'])) {
    const logic: FilterLogic = obj['logic'] === 'or' ? 'or' : 'and';
    const rawConditions = Array.isArray(obj['conditions']) ? obj['conditions'] : [];
    const conditions = rawConditions
      .map((item) => hydrateSavedCondition(item, depth + 1))
      .filter((item): item is BoardFilterCondition => item !== null);
    return {
      kind: 'group',
      id: typeof obj['id'] === 'string' && obj['id'] ? obj['id'] : nextConditionId('g'),
      logic,
      conditions,
    };
  }
  if (typeof obj['field'] === 'string' && typeof obj['operator'] === 'string') {
    const op = obj['operator'] as FilterOperator;
    if (!VALID_OPERATORS.has(op)) {
      return null;
    }
    const values = Array.isArray(obj['values'])
      ? obj['values'].filter((v): v is string => typeof v === 'string')
      : undefined;
    const rawVal = obj['value'];
    const value =
      typeof rawVal === 'string' ||
      typeof rawVal === 'number' ||
      typeof rawVal === 'boolean' ||
      rawVal === null
        ? rawVal
        : undefined;
    const rule: BoardFilterRule = {
      kind: 'rule',
      id: typeof obj['id'] === 'string' && obj['id'] ? obj['id'] : nextConditionId('r'),
      field: obj['field'],
      operator: op,
      ...(value !== undefined ? { value } : {}),
      ...(values !== undefined ? { values } : {}),
    };
    return isFilterRuleComplete(rule) ? rule : null;
  }
  return null;
}

export function normalizeSavedFilterGroup(raw: unknown): BoardFilterGroup {
  if (!raw || typeof raw !== 'object') {
    return createEmptyFilterGroup('and');
  }
  const hydrated = hydrateSavedCondition(raw, 0);
  if (hydrated && hydrated.kind === 'group') {
    return pruneFilterGroup(hydrated);
  }
  return createEmptyFilterGroup('and');
}
