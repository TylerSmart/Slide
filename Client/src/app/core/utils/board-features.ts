import { fromIsoDateString } from '../api/iso-date';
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
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
} from '../models/board.models';
import { normalizeBoardSortDirection, normalizeBoardSortField } from './board-sort';

export const DEFAULT_INITIAL_COLUMN_CARD_LIMIT = 15;
export const DEFAULT_DONE_CARD_RETENTION_DAYS = 0;
export const COLUMN_LOAD_MORE_BATCH_SIZE = 20;

export const DONE_CARD_RETENTION_OPTIONS: readonly {
  readonly value: number;
  readonly label: string;
}[] = [
  { value: 0, label: 'Never (keep visible)' },
  { value: 1, label: '1 day' },
  { value: 3, label: '3 days' },
  { value: 7, label: '7 days (1 week)' },
  { value: 14, label: '14 days (2 weeks)' },
  { value: 30, label: '30 days (1 month)' },
  { value: 60, label: '60 days (2 months)' },
  { value: 90, label: '90 days (3 months)' },
  { value: 180, label: '180 days (6 months)' },
  { value: 365, label: '365 days (1 year)' },
];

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
  doneCardRetentionDays: DEFAULT_DONE_CARD_RETENTION_DAYS,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
  defaultViewMode: null,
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
  doneCardRetentionDays: DEFAULT_DONE_CARD_RETENTION_DAYS,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
  defaultViewMode: null,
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
  doneCardRetentionDays: DEFAULT_DONE_CARD_RETENTION_DAYS,
  defaultCardSortField: null,
  defaultCardSortDirection: null,
  defaultViewMode: null,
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
    doneCardRetentionDays: resolveDoneCardRetentionDays({ featureSettings: s }),
    defaultCardSortField: normalizedSortField,
    defaultCardSortDirection: normalizedSortDir,
    defaultViewMode: normalizeDefaultViewMode(
      s.defaultViewMode,
      s.treeView ?? true,
      s.calendarView ?? true,
      s.analyticsView ?? true,
    ),
  };
}

