import {
  CardRecurrenceFrequencies,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
} from '../models/board.models';
import { SLIDE_WEEKDAYS_MASK } from './board-features';
import {
  RecurrenceRuleValue,
  applyMonthlySubOption,
  buildMonthlySubOptions,
  buildRecurrencePresetOptions,
  buildScheduleForPreset,
  computeAnchorDateRecurrenceInfo,
  matchMonthlySubOption,
  matchPresetForSchedule,
} from './recurrence-presets';

describe('recurrence-presets (Slide)', () => {
  it('computes 1st, 2nd, 3rd, 4th-only, 4th+last, 5th-only, and leap-day weekday options accurately', () => {
    // 1st Tuesday: Dec 1, 2026
    const dec1 = new Date(2026, 11, 1);
    const dec1Opts = buildRecurrencePresetOptions(dec1);
    expect(dec1Opts.map((o) => o.label)).toEqual([
      'Does not repeat',
      'Daily',
      'Weekly on Tuesday',
      'Monthly on the first Tuesday',
      'Monthly on the 1st',
      'Every weekday (Mon - Fri)',
      'Custom...',
    ]);

    // 2nd Tuesday: Dec 8, 2026
    const dec8Opts = buildRecurrencePresetOptions(new Date(2026, 11, 8));
    expect(dec8Opts.some((o) => o.label === 'Monthly on the second Tuesday')).toBe(true);
    expect(dec8Opts.some((o) => o.label === 'Monthly on the last Tuesday')).toBe(false);

    // 3rd Tuesday: Dec 15, 2026
    const dec15Opts = buildRecurrencePresetOptions(new Date(2026, 11, 15));
    expect(dec15Opts.some((o) => o.label === 'Monthly on the third Tuesday')).toBe(true);
    expect(dec15Opts.some((o) => o.label === 'Monthly on the last Tuesday')).toBe(false);

    // 4th Tuesday NOT last: Dec 22, 2026 (Dec 29 is 5th Tuesday)
    const dec22Opts = buildRecurrencePresetOptions(new Date(2026, 11, 22));
    expect(dec22Opts.some((o) => o.label === 'Monthly on the fourth Tuesday')).toBe(true);
    expect(dec22Opts.some((o) => o.label === 'Monthly on the last Tuesday')).toBe(false);

    // 4th Tuesday AND last: Feb 24, 2026 (28-day Feb -> Feb 24 + 7 = 31 > 28)
    const feb24Opts = buildRecurrencePresetOptions(new Date(2026, 1, 24));
    expect(feb24Opts.map((o) => o.label)).toEqual([
      'Does not repeat',
      'Daily',
      'Weekly on Tuesday',
      'Monthly on the fourth Tuesday',
      'Monthly on the last Tuesday',
      'Monthly on the 24th',
      'Every weekday (Mon - Fri)',
      'Custom...',
    ]);

    // 4th Sunday AND last: Dec 27, 2026 (31-day Dec -> Dec 27 + 7 = 34 > 31)
    const dec27Opts = buildRecurrencePresetOptions(new Date(2026, 11, 27));
    expect(dec27Opts.some((o) => o.label === 'Monthly on the fourth Sunday')).toBe(true);
    expect(dec27Opts.some((o) => o.label === 'Monthly on the last Sunday')).toBe(true);

    // 5th Tuesday (last only, never "fifth"): Dec 29, 2026
    const dec29Opts = buildRecurrencePresetOptions(new Date(2026, 11, 29));
    expect(dec29Opts.some((o) => o.label === 'Monthly on the last Tuesday')).toBe(true);
    expect(dec29Opts.some((o) => o.label.includes('fourth'))).toBe(false);
    expect(dec29Opts.some((o) => o.label.includes('fifth'))).toBe(false);

    // Leap-day Feb 29, 2028 (5th Tuesday in Feb 2028 -> last only)
    const feb29Opts = buildRecurrencePresetOptions(new Date(2028, 1, 29));
    expect(feb29Opts.some((o) => o.label === 'Monthly on the last Tuesday')).toBe(true);
    expect(feb29Opts.some((o) => o.label === 'Monthly on the 29th')).toBe(true);
    expect(feb29Opts.some((o) => o.label.includes('fourth'))).toBe(false);
  });

  it('builds and round-trips every Google Calendar preset cleanly', () => {
    // Feb 24, 2026 (Tuesday, both 4th and last)
    const anchor = new Date(2026, 1, 24);
    const info = computeAnchorDateRecurrenceInfo(anchor);
    expect(info.weekdayBit).toBe(4); // Tuesday = 1 << 2

    const weeklyVal = buildScheduleForPreset('weekly_on_day', anchor);
    expect(weeklyVal.frequency).toBe(CardRecurrenceFrequencies.Weekly);
    expect(weeklyVal.daysOfWeek).toBe(4);
    expect(matchPresetForSchedule(weeklyVal, anchor)).toBe('weekly_on_day');

    const fourthVal = buildScheduleForPreset('monthly_ordinal_nth', anchor);
    expect(fourthVal.frequency).toBe(CardRecurrenceFrequencies.Monthly);
    expect(fourthVal.monthlyOrdinal).toBe(RecurrenceMonthlyOrdinals.Fourth);
    expect(fourthVal.monthlyDayType).toBe(RecurrenceMonthlyDayTypes.Tuesday);
    expect(matchPresetForSchedule(fourthVal, anchor)).toBe('monthly_ordinal_nth');

    const lastVal = buildScheduleForPreset('monthly_ordinal_last', anchor);
    expect(lastVal.monthlyOrdinal).toBe(RecurrenceMonthlyOrdinals.Last);
    expect(lastVal.monthlyDayType).toBe(RecurrenceMonthlyDayTypes.Tuesday);
    expect(matchPresetForSchedule(lastVal, anchor)).toBe('monthly_ordinal_last');

    const domVal = buildScheduleForPreset('monthly_day_of_month', anchor);
    expect(domVal.dayOfMonth).toBe(24);
    expect(domVal.monthlyPattern).toBe(RecurrenceMonthlyPatterns.DayOfMonth);
    expect(matchPresetForSchedule(domVal, anchor)).toBe('monthly_day_of_month');

    const weekdaysVal = buildScheduleForPreset('weekdays', anchor);
    expect(weekdaysVal.daysOfWeek).toBe(SLIDE_WEEKDAYS_MASK);
    expect(matchPresetForSchedule(weekdaysVal, anchor)).toBe('weekdays');

    // Legacy unpinned Weekly (daysOfWeek=0) falls back to custom so we don't mislabel it
    const legacyWeekly: RecurrenceRuleValue = {
      frequency: CardRecurrenceFrequencies.Weekly,
      intervalDays: 7,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 1,
      daysOfWeek: 0,
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: null,
      monthlyDayType: null,
    };
    expect(matchPresetForSchedule(legacyWeekly, anchor)).toBe('custom');
  });

  it('builds and matches Monthly sub-options including custom another day/weekday', () => {
    const anchor = new Date(2026, 1, 24);
    const subOpts = buildMonthlySubOptions(anchor, 'Monthly');
    expect(subOpts.map((o) => o.label)).toEqual([
      'Monthly on day 24',
      'Monthly on the fourth Tuesday',
      'Monthly on the last Tuesday',
      'Monthly on the last day',
      'Monthly on another day...',
      'Monthly on another weekday...',
    ]);

    const baseCustom = buildScheduleForPreset('custom', anchor);
    const switchedToFourth = applyMonthlySubOption('anchor_ordinal_nth', anchor, baseCustom);
    expect(matchMonthlySubOption(switchedToFourth, anchor)).toBe('anchor_ordinal_nth');

    const switchedToLast = applyMonthlySubOption('anchor_ordinal_last', anchor, baseCustom);
    expect(matchMonthlySubOption(switchedToLast, anchor)).toBe('anchor_ordinal_last');

    const customDayVal: RecurrenceRuleValue = {
      ...baseCustom,
      intervalUnit: RecurrenceIntervalUnits.Months,
      dayOfMonth: 15,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
    };
    expect(matchMonthlySubOption(customDayVal, anchor)).toBe('custom_day');

    const customWeekdayVal: RecurrenceRuleValue = {
      ...baseCustom,
      intervalUnit: RecurrenceIntervalUnits.Months,
      monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
    };
    expect(matchMonthlySubOption(customWeekdayVal, anchor)).toBe('custom_weekday');
  });
});
