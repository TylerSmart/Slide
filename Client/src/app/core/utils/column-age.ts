import { ColumnStage, ColumnStages } from '../models/board.models';

export type ColumnAgeSeverity = 'normal' | 'warn' | 'stale';

export interface ColumnAgeSubject {
  readonly columnEnteredAt?: string | null;
  readonly createdAt?: string | null;
}

const MS_PER_HOUR = 3_600_000;
const MS_PER_DAY = 86_400_000;
const SHORT_DATE_FORMATTER = new Intl.DateTimeFormat('en-US', {
  month: 'short',
  day: 'numeric',
  year: 'numeric',
});

export function resolveColumnEnteredAt(card: ColumnAgeSubject): Date | null {
  const raw = card.columnEnteredAt || card.createdAt;
  if (!raw) {
    return null;
  }
  const parsed = new Date(raw);
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

export function hasColumnAge(card: ColumnAgeSubject): boolean {
  return resolveColumnEnteredAt(card) !== null;
}

export function getColumnAgeMs(card: ColumnAgeSubject, nowMs = Date.now()): number {
  const entered = resolveColumnEnteredAt(card);
  if (!entered) {
    return 0;
  }
  return Math.max(0, nowMs - entered.getTime());
}

export function getDaysInColumn(card: ColumnAgeSubject, nowMs = Date.now()): number {
  return Math.floor(getColumnAgeMs(card, nowMs) / MS_PER_DAY);
}

export function formatColumnAgeShort(card: ColumnAgeSubject, nowMs = Date.now()): string {
  const days = getDaysInColumn(card, nowMs);
  return days < 1 ? '<1d' : `${days}d`;
}

export function formatColumnAgeLong(card: ColumnAgeSubject, nowMs = Date.now()): string {
  const days = getDaysInColumn(card, nowMs);
  if (days < 1) {
    return '< 1 day';
  }
  return days === 1 ? '1 day' : `${days} days`;
}

export function formatColumnAgeTooltip(
  card: ColumnAgeSubject,
  columnTitle?: string | null,
  nowMs = Date.now(),
): string {
  const entered = resolveColumnEnteredAt(card);
  if (!entered) {
    return '';
  }
  const ageMs = Math.max(0, nowMs - entered.getTime());
  const days = Math.floor(ageMs / MS_PER_DAY);
  const sinceDate = SHORT_DATE_FORMATTER.format(entered);
  const trimmedTitle = columnTitle?.trim();
  const prefix = trimmedTitle ? `In ${trimmedTitle} for ` : 'In column for ';

  if (days < 1) {
    const hours = Math.floor(ageMs / MS_PER_HOUR);
    const detail = hours >= 1 ? `${hours}h, since ${sinceDate}` : `since ${sinceDate}`;
    return `${prefix}< 1 day (${detail})`;
  }

  return `${prefix}${days === 1 ? '1 day' : `${days} days`} (since ${sinceDate})`;
}

export function getColumnAgeSeverity(
  card: ColumnAgeSubject,
  stage?: ColumnStage | null,
  nowMs = Date.now(),
): ColumnAgeSeverity {
  if (stage === ColumnStages.Done) {
    return 'normal';
  }
  const days = getDaysInColumn(card, nowMs);
  if (days >= 14) {
    return 'stale';
  }
  if (days >= 7) {
    return 'warn';
  }
  return 'normal';
}