export function normalizeDefaultViewMode(
  mode?: string | null,
  treeView = true,
  calendarView = true,
  analyticsView = true,
): 'board' | 'list' | 'tree' | 'calendar' | 'analytics' | null {
  if (!mode) {
    return null;
  }
  switch (mode.trim().toLowerCase()) {
    case 'list':
      return 'list';
    case 'tree':
      return treeView ? 'tree' : null;
    case 'calendar':
      return calendarView ? 'calendar' : null;
    case 'analytics':
      return analyticsView ? 'analytics' : null;
    default:
      return null;
  }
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

export function resolveDoneCardRetentionDays(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): number {
  const raw = board?.featureSettings?.doneCardRetentionDays;
  if (raw === undefined || raw === null || Number.isNaN(raw) || raw <= 0) {
    return DEFAULT_DONE_CARD_RETENTION_DAYS;
  }
  return Math.min(3650, Math.max(1, Math.round(raw)));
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
  { value: CardRecurrenceFrequencies.Weekly, label: 'Weekly', shortLabel: 'Weekly' },
  { value: CardRecurrenceFrequencies.Biweekly, label: 'Every 2 weeks', shortLabel: 'Biweekly' },
  { value: CardRecurrenceFrequencies.Monthly, label: 'Monthly', shortLabel: 'Monthly' },
  { value: CardRecurrenceFrequencies.Yearly, label: 'Yearly', shortLabel: 'Yearly' },
  {
    value: CardRecurrenceFrequencies.Custom,
    label: 'Custom...',
    shortLabel: 'Custom',
  },
];

export const RECURRENCE_UNIT_OPTIONS: readonly {
  readonly value: RecurrenceIntervalUnit;
  readonly label: string;
}[] = [
  { value: RecurrenceIntervalUnits.Days, label: 'Days' },
  { value: RecurrenceIntervalUnits.Weeks, label: 'Weeks' },
  { value: RecurrenceIntervalUnits.Months, label: 'Months' },
  { value: RecurrenceIntervalUnits.Years, label: 'Years' },
];

export const RECURRENCE_WEEKDAYS: readonly {
  readonly index: number;
  readonly bit: number;
  readonly initial: string;
  readonly shortLabel: string;
  readonly fullLabel: string;
}[] = [
  { index: 0, bit: 1, initial: 'S', shortLabel: 'Sun', fullLabel: 'Sunday' },
  { index: 1, bit: 2, initial: 'M', shortLabel: 'Mon', fullLabel: 'Monday' },
  { index: 2, bit: 4, initial: 'T', shortLabel: 'Tue', fullLabel: 'Tuesday' },
  { index: 3, bit: 8, initial: 'W', shortLabel: 'Wed', fullLabel: 'Wednesday' },
  { index: 4, bit: 16, initial: 'T', shortLabel: 'Thu', fullLabel: 'Thursday' },
  { index: 5, bit: 32, initial: 'F', shortLabel: 'Fri', fullLabel: 'Friday' },
  { index: 6, bit: 64, initial: 'S', shortLabel: 'Sat', fullLabel: 'Saturday' },
];

export interface ResolvedRecurrenceSchedule {
  readonly unit: RecurrenceIntervalUnit;
  readonly interval: number;
  readonly daysOfWeekMask: number;
  readonly dayOfMonth: number | null;
}

export function resolveCardRecurrenceSchedule(
  frequency: CardRecurrenceFrequency | undefined | null,
  legacyIntervalDays?: number | null,
  unit?: RecurrenceIntervalUnit | null,
  intervalValue?: number | null,
  daysOfWeekMask?: number | null,
  dayOfMonth?: number | null,
): ResolvedRecurrenceSchedule {
  const mask = (daysOfWeekMask ?? 0) & 127;
  const clampedDay =
    dayOfMonth !== null && dayOfMonth !== undefined && Number.isFinite(dayOfMonth)
      ? Math.min(31, Math.max(1, Math.round(dayOfMonth)))
      : null;
  const clampedInterval = Math.min(3650, Math.max(1, Math.round(intervalValue ?? 1)));
  const clampedLegacy = Math.min(3650, Math.max(1, Math.round(legacyIntervalDays ?? 7)));

  switch (frequency) {
    case CardRecurrenceFrequencies.Daily:
      return {
        unit: RecurrenceIntervalUnits.Days,
        interval: 1,
        daysOfWeekMask: 0,
        dayOfMonth: null,
      };
    case CardRecurrenceFrequencies.Weekly:
      return {
        unit: RecurrenceIntervalUnits.Weeks,
        interval: 1,
        daysOfWeekMask: mask,
        dayOfMonth: null,
      };
    case CardRecurrenceFrequencies.Biweekly:
      return {
        unit: RecurrenceIntervalUnits.Weeks,
        interval: 2,
        daysOfWeekMask: mask,
        dayOfMonth: null,
      };
    case CardRecurrenceFrequencies.Monthly:
      return {
        unit: RecurrenceIntervalUnits.Months,
        interval: 1,
        daysOfWeekMask: 0,
        dayOfMonth: clampedDay,
      };
    case CardRecurrenceFrequencies.Yearly:
      return {
        unit: RecurrenceIntervalUnits.Years,
        interval: 1,
        daysOfWeekMask: 0,
        dayOfMonth: clampedDay,
      };
    case CardRecurrenceFrequencies.CustomDays:
      return {
        unit: RecurrenceIntervalUnits.Days,
        interval: clampedLegacy,
        daysOfWeekMask: 0,
        dayOfMonth: null,
      };
    case CardRecurrenceFrequencies.Custom: {
      const effectiveUnit = unit ?? RecurrenceIntervalUnits.Days;
      return {
        unit: effectiveUnit,
        interval: clampedInterval,
        daysOfWeekMask: effectiveUnit === RecurrenceIntervalUnits.Weeks ? mask : 0,
        dayOfMonth:
          effectiveUnit === RecurrenceIntervalUnits.Months ||
          effectiveUnit === RecurrenceIntervalUnits.Years
            ? clampedDay
            : null,
      };
    }
    default:
      return {
        unit: RecurrenceIntervalUnits.Days,
        interval: 1,
        daysOfWeekMask: 0,
        dayOfMonth: null,
      };
  }
}

export function formatWeekdayMask(mask: number): string {
  return RECURRENCE_WEEKDAYS.filter((day) => (mask & day.bit) !== 0)
    .map((day) => day.shortLabel)
    .join(', ');
}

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
  unit?: RecurrenceIntervalUnit | null,
  intervalValue?: number | null,
  daysOfWeekMask?: number | null,
  dayOfMonth?: number | null,
): string {
  if (!frequency || frequency === CardRecurrenceFrequencies.None) {
    return '';
  }

  const schedule = resolveCardRecurrenceSchedule(
    frequency,
    intervalDays,
    unit,
    intervalValue,
    daysOfWeekMask,
    dayOfMonth,
  );

  let baseLabel: string;
  switch (schedule.unit) {
    case RecurrenceIntervalUnits.Days:
      baseLabel = schedule.interval === 1 ? 'Daily' : `Every ${schedule.interval} days`;
      break;
    case RecurrenceIntervalUnits.Weeks:
      baseLabel = schedule.interval === 1 ? 'Weekly' : `Every ${schedule.interval} weeks`;
      break;
    case RecurrenceIntervalUnits.Months:
      baseLabel = schedule.interval === 1 ? 'Monthly' : `Every ${schedule.interval} months`;
      break;
    case RecurrenceIntervalUnits.Years:
      baseLabel = schedule.interval === 1 ? 'Yearly' : `Every ${schedule.interval} years`;
      break;
    default:
      baseLabel = 'Weekly';
      break;
  }

  if (schedule.unit === RecurrenceIntervalUnits.Weeks && schedule.daysOfWeekMask !== 0) {
    const daysText = formatWeekdayMask(schedule.daysOfWeekMask);
    if (daysText) {
      return `${baseLabel} on ${daysText}`;
    }
  }

  if (
    (schedule.unit === RecurrenceIntervalUnits.Months ||
      schedule.unit === RecurrenceIntervalUnits.Years) &&
    schedule.dayOfMonth !== null
  ) {
    return `${baseLabel} on day ${schedule.dayOfMonth}`;
  }

  return baseLabel;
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

export interface RecurrencePreviewInput {
  readonly frequency: CardRecurrenceFrequency | undefined | null;
  readonly intervalDays?: number | null;
  readonly unit?: RecurrenceIntervalUnit | null;
  readonly intervalValue?: number | null;
  readonly daysOfWeekMask?: number | null;
  readonly dayOfMonth?: number | null;
  readonly dueDate?: Date | string | null;
  readonly referenceDate?: Date | null;
}

function toLocalDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

function addDaysLocal(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days);
}

