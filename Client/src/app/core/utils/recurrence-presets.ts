import {
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPattern,
  RecurrenceMonthlyPatterns,
} from '../models/board.models';
import {
  SLIDE_WEEKDAYS_MASK,
  formatOrdinalNumber,
  formatRecurrenceCadence,
  resolveCardRecurrenceSchedule,
} from './board-features';

export interface RecurrenceRuleValue {
  readonly frequency: CardRecurrenceFrequency;
  readonly intervalDays: number;
  readonly intervalUnit: RecurrenceIntervalUnit;
  readonly intervalValue: number;
  readonly daysOfWeek: number;
  readonly dayOfMonth: number | null;
  readonly monthlyPattern: RecurrenceMonthlyPattern;
  readonly monthlyOrdinal: RecurrenceMonthlyOrdinal | null;
  readonly monthlyDayType: RecurrenceMonthlyDayType | null;
}

export type RecurrencePresetKey =
  | 'mixed'
  | 'none'
  | 'daily'
  | 'weekly_on_day'
  | 'monthly_ordinal_nth'
  | 'monthly_ordinal_last'
  | 'monthly_day_of_month'
  | 'weekdays'
  | 'on_move_to_done'
  | 'custom';

export interface RecurrencePresetOption {
  readonly key: RecurrencePresetKey;
  readonly label: string;
}

export type MonthlySubOptionKey =
  | 'anchor_day'
  | 'anchor_ordinal_nth'
  | 'anchor_ordinal_last'
  | 'last_day'
  | 'custom_day'
  | 'custom_weekday';

export interface MonthlySubOption {
  readonly key: MonthlySubOptionKey;
  readonly label: string;
}

export interface AnchorDateRecurrenceInfo {
  readonly date: Date;
  readonly dayOfWeek: number;
  readonly dayOfWeekFull: string;
  readonly weekdayBit: number;
  readonly dayOfMonth: number;
  readonly dayOfMonthOrdinal: string;
  readonly monthIndex: number;
  readonly monthFull: string;
  readonly daysInMonth: number;
  readonly weekIndex: number;
  readonly nthOrdinal: RecurrenceMonthlyOrdinal | null;
  readonly nthOrdinalWord: string | null;
  readonly isLastWeekdayOfMonth: boolean;
  readonly monthlyDayType: RecurrenceMonthlyDayType;
}

const FULL_WEEKDAY_NAMES: readonly string[] = [
  'Sunday',
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
];

const FULL_MONTH_NAMES: readonly string[] = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
];

const ORDINAL_WORDS: readonly (string | null)[] = [null, 'first', 'second', 'third', 'fourth'];

const NTH_ENUM_VALUES: readonly (RecurrenceMonthlyOrdinal | null)[] = [
  null,
  RecurrenceMonthlyOrdinals.First,
  RecurrenceMonthlyOrdinals.Second,
  RecurrenceMonthlyOrdinals.Third,
  RecurrenceMonthlyOrdinals.Fourth,
];

export function computeAnchorDateRecurrenceInfo(
  anchorDate?: Date | null,
): AnchorDateRecurrenceInfo {
  const source = anchorDate && !Number.isNaN(anchorDate.getTime()) ? anchorDate : new Date();
  const date = new Date(source.getFullYear(), source.getMonth(), source.getDate());
  const dayOfWeek = date.getDay();
  const dayOfMonth = date.getDate();
  const monthIndex = date.getMonth();
  const daysInMonth = new Date(date.getFullYear(), monthIndex + 1, 0).getDate();
  const weekIndex = Math.floor((dayOfMonth - 1) / 7) + 1;
  const isLastWeekdayOfMonth = dayOfMonth + 7 > daysInMonth;
  const nthOrdinal = weekIndex <= 4 ? (NTH_ENUM_VALUES[weekIndex] ?? null) : null;
  const nthOrdinalWord = weekIndex <= 4 ? (ORDINAL_WORDS[weekIndex] ?? null) : null;

  return {
    date,
    dayOfWeek,
    dayOfWeekFull: FULL_WEEKDAY_NAMES[dayOfWeek],
    weekdayBit: 1 << dayOfWeek,
    dayOfMonth,
    dayOfMonthOrdinal: formatOrdinalNumber(dayOfMonth),
    monthIndex,
    monthFull: FULL_MONTH_NAMES[monthIndex],
    daysInMonth,
    weekIndex,
    nthOrdinal,
    nthOrdinalWord,
    isLastWeekdayOfMonth,
    monthlyDayType: dayOfWeek as RecurrenceMonthlyDayType,
  };
}

