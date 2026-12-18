import {
  BoardCardSortDirection,
  BoardCardSortField,
  BoardDetailDto,
  BoardFeatureSettingsDto,
  BoardSummaryDto,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  CardRecurrenceModes,
} from '../models/board.models';
import { normalizeBoardSortDirection, normalizeBoardSortField } from './board-sort';

export const DEFAULT_INITIAL_COLUMN_CARD_LIMIT = 15;
export const COLUMN_LOAD_MORE_BATCH_SIZE = 20;

export const INITIAL_COLUMN_CARD_LIMIT_OPTIONS: readonly {
  readonly value: number;
  readonly label: string;
}[] = [
  { value: 5, label: '5 items (Compact)' },
  { value: 10, label: '10 items' },
  { value: 15, label: '15 items (Default)' },
  { value: 20, label: '20 items' },
  { value: 25, label: '25 items' },
  { value: 50, label: '50 items' },
  { value: 0, label: 'Show all (no limit)' },
];

export const DEFAULT_RESOLUTION_OPTIONS: readonly string[] = [
  'Completed',
  "Won't Do",
  'Duplicate',
  'Cannot Reproduce',
];

export const DEFAULT_BOARD_FEATURES: BoardFeatureSettingsDto = {
  priority: true,
  storyPoints: true,
  dates: true,
  coverBanner: true,
  labels: true,
  assignees: true,
  workItemTypes: true,
  hierarchy: true,
  checklists: true,
  timeTracking: true,
  attachments: true,
  links: true,
  comments: true,
  activity: true,
  columnAge: true,
  recurrence: false,
  treeView: true,
  calendarView: true,
  analyticsView: true,
  promptForResolutionOnDone: true,
  resolutionOptions: null,
  initialColumnCardLimit: DEFAULT_INITIAL_COLUMN_CARD_LIMIT,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
};

export const MINIMAL_CHORES_FEATURES: BoardFeatureSettingsDto = {
  priority: false,
  storyPoints: false,
  dates: true,
  coverBanner: false,
  labels: true,
  assignees: true,
  workItemTypes: false,
  hierarchy: false,
  checklists: false,
  timeTracking: false,
  attachments: false,
  links: false,
  comments: false,
  activity: true,
  columnAge: false,
  recurrence: true,
  treeView: false,
  calendarView: false,
  analyticsView: false,
  promptForResolutionOnDone: false,
  resolutionOptions: null,
  initialColumnCardLimit: DEFAULT_INITIAL_COLUMN_CARD_LIMIT,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
};

export const SIMPLE_TASKS_FEATURES: BoardFeatureSettingsDto = {
  priority: true,
  storyPoints: false,
  dates: true,
  coverBanner: false,
  labels: true,
  assignees: true,
  workItemTypes: false,
  hierarchy: false,
  checklists: true,
  timeTracking: false,
  attachments: true,
  links: false,
  comments: true,
  activity: true,
  columnAge: true,
  recurrence: true,
  treeView: false,
  calendarView: true,
  analyticsView: false,
  promptForResolutionOnDone: false,
  resolutionOptions: null,
  initialColumnCardLimit: DEFAULT_INITIAL_COLUMN_CARD_LIMIT,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
};

export function resolveBoardFeatures(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): BoardFeatureSettingsDto {
  const s = board?.featureSettings;
  if (!s) {
    return DEFAULT_BOARD_FEATURES;
  }
  const sortField: BoardCardSortField | null = s.defaultCardSortField
    ? normalizeBoardSortField(s.defaultCardSortField)
    : null;
  const normalizedSortField: BoardCardSortField | null =
    sortField && sortField !== 'manual' ? sortField : null;
  const normalizedSortDir: BoardCardSortDirection | null = normalizedSortField
    ? normalizeBoardSortDirection(normalizedSortField, s.defaultCardSortDirection)
    : null;

  return {
    priority: s.priority ?? true,
    storyPoints: s.storyPoints ?? true,
    dates: s.dates ?? true,
    coverBanner: s.coverBanner ?? true,
    labels: s.labels ?? true,
    assignees: s.assignees ?? true,
    workItemTypes: s.workItemTypes ?? true,
    hierarchy: s.hierarchy ?? true,
    checklists: s.checklists ?? true,
    timeTracking: s.timeTracking ?? true,
    attachments: s.attachments ?? true,
    links: s.links ?? true,
    comments: s.comments ?? true,
    activity: s.activity ?? true,
    columnAge: s.columnAge ?? true,
    recurrence: s.recurrence ?? false,
    treeView: s.treeView ?? true,
    calendarView: s.calendarView ?? true,
    analyticsView: s.analyticsView ?? true,
    promptForResolutionOnDone: s.promptForResolutionOnDone ?? true,
    resolutionOptions: s.resolutionOptions ?? null,
    initialColumnCardLimit: resolveInitialColumnCardLimit({ featureSettings: s }),
    defaultCardSortField: normalizedSortField,
    defaultCardSortDirection: normalizedSortDir,
  };
}