function daysInMonth(year: number, monthIndex: number): number {
  return new Date(year, monthIndex + 1, 0).getDate();
}

function parseAnchorDate(value: Date | string | null | undefined): Date | null {
  if (!value) {
    return null;
  }
  if (value instanceof Date) {
    return Number.isNaN(value.getTime()) ? null : toLocalDay(value);
  }
  return fromIsoDateString(value);
}

export function calculateNextRecurrenceOccurrence(
  schedule: ResolvedRecurrenceSchedule,
  anchorDate: Date,
): Date {
  const anchor = toLocalDay(anchorDate);
  const interval = Math.min(3650, Math.max(1, Math.round(schedule.interval)));

  switch (schedule.unit) {
    case RecurrenceIntervalUnits.Weeks: {
      const mask = schedule.daysOfWeekMask & 127;
      if (mask === 0) {
        return addDaysLocal(anchor, 7 * interval);
      }

      const anchorDow = anchor.getDay();
      for (let d = anchorDow + 1; d <= 6; d++) {
        if ((mask & (1 << d)) !== 0) {
          return addDaysLocal(anchor, d - anchorDow);
        }
      }

      const weekStart = addDaysLocal(anchor, -anchorDow);
      const nextWeekStart = addDaysLocal(weekStart, 7 * interval);
      for (let d = 0; d <= 6; d++) {
        if ((mask & (1 << d)) !== 0) {
          return addDaysLocal(nextWeekStart, d);
        }
      }

      return addDaysLocal(anchor, 7 * interval);
    }

    case RecurrenceIntervalUnits.Months: {
      const totalMonths = anchor.getFullYear() * 12 + anchor.getMonth() + interval;
      const targetYear = Math.floor(totalMonths / 12);
      const targetMonth = totalMonths % 12;
      const desiredDay = schedule.dayOfMonth ?? anchor.getDate();
      const clampedDay = Math.min(
        Math.min(31, Math.max(1, desiredDay)),
        daysInMonth(targetYear, targetMonth),
      );
      return new Date(targetYear, targetMonth, clampedDay);
    }

    case RecurrenceIntervalUnits.Years: {
      const targetYear = anchor.getFullYear() + interval;
      const targetMonth = anchor.getMonth();
      const desiredDay = schedule.dayOfMonth ?? anchor.getDate();
      const clampedDay = Math.min(
        Math.min(31, Math.max(1, desiredDay)),
        daysInMonth(targetYear, targetMonth),
      );
      return new Date(targetYear, targetMonth, clampedDay);
    }

    default:
      return addDaysLocal(anchor, interval);
  }
}