export function buildRecurrencePresetOptions(
  anchorDate: Date | null | undefined,
  opts: {
    readonly allowNone?: boolean;
    readonly allowMixed?: boolean;
    readonly allowOnMoveToDone?: boolean;
  } = {},
): readonly RecurrencePresetOption[] {
  const info = computeAnchorDateRecurrenceInfo(anchorDate);
  const options: RecurrencePresetOption[] = [];

  if (opts.allowMixed) {
    options.push({ key: 'mixed', label: 'Mixed schedules (keep existing)' });
  }
  if (opts.allowNone !== false) {
    options.push({ key: 'none', label: 'Does not repeat' });
  }

  options.push({ key: 'daily', label: 'Daily' });
  options.push({ key: 'weekly_on_day', label: `Weekly on ${info.dayOfWeekFull}` });

  if (info.nthOrdinal !== null && info.nthOrdinalWord !== null) {
    options.push({
      key: 'monthly_ordinal_nth',
      label: `Monthly on the ${info.nthOrdinalWord} ${info.dayOfWeekFull}`,
    });
  }
  if (info.isLastWeekdayOfMonth) {
    options.push({
      key: 'monthly_ordinal_last',
      label: `Monthly on the last ${info.dayOfWeekFull}`,
    });
  }

  options.push({
    key: 'monthly_day_of_month',
    label: `Monthly on the ${info.dayOfMonthOrdinal}`,
  });
  options.push({ key: 'weekdays', label: 'Every weekday (Mon - Fri)' });

  if (opts.allowOnMoveToDone) {
    options.push({ key: 'on_move_to_done', label: 'On move to Done' });
  }

  options.push({ key: 'custom', label: 'Custom...' });
  return options;
}

