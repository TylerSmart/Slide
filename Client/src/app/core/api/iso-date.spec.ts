import {
  isIsoDateDueSoon,
  isIsoDateOverdue,
  isIsoDateToday,
  toDateOnly,
  toMiddayUtcIso,
} from './iso-date';

describe('iso-date calendar helpers', () => {
  const afternoonTodayMs = new Date(2026, 11, 18, 17, 30, 0).getTime();

  it('treats today midday UTC as due today and not overdue even in the evening', () => {
    expect(isIsoDateToday('2026-12-18T12:00:00.000Z', afternoonTodayMs)).toBe(true);
    expect(isIsoDateOverdue('2026-12-18T12:00:00.000Z', afternoonTodayMs)).toBe(false);
    expect(isIsoDateDueSoon('2026-12-18T12:00:00.000Z', 7, afternoonTodayMs)).toBe(true);
  });

  it('flags prior calendar days as overdue and upcoming window cleanly', () => {
    expect(isIsoDateToday('2026-12-17T12:00:00.000Z', afternoonTodayMs)).toBe(false);
    expect(isIsoDateOverdue('2026-12-17T12:00:00.000Z', afternoonTodayMs)).toBe(true);
    expect(isIsoDateDueSoon('2026-12-17T12:00:00.000Z', 7, afternoonTodayMs)).toBe(false);

    expect(isIsoDateDueSoon('2026-12-25T12:00:00.000Z', 7, afternoonTodayMs)).toBe(true);
    expect(isIsoDateDueSoon('2026-12-26T12:00:00.000Z', 7, afternoonTodayMs)).toBe(false);
    expect(isIsoDateOverdue(null, afternoonTodayMs)).toBe(false);
    expect(isIsoDateToday(undefined, afternoonTodayMs)).toBe(false);
  });

  it('round-trips local Date through toMiddayUtcIso preserving calendar day', () => {
    const localDate = new Date(2026, 11, 18, 22, 15, 0);
    expect(toDateOnly(localDate)).toBe('2026-12-18');
    expect(toMiddayUtcIso(localDate)).toBe('2026-12-18T12:00:00.000Z');
  });
});