export function calculateNextRecurrenceDate(input: RecurrencePreviewInput): Date | null {
  if (!input.frequency || input.frequency === CardRecurrenceFrequencies.None) {
    return null;
  }

  const schedule = resolveCardRecurrenceSchedule(
    input.frequency,
    input.intervalDays,
    input.unit,
    input.intervalValue,
    input.daysOfWeekMask,
    input.dayOfMonth,
  );
  const reference = toLocalDay(
    input.referenceDate && !Number.isNaN(input.referenceDate.getTime())
      ? input.referenceDate
      : new Date(),
  );
  const explicitAnchor = parseAnchorDate(input.dueDate);

  if (!explicitAnchor) {
    if (schedule.unit === RecurrenceIntervalUnits.Months && schedule.dayOfMonth !== null) {
      const clampedThisMonth = Math.min(
        Math.min(31, Math.max(1, schedule.dayOfMonth)),
        daysInMonth(reference.getFullYear(), reference.getMonth()),
      );
      if (reference.getDate() < clampedThisMonth) {
        return new Date(reference.getFullYear(), reference.getMonth(), clampedThisMonth);
      }
    }
    return calculateNextRecurrenceOccurrence(schedule, reference);
  }

  const isCalendarPinned = schedule.daysOfWeekMask !== 0 || schedule.dayOfMonth !== null;
  if (!isCalendarPinned) {
    const baseDate = explicitAnchor.getTime() > reference.getTime() ? explicitAnchor : reference;
    return calculateNextRecurrenceOccurrence(schedule, baseDate);
  }

  const strictlyAfter = explicitAnchor.getTime() > reference.getTime() ? explicitAnchor : reference;
  let next = calculateNextRecurrenceOccurrence(schedule, explicitAnchor);
  let guard = 0;
  while (next.getTime() <= strictlyAfter.getTime() && guard++ < 4000) {
    next = calculateNextRecurrenceOccurrence(schedule, next);
  }
  return next.getTime() <= strictlyAfter.getTime()
    ? calculateNextRecurrenceOccurrence(schedule, strictlyAfter)
    : next;
}

export function formatRecurrenceDateShort(date: Date): string {
  return date.toLocaleDateString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric',
  });
}

export function formatRecurrencePreviewDetails(
  input: RecurrencePreviewInput & { readonly mode?: CardRecurrenceMode | null },
): string {
  const nextDate = calculateNextRecurrenceDate(input);
  if (!nextDate) {
    return '';
  }

  const nextLabel = formatRecurrenceDateShort(nextDate);
  const anchor = parseAnchorDate(input.dueDate);
  const isFixed = input.mode === CardRecurrenceModes.FixedSchedule;

  if (anchor) {
    const firstLabel = formatRecurrenceDateShort(anchor);
    return isFixed
      ? `First occurrence ${firstLabel} · Next requeue ${nextLabel}`
      : `First occurrence ${firstLabel} · Next due ${nextLabel}`;
  }

  return isFixed
    ? `Next requeue ${nextLabel} (set Due date above to pick a specific start date)`
    : `Next due ${nextLabel} if completed today (set Due date above to pick a specific start date)`;
}
