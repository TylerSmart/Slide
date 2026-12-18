import {
  BoardDetailDto,
  BoardFeatureSettingsDto,
  BoardSummaryDto,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  CardRecurrenceModes,
} from '../models/board.models';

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
};

export const MINIMAL_CHORES_FEATURES: BoardFeatureSettingsDto = {
  priority: false,
  storyPoints: false,
  dates: false,
  coverBanner: false,
  labels: false,
  assignees: false,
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
};

export function resolveBoardFeatures(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): BoardFeatureSettingsDto {
  const s = board?.featureSettings;
  if (!s) {
    return DEFAULT_BOARD_FEATURES;
  }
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
  };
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
    value: CardRecurrenceModes.AfterCompletion,
    label: 'After completion (requeue after Done)',
  },
  {
    value: CardRecurrenceModes.FixedSchedule,
    label: 'Fixed schedule (calendar cadence)',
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