export function buildScheduleForPreset(
  preset: RecurrencePresetKey,
  anchorDate: Date | null | undefined,
  currentValue?: RecurrenceRuleValue | null,
): RecurrenceRuleValue {
  const info = computeAnchorDateRecurrenceInfo(anchorDate);

  switch (preset) {
    case 'none':
      return {
        frequency: CardRecurrenceFrequencies.None,
        intervalDays: 7,
        intervalUnit: RecurrenceIntervalUnits.Days,
        intervalValue: 1,
        daysOfWeek: 0,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'daily':
      return {
        frequency: CardRecurrenceFrequencies.Daily,
        intervalDays: 1,
        intervalUnit: RecurrenceIntervalUnits.Days,
        intervalValue: 1,
        daysOfWeek: 0,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'weekly_on_day':
      return {
        frequency: CardRecurrenceFrequencies.Weekly,
        intervalDays: 7,
        intervalUnit: RecurrenceIntervalUnits.Weeks,
        intervalValue: 1,
        daysOfWeek: info.weekdayBit,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'monthly_ordinal_nth':
      return {
        frequency: CardRecurrenceFrequencies.Monthly,
        intervalDays: 30,
        intervalUnit: RecurrenceIntervalUnits.Months,
        intervalValue: 1,
        daysOfWeek: 0,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: info.nthOrdinal ?? RecurrenceMonthlyOrdinals.Last,
        monthlyDayType: info.monthlyDayType,
      };

    case 'monthly_ordinal_last':
      return {
        frequency: CardRecurrenceFrequencies.Monthly,
        intervalDays: 30,
        intervalUnit: RecurrenceIntervalUnits.Months,
        intervalValue: 1,
        daysOfWeek: 0,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: RecurrenceMonthlyOrdinals.Last,
        monthlyDayType: info.monthlyDayType,
      };

    case 'monthly_day_of_month':
      return {
        frequency: CardRecurrenceFrequencies.Monthly,
        intervalDays: 30,
        intervalUnit: RecurrenceIntervalUnits.Months,
        intervalValue: 1,
        daysOfWeek: 0,
        dayOfMonth: info.dayOfMonth,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'weekdays':
      return {
        frequency: CardRecurrenceFrequencies.Weekly,
        intervalDays: 7,
        intervalUnit: RecurrenceIntervalUnits.Weeks,
        intervalValue: 1,
        daysOfWeek: SLIDE_WEEKDAYS_MASK,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'custom': {
      if (!currentValue || currentValue.frequency === CardRecurrenceFrequencies.None) {
        return {
          frequency: CardRecurrenceFrequencies.Custom,
          intervalDays: 7,
          intervalUnit: RecurrenceIntervalUnits.Weeks,
          intervalValue: 1,
          daysOfWeek: info.weekdayBit,
          dayOfMonth: info.dayOfMonth,
          monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
          monthlyOrdinal: info.nthOrdinal ?? RecurrenceMonthlyOrdinals.First,
          monthlyDayType: info.monthlyDayType,
        };
      }

      const resolved = resolveCardRecurrenceSchedule(
        currentValue.frequency,
        currentValue.intervalDays,
        currentValue.intervalUnit,
        currentValue.intervalValue,
        currentValue.daysOfWeek,
        currentValue.dayOfMonth,
        currentValue.monthlyPattern,
        currentValue.monthlyOrdinal,
        currentValue.monthlyDayType,
      );
      const isMonthlyOrYearly =
        resolved.unit === RecurrenceIntervalUnits.Months ||
        resolved.unit === RecurrenceIntervalUnits.Years;

      return {
        frequency: CardRecurrenceFrequencies.Custom,
        intervalDays: currentValue.intervalDays,
        intervalUnit: resolved.unit,
        intervalValue: resolved.interval,
        daysOfWeek:
          resolved.unit === RecurrenceIntervalUnits.Weeks
            ? resolved.daysOfWeekMask || info.weekdayBit
            : 0,
        dayOfMonth: isMonthlyOrYearly ? (resolved.dayOfMonth ?? info.dayOfMonth) : null,
        monthlyPattern: isMonthlyOrYearly
          ? resolved.monthlyPattern
          : RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: isMonthlyOrYearly
          ? (resolved.monthlyOrdinal ?? info.nthOrdinal ?? RecurrenceMonthlyOrdinals.First)
          : null,
        monthlyDayType: isMonthlyOrYearly ? (resolved.monthlyDayType ?? info.monthlyDayType) : null,
      };
    }

    default:
      return buildScheduleForPreset('weekly_on_day', anchorDate);
  }
}

export function matchPresetForSchedule(
  value: RecurrenceRuleValue,
  anchorDate: Date | null | undefined,
  opts: {
    readonly allowNone?: boolean;
    readonly allowMixed?: boolean;
    readonly isMixed?: boolean;
    readonly allowOnMoveToDone?: boolean;
    readonly isOnMoveToDone?: boolean;
  } = {},
): RecurrencePresetKey {
  if (opts.allowMixed && opts.isMixed) {
    return 'mixed';
  }
  if (opts.allowOnMoveToDone && opts.isOnMoveToDone) {
    return 'on_move_to_done';
  }
  if (value.frequency === CardRecurrenceFrequencies.None) {
    return opts.allowNone !== false ? 'none' : 'custom';
  }

  const info = computeAnchorDateRecurrenceInfo(anchorDate);
  const resolved = resolveCardRecurrenceSchedule(
    value.frequency,
    value.intervalDays,
    value.intervalUnit,
    value.intervalValue,
    value.daysOfWeek,
    value.dayOfMonth,
    value.monthlyPattern,
    value.monthlyOrdinal,
    value.monthlyDayType,
  );

  if (resolved.unit === RecurrenceIntervalUnits.Days && resolved.interval === 1) {
    return 'daily';
  }

  if (resolved.unit === RecurrenceIntervalUnits.Weeks && resolved.interval === 1) {
    if (resolved.daysOfWeekMask === SLIDE_WEEKDAYS_MASK) {
      return 'weekdays';
    }
    if (resolved.daysOfWeekMask === info.weekdayBit) {
      return 'weekly_on_day';
    }
  }

  if (resolved.unit === RecurrenceIntervalUnits.Months && resolved.interval === 1) {
    if (
      resolved.monthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth &&
      resolved.dayOfMonth === info.dayOfMonth
    ) {
      return 'monthly_day_of_month';
    }
    if (resolved.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday) {
      if (
        info.nthOrdinal !== null &&
        resolved.monthlyOrdinal === info.nthOrdinal &&
        resolved.monthlyDayType === info.monthlyDayType
      ) {
        return 'monthly_ordinal_nth';
      }
      if (
        info.isLastWeekdayOfMonth &&
        resolved.monthlyOrdinal === RecurrenceMonthlyOrdinals.Last &&
        resolved.monthlyDayType === info.monthlyDayType
      ) {
        return 'monthly_ordinal_last';
      }
    }
  }

  return 'custom';
}

export function buildMonthlySubOptions(
  anchorDate: Date | null | undefined,
  unitLabel: 'Monthly' | 'Yearly' = 'Monthly',
): readonly MonthlySubOption[] {
  const info = computeAnchorDateRecurrenceInfo(anchorDate);
  const options: MonthlySubOption[] = [
    { key: 'anchor_day', label: `${unitLabel} on day ${info.dayOfMonth}` },
  ];

  if (info.nthOrdinal !== null && info.nthOrdinalWord !== null) {
    options.push({
      key: 'anchor_ordinal_nth',
      label: `${unitLabel} on the ${info.nthOrdinalWord} ${info.dayOfWeekFull}`,
    });
  }
  if (info.isLastWeekdayOfMonth) {
    options.push({
      key: 'anchor_ordinal_last',
      label: `${unitLabel} on the last ${info.dayOfWeekFull}`,
    });
  }

  options.push({ key: 'last_day', label: `${unitLabel} on the last day` });
  options.push({ key: 'custom_day', label: `${unitLabel} on another day...` });
  options.push({ key: 'custom_weekday', label: `${unitLabel} on another weekday...` });
  return options;
}

export function matchMonthlySubOption(
  value: RecurrenceRuleValue,
  anchorDate: Date | null | undefined,
): MonthlySubOptionKey {
  const info = computeAnchorDateRecurrenceInfo(anchorDate);

  if (value.monthlyPattern === RecurrenceMonthlyPatterns.LastDayOfMonth) {
    return 'last_day';
  }

  if (value.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday) {
    if (
      info.nthOrdinal !== null &&
      value.monthlyOrdinal === info.nthOrdinal &&
      value.monthlyDayType === info.monthlyDayType
    ) {
      return 'anchor_ordinal_nth';
    }
    if (
      info.isLastWeekdayOfMonth &&
      value.monthlyOrdinal === RecurrenceMonthlyOrdinals.Last &&
      value.monthlyDayType === info.monthlyDayType
    ) {
      return 'anchor_ordinal_last';
    }
    return 'custom_weekday';
  }

  if (value.dayOfMonth === null || value.dayOfMonth === info.dayOfMonth) {
    return 'anchor_day';
  }

  return 'custom_day';
}

export function applyMonthlySubOption(
  subKey: MonthlySubOptionKey,
  anchorDate: Date | null | undefined,
  currentValue: RecurrenceRuleValue,
): RecurrenceRuleValue {
  const info = computeAnchorDateRecurrenceInfo(anchorDate);

  switch (subKey) {
    case 'anchor_day':
      return {
        ...currentValue,
        dayOfMonth: info.dayOfMonth,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'anchor_ordinal_nth':
      return {
        ...currentValue,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: info.nthOrdinal ?? RecurrenceMonthlyOrdinals.Last,
        monthlyDayType: info.monthlyDayType,
      };

    case 'anchor_ordinal_last':
      return {
        ...currentValue,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: RecurrenceMonthlyOrdinals.Last,
        monthlyDayType: info.monthlyDayType,
      };

    case 'last_day':
      return {
        ...currentValue,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.LastDayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'custom_day':
      return {
        ...currentValue,
        dayOfMonth: currentValue.dayOfMonth ?? info.dayOfMonth,
        monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: null,
        monthlyDayType: null,
      };

    case 'custom_weekday':
      return {
        ...currentValue,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal:
          currentValue.monthlyOrdinal ?? info.nthOrdinal ?? RecurrenceMonthlyOrdinals.First,
        monthlyDayType:
          currentValue.monthlyDayType ?? info.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
      };
  }
}

export function formatRecurrenceTriggerLabel(
  preset: RecurrencePresetKey,
  value: RecurrenceRuleValue,
  anchorDate: Date | null | undefined,
  opts: {
    readonly allowNone?: boolean;
    readonly allowMixed?: boolean;
    readonly allowOnMoveToDone?: boolean;
  } = {},
): string {
  const options = buildRecurrencePresetOptions(anchorDate, opts);
  if (preset !== 'custom') {
    const matched = options.find((o) => o.key === preset);
    if (matched) {
      return matched.label;
    }
  }

  if (value.frequency === CardRecurrenceFrequencies.None) {
    return 'Does not repeat';
  }

  const formatted = formatRecurrenceCadence(
    value.frequency,
    value.intervalDays,
    value.intervalUnit,
    value.intervalValue,
    value.daysOfWeek,
    value.dayOfMonth,
    value.monthlyPattern,
    value.monthlyOrdinal,
    value.monthlyDayType,
  );
  return formatted || 'Custom...';
}

export function serializeRecurrenceValueKey(value: RecurrenceRuleValue): string {
  const resolved = resolveCardRecurrenceSchedule(
    value.frequency,
    value.intervalDays,
    value.intervalUnit,
    value.intervalValue,
    value.daysOfWeek,
    value.dayOfMonth,
    value.monthlyPattern,
    value.monthlyOrdinal,
    value.monthlyDayType,
  );
  const isMonthlyOrYearly =
    resolved.unit === RecurrenceIntervalUnits.Months ||
    resolved.unit === RecurrenceIntervalUnits.Years;
  return [
    value.frequency,
    resolved.unit,
    resolved.interval,
    resolved.unit === RecurrenceIntervalUnits.Weeks ? resolved.daysOfWeekMask : 0,
    isMonthlyOrYearly ? resolved.monthlyPattern : '',
    isMonthlyOrYearly && resolved.monthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth
      ? (resolved.dayOfMonth ?? '')
      : '',
    isMonthlyOrYearly && resolved.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
      ? (resolved.monthlyOrdinal ?? '')
      : '',
    isMonthlyOrYearly && resolved.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
      ? (resolved.monthlyDayType ?? '')
      : '',
  ].join('|');
}
