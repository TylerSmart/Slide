import { ColumnStages } from '../models/board.models';
import {
  formatColumnAgeLong,
  formatColumnAgeShort,
  formatColumnAgeTooltip,
  getColumnAgeMs,
  getColumnAgeSeverity,
  getDaysInColumn,
  hasColumnAge,
} from './column-age';

describe('column-age helpers', () => {
  const now = new Date('2026-12-18T12:00:00Z').getTime();

  it('formats sub-day duration with hours in tooltip and falls back to createdAt', () => {
    const twoHoursAgo = {
      createdAt: '2026-12-18T10:00:00Z',
      columnEnteredAt: null,
    };
    const twentyMinutesAgo = {
      createdAt: '2026-12-18T00:00:00Z',
      columnEnteredAt: '2026-12-18T11:40:00Z',
    };

    expect(hasColumnAge(twoHoursAgo)).toBe(true);
    expect(getDaysInColumn(twoHoursAgo, now)).toBe(0);
    expect(formatColumnAgeShort(twoHoursAgo, now)).toBe('<1d');
    expect(formatColumnAgeLong(twoHoursAgo, now)).toBe('< 1 day');
    expect(formatColumnAgeTooltip(twoHoursAgo, 'Ready', now)).toBe(
      'In Ready for < 1 day (2h, since Dec 18, 2026)',
    );
    expect(formatColumnAgeTooltip(twentyMinutesAgo, 'Backlog', now)).toBe(
      'In Backlog for < 1 day (since Dec 18, 2026)',
    );
  });

  it('formats single and multi-day durations cleanly', () => {
    const oneDayAgo = { columnEnteredAt: '2026-12-17T08:00:00Z', createdAt: '' };
    const fiveDaysAgo = { columnEnteredAt: '2026-12-13T10:00:00Z', createdAt: '' };

    expect(getDaysInColumn(oneDayAgo, now)).toBe(1);
    expect(formatColumnAgeShort(oneDayAgo, now)).toBe('1d');
    expect(formatColumnAgeLong(oneDayAgo, now)).toBe('1 day');
    expect(formatColumnAgeTooltip(oneDayAgo, '', now)).toBe(
      'In column for 1 day (since Dec 17, 2026)',
    );

    expect(getDaysInColumn(fiveDaysAgo, now)).toBe(5);
    expect(formatColumnAgeShort(fiveDaysAgo, now)).toBe('5d');
    expect(formatColumnAgeLong(fiveDaysAgo, now)).toBe('5 days');
    expect(formatColumnAgeTooltip(fiveDaysAgo, 'In Progress', now)).toBe(
      'In In Progress for 5 days (since Dec 13, 2026)',
    );
    expect(getColumnAgeMs(fiveDaysAgo, now)).toBeGreaterThan(getColumnAgeMs(oneDayAgo, now));
  });

  it('computes warning and stale severity unless card is in Done stage', () => {
    const sixDays = { columnEnteredAt: '2026-12-12T12:00:00Z', createdAt: '' };
    const sevenDays = { columnEnteredAt: '2026-12-11T12:00:00Z', createdAt: '' };
    const fourteenDays = { columnEnteredAt: '2026-12-04T12:00:00Z', createdAt: '' };

    expect(getColumnAgeSeverity(sixDays, ColumnStages.Active, now)).toBe('normal');
    expect(getColumnAgeSeverity(sevenDays, ColumnStages.Active, now)).toBe('warn');
    expect(getColumnAgeSeverity(fourteenDays, ColumnStages.Active, now)).toBe('stale');
    expect(getColumnAgeSeverity(fourteenDays, ColumnStages.Done, now)).toBe('normal');
  });

  it('handles missing or invalid dates gracefully', () => {
    const empty = { createdAt: '', columnEnteredAt: null };
    expect(hasColumnAge(empty)).toBe(false);
    expect(getColumnAgeMs(empty, now)).toBe(0);
    expect(formatColumnAgeTooltip(empty, 'Backlog', now)).toBe('');
  });
});
