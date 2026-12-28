import { APP_STORAGE_PREFIX } from '../../app.branding';
import {
  BoardCustomFieldDto,
  BoardDetailDto,
  CardRecurrenceFrequencies,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import { resolveBoardFeatures } from './board-features';

export type ListSortField =
  | 'cardKey'
  | 'title'
  | 'column'
  | 'stage'
  | 'workType'
  | 'resolution'
  | 'blocked'
  | 'flagged'
  | 'parent'
  | 'swimlane'
  | 'inColumn'
  | 'recurrence'
  | 'priority'
  | 'startDate'
  | 'dueDate'
  | 'completedAt'
  | 'storyPoints'
  | 'assignees'
  | 'checklist'
  | 'comments'
  | 'attachments'
  | 'links'
  | 'tracked'
  | 'createdAt'
  | 'modifiedAt';

export const LIST_SORT_FIELDS: readonly ListSortField[] = [
  'cardKey',
  'title',
  'column',
  'stage',
  'workType',
  'resolution',
  'blocked',
  'flagged',
  'parent',
  'swimlane',
  'inColumn',
  'recurrence',
  'priority',
  'startDate',
  'dueDate',
  'completedAt',
  'storyPoints',
  'assignees',
  'checklist',
  'comments',
  'attachments',
  'links',
  'tracked',
  'createdAt',
  'modifiedAt',
];

const DESC_FIRST_SORT_FIELDS = new Set<ListSortField>([
  'priority',
  'tracked',
  'inColumn',
  'blocked',
  'flagged',
  'comments',
  'attachments',
  'links',
  'checklist',
  'completedAt',
  'createdAt',
  'modifiedAt',
]);

export function defaultListSortAscending(field: ListSortField): boolean {
  return !DESC_FIRST_SORT_FIELDS.has(field);
}

export type ListColumnGroup = 'core' | 'schedule' | 'activity' | 'custom';

export const LIST_COLUMN_GROUP_LABELS: Readonly<Record<ListColumnGroup, string>> = {
  core: 'Core & Workflow',
  schedule: 'Schedule & Effort',
  activity: 'Activity & Metadata',
  custom: 'Custom Fields',
};

export interface ListColumnDefinition {
  readonly id: string;
  readonly label: string;
  readonly icon: string;
  readonly group: ListColumnGroup;
  readonly required?: boolean;
  readonly defaultVisible: boolean;
  readonly customField?: BoardCustomFieldDto;
}

const LIST_COLUMNS_STORAGE_PREFIX = `${APP_STORAGE_PREFIX}.board.listColumns.`;

export function getAvailableListColumns(
  board: BoardDetailDto,
  cards: readonly CardSummaryDto[] = [],
): readonly ListColumnDefinition[] {
  const f = resolveBoardFeatures(board);
  const cols: ListColumnDefinition[] = [
    {
      id: 'cardKey',
      label: 'Key',
      icon: 'tag',
      group: 'core',
      defaultVisible: true,
    },
    {
      id: 'title',
      label: 'Title',
      icon: 'title',
      group: 'core',
      required: true,
      defaultVisible: true,
    },
    {
      id: 'column',
      label: 'Status',
      icon: 'view_column',
      group: 'core',
      defaultVisible: true,
    },
    {
      id: 'stage',
      label: 'Stage',
      icon: 'layers',
      group: 'core',
      defaultVisible: false,
    },
  ];

  if (f.workItemTypes) {
    cols.push({
      id: 'workType',
      label: 'Type',
      icon: 'category',
      group: 'core',
      defaultVisible: false,
    });
  }

  cols.push(
    {
      id: 'blocked',
      label: 'Blocked',
      icon: 'block',
      group: 'core',
      defaultVisible: false,
    },
    {
      id: 'flagged',
      label: 'Flagged',
      icon: 'flag',
      group: 'core',
      defaultVisible: cards.some((c) => Boolean(c.isFlagged)),
    },
    {
      id: 'resolution',
      label: 'Resolution',
      icon: 'task_alt',
      group: 'core',
      defaultVisible: false,
    },
  );

  if (f.labels) {
    cols.push({
      id: 'labels',
      label: 'Labels',
      icon: 'label',
      group: 'core',
      defaultVisible: false,
    });
  }

  if (f.hierarchy) {
    cols.push({
      id: 'parent',
      label: 'Parent Epic',
      icon: 'account_tree',
      group: 'core',
      defaultVisible: false,
    });
  }

  if (board.swimlanes.length > 0 || cards.some((c) => Boolean(c.swimlaneId))) {
    cols.push({
      id: 'swimlane',
      label: 'Swimlane',
      icon: 'view_agenda',
      group: 'core',
      defaultVisible: false,
    });
  }

  if (f.columnAge) {
    cols.push({
      id: 'inColumn',
      label: 'In Column',
      icon: 'hourglass_top',
      group: 'schedule',
      defaultVisible: false,
    });
  }

  if (f.recurrence) {
    const isMinimalChoreBoard = !f.priority && !f.storyPoints;
    const hasRecurringCards = cards.some((c) =>
      Boolean(c.recurrenceFrequency && c.recurrenceFrequency !== CardRecurrenceFrequencies.None),
    );
    cols.push({
      id: 'recurrence',
      label: 'Repeat',
      icon: 'autorenew',
      group: 'schedule',
      defaultVisible: isMinimalChoreBoard || hasRecurringCards,
    });
  }

  if (f.priority) {
    cols.push({
      id: 'priority',
      label: 'Priority',
      icon: 'flag',
      group: 'schedule',
      defaultVisible: true,
    });
  }

  if (f.dates) {
    cols.push({
      id: 'startDate',
      label: 'Start Date',
      icon: 'event_available',
      group: 'schedule',
      defaultVisible: false,
    });
  }

  if (f.dates || f.recurrence) {
    cols.push({
      id: 'dueDate',
      label: 'Due Date',
      icon: 'event',
      group: 'schedule',
      defaultVisible: f.dates || (f.recurrence && cards.some((c) => Boolean(c.dueDate))),
    });
  }

  cols.push({
    id: 'completedAt',
    label: 'Completed',
    icon: 'check_circle',
    group: 'schedule',
    defaultVisible: false,
  });

  if (f.storyPoints) {
    cols.push({
      id: 'storyPoints',
      label: 'Points',
      icon: 'toll',
      group: 'schedule',
      defaultVisible: false,
    });
  }

  if (f.assignees) {
    cols.push({
      id: 'assignees',
      label: 'Assignees',
      icon: 'group',
      group: 'schedule',
      defaultVisible: true,
    });
  }

  if (f.timeTracking) {
    cols.push({
      id: 'tracked',
      label: 'Tracked',
      icon: 'schedule',
      group: 'schedule',
      defaultVisible: true,
    });
  }

  if (f.checklists) {
    cols.push({
      id: 'checklist',
      label: 'Checklist',
      icon: 'checklist',
      group: 'activity',
      defaultVisible: false,
    });
  }

  if (f.comments) {
    cols.push({
      id: 'comments',
      label: 'Comments',
      icon: 'chat_bubble_outline',
      group: 'activity',
      defaultVisible: false,
    });
  }

  if (f.attachments) {
    cols.push({
      id: 'attachments',
      label: 'Attachments',
      icon: 'attach_file',
      group: 'activity',
      defaultVisible: false,
    });
  }

  if (f.links) {
    cols.push({
      id: 'links',
      label: 'Links',
      icon: 'link',
      group: 'activity',
      defaultVisible: false,
    });
  }

  cols.push(
    {
      id: 'createdAt',
      label: 'Created',
      icon: 'calendar_add_on',
      group: 'activity',
      defaultVisible: false,
    },
    {
      id: 'modifiedAt',
      label: 'Updated',
      icon: 'update',
      group: 'activity',
      defaultVisible: false,
    },
  );

  for (const field of board.customFields) {
    cols.push({
      id: `cf_${field.id}`,
      label: field.name,
      icon: 'tune',
      group: 'custom',
      defaultVisible: true,
      customField: field,
    });
  }

  return cols;
}

export function resolveDisplayedListColumns(
  available: readonly ListColumnDefinition[],
  customSelection?: readonly string[] | null,
): string[] {
  const result = ['select'];
  if (!customSelection) {
    for (const col of available) {
      if (col.required || col.defaultVisible) {
        result.push(col.id);
      }
    }
    return result;
  }

  const selectedSet = new Set(customSelection);
  for (const col of available) {
    if (col.required || selectedSet.has(col.id)) {
      result.push(col.id);
    }
  }
  return result;
}

export function readStoredListColumns(boardId: string | null | undefined): string[] | null {
  if (!boardId || typeof localStorage === 'undefined') {
    return null;
  }
  try {
    const raw = localStorage.getItem(`${LIST_COLUMNS_STORAGE_PREFIX}${boardId}`);
    if (!raw) {
      return null;
    }
    const parsed = JSON.parse(raw) as unknown;
    if (!Array.isArray(parsed)) {
      return null;
    }
    const cols = parsed.filter(
      (item): item is string => typeof item === 'string' && item.length > 0,
    );
    return cols.length > 0 ? cols : null;
  } catch {
    return null;
  }
}

export function writeStoredListColumns(
  boardId: string | null | undefined,
  columns: readonly string[] | null,
): void {
  if (!boardId || typeof localStorage === 'undefined') {
    return;
  }
  try {
    const key = `${LIST_COLUMNS_STORAGE_PREFIX}${boardId}`;
    if (!columns || columns.length === 0) {
      localStorage.removeItem(key);
      return;
    }
    localStorage.setItem(key, JSON.stringify([...new Set(columns)]));
  } catch {
    // Ignore storage quota / privacy mode errors
  }
}