export function resolveInitialColumnCardLimit(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): number {
  const raw = board?.featureSettings?.initialColumnCardLimit;
  if (raw === undefined || raw === null || Number.isNaN(raw)) {
    return DEFAULT_INITIAL_COLUMN_CARD_LIMIT;
  }
  if (raw <= 0) {
    return 0;
  }
  return Math.min(500, Math.max(1, Math.round(raw)));
}

export function resolveResolutionOptions(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): readonly string[] {
  const custom = board?.featureSettings?.resolutionOptions;
  if (!custom || custom.length === 0) {
    return DEFAULT_RESOLUTION_OPTIONS;
  }
  const seen = new Set<string>();
  const normalized: string[] = [];
  for (const item of custom) {
    const trimmed = item.trim().slice(0, 80);
    const key = trimmed.toLowerCase();
    if (trimmed && !seen.has(key)) {
      seen.add(key);
      normalized.push(trimmed);
    }
  }
  return normalized.length > 0 ? normalized : DEFAULT_RESOLUTION_OPTIONS;
}

export function isDuplicateResolution(resolution?: string | null): boolean {
  return Boolean(resolution && /duplicate/i.test(resolution));
}

export function resolutionTone(resolution?: string | null): 'done' | 'warn' | 'muted' {
  if (!resolution) {
    return 'muted';
  }
  const lower = resolution.toLowerCase();
  if (
    lower.includes('won') ||
    lower.includes('cannot') ||
    lower.includes('cancel') ||
    lower.includes('declin')
  ) {
    return 'warn';
  }
  if (lower.includes('duplicate')) {
    return 'muted';
  }
  return 'done';
}

export const CARD_RECURRENCE_OPTIONS: readonly {
  readonly value: CardRecurrenceFrequency;
  readonly label: string;
  readonly shortLabel: string;
}[] = [
  {
    value: CardRecurrenceFrequencies.None,
    label: 'Does not repeat (One-time)',
    shortLabel: 'One-time',
  },
  { value: CardRecurrenceFrequencies.Daily, label: 'Daily', shortLabel: 'Daily' },
  { value: CardRecurrenceFrequencies.Weekly, label: 'Weekly (Every 7 days)', shortLabel: 'Weekly' },
  { value: CardRecurrenceFrequencies.Biweekly, label: 'Every 2 weeks', shortLabel: 'Biweekly' },
  { value: CardRecurrenceFrequencies.Monthly, label: 'Monthly', shortLabel: 'Monthly' },
  {
    value: CardRecurrenceFrequencies.CustomDays,
    label: 'Custom (Every N days)',
    shortLabel: 'Custom',
  },
];

export const CARD_RECURRENCE_MODE_OPTIONS: readonly {
  readonly value: CardRecurrenceMode;
  readonly label: string;
}[] = [
  {
    value: CardRecurrenceModes.ImmediateOnCompletion,
    label: 'Immediately on Done (create next card with future due date)',
  },
  {
    value: CardRecurrenceModes.AfterCompletion,
    label: 'After completion (wait in Done, requeue later)',
  },
  {
    value: CardRecurrenceModes.FixedSchedule,
    label: 'Fixed schedule (requeue on calendar cadence)',
  },
];

export function formatRecurrenceCadence(
  frequency: CardRecurrenceFrequency | undefined | null,
  intervalDays?: number | null,
): string {
  const days = Math.min(3650, Math.max(1, Math.round(intervalDays ?? 7)));
  switch (frequency) {
    case CardRecurrenceFrequencies.Daily:
      return 'Daily';
    case CardRecurrenceFrequencies.Weekly:
      return 'Weekly';
    case CardRecurrenceFrequencies.Biweekly:
      return 'Every 2 weeks';
    case CardRecurrenceFrequencies.Monthly:
      return 'Monthly';
    case CardRecurrenceFrequencies.CustomDays:
      return days === 1 ? 'Daily' : `Every ${days}d`;
    default:
      return '';
  }
}

export function formatRequeueCountdown(
  nextRequeueAt?: string | null,
  nowMs: number = Date.now(),
): string {
  if (!nextRequeueAt) {
    return '';
  }
  const targetMs = Date.parse(nextRequeueAt);
  if (Number.isNaN(targetMs)) {
    return '';
  }
  const diffMs = targetMs - nowMs;
  if (diffMs <= 0) {
    return 'due now';
  }
  const totalHours = Math.ceil(diffMs / 3_600_000);
  if (totalHours < 24) {
    return `in ${totalHours}h`;
  }
  const totalDays = Math.ceil(diffMs / 86_400_000);
  return `in ${totalDays}d`;
}
