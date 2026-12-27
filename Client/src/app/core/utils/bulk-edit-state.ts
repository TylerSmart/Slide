import { fromIsoDateString } from '../api/iso-date';
import {
  BoardCustomFieldDto,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  CardRecurrenceModes,
  CustomFieldTypes,
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPattern,
  RecurrenceMonthlyPatterns,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';

export const BULK_MIXED_SENTINEL = '__SLIDE_BULK_MIXED__';

export interface ScalarFieldAnalysis<T> {
  readonly isMixed: boolean;
  readonly commonValue: T | null;
}

export interface DateFieldAnalysis {
  readonly isMixed: boolean;
  readonly commonDate: Date | null;
}

export type TriStateValue = 'all' | 'mixed' | 'none';

export interface TriStateItemAnalysis {
  readonly id: string;
  readonly initial: TriStateValue;
  readonly selectedCount: number;
  readonly totalCount: number;
}

export interface NormalizedBulkRecurrence {
  readonly frequency: CardRecurrenceFrequency;
  readonly intervalDays: number;
  readonly intervalUnit: RecurrenceIntervalUnit;
  readonly intervalValue: number;
  readonly daysOfWeek: number;
  readonly dayOfMonth: number | null;
  readonly monthlyPattern: RecurrenceMonthlyPattern;
  readonly monthlyOrdinal: RecurrenceMonthlyOrdinal | null;
  readonly monthlyDayType: RecurrenceMonthlyDayType | null;
  readonly mode: CardRecurrenceMode;
  readonly requeueImmediately: boolean;
  readonly targetColumnId: string | null;
  readonly resetChecklists: boolean;
}

export interface RecurrenceFieldAnalysis {
  readonly isMixed: boolean;
  readonly common: NormalizedBulkRecurrence | null;
}

export interface CustomFieldAnalysis {
  readonly isMixed: boolean;
  readonly commonText: string;
  readonly commonNumber: string;
  readonly commonDate: Date | null;
  readonly commonBool: boolean | null;
}

export function analyzeScalarField<T>(
  cards: readonly CardSummaryDto[],
  getter: (card: CardSummaryDto) => T,
  equals: (a: T, b: T) => boolean = (a, b) => a === b,
): ScalarFieldAnalysis<T> {
  if (cards.length === 0) {
    return { isMixed: false, commonValue: null };
  }
  const first = getter(cards[0]);
  for (let i = 1; i < cards.length; i++) {
    if (!equals(first, getter(cards[i]))) {
      return { isMixed: true, commonValue: null };
    }
  }
  return { isMixed: false, commonValue: first };
}

function toUtcDayKey(iso: string | null | undefined): string {
  if (!iso) {
    return '';
  }
  const trimmed = iso.trim();
  if (trimmed.length >= 10 && /^\d{4}-\d{2}-\d{2}/.test(trimmed)) {
    return trimmed.slice(0, 10);
  }
  const parsed = Date.parse(trimmed);
  if (Number.isNaN(parsed)) {
    return '';
  }
  return new Date(parsed).toISOString().slice(0, 10);
}

export function analyzeDateField(
  cards: readonly CardSummaryDto[],
  getter: (card: CardSummaryDto) => string | null | undefined,
): DateFieldAnalysis {
  if (cards.length === 0) {
    return { isMixed: false, commonDate: null };
  }
  const firstKey = toUtcDayKey(getter(cards[0]));
  for (let i = 1; i < cards.length; i++) {
    if (toUtcDayKey(getter(cards[i])) !== firstKey) {
      return { isMixed: true, commonDate: null };
    }
  }
  if (!firstKey) {
    return { isMixed: false, commonDate: null };
  }
  return { isMixed: false, commonDate: fromIsoDateString(getter(cards[0])) };
}

export function analyzeTriStateCollection(
  cards: readonly CardSummaryDto[],
  itemIds: readonly string[],
  cardItemIdsGetter: (card: CardSummaryDto) => readonly string[],
): ReadonlyMap<string, TriStateItemAnalysis> {
  const result = new Map<string, TriStateItemAnalysis>();
  const totalCount = cards.length;
  for (const id of itemIds) {
    let selectedCount = 0;
    for (const card of cards) {
      if (cardItemIdsGetter(card).includes(id)) {
        selectedCount++;
      }
    }
    const initial: TriStateValue =
      totalCount === 0 || selectedCount === 0
        ? 'none'
        : selectedCount === totalCount
          ? 'all'
          : 'mixed';
    result.set(id, { id, initial, selectedCount, totalCount });
  }
  return result;
}

export function normalizeCardRecurrence(card: CardSummaryDto): NormalizedBulkRecurrence {
  const rawFreq = card.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
  const isLegacyCustomDays = rawFreq === CardRecurrenceFrequencies.CustomDays;
  const frequency = isLegacyCustomDays ? CardRecurrenceFrequencies.Custom : rawFreq;
  const intervalDays = card.recurrenceIntervalDays ?? 7;
  const intervalUnit = isLegacyCustomDays
    ? RecurrenceIntervalUnits.Days
    : (card.recurrenceIntervalUnit ?? RecurrenceIntervalUnits.Weeks);
  const intervalValue = isLegacyCustomDays ? intervalDays : (card.recurrenceIntervalValue ?? 1);
  const daysOfWeek =
    frequency === CardRecurrenceFrequencies.Weekly ||
    frequency === CardRecurrenceFrequencies.Biweekly ||
    (frequency === CardRecurrenceFrequencies.Custom &&
      intervalUnit === RecurrenceIntervalUnits.Weeks)
      ? (card.recurrenceDaysOfWeek ?? 0) & 127
      : 0;
  const isMonthlyOrYearly =
    frequency === CardRecurrenceFrequencies.Monthly ||
    frequency === CardRecurrenceFrequencies.Yearly ||
    (frequency === CardRecurrenceFrequencies.Custom &&
      (intervalUnit === RecurrenceIntervalUnits.Months ||
        intervalUnit === RecurrenceIntervalUnits.Years));
  const rawMonthlyPattern = isMonthlyOrYearly
    ? (card.recurrenceMonthlyPattern ?? RecurrenceMonthlyPatterns.DayOfMonth)
    : RecurrenceMonthlyPatterns.DayOfMonth;
  const monthlyPattern =
    rawMonthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday ||
    rawMonthlyPattern === RecurrenceMonthlyPatterns.LastDayOfMonth
      ? rawMonthlyPattern
      : RecurrenceMonthlyPatterns.DayOfMonth;
  const dayOfMonth =
    isMonthlyOrYearly && monthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth
      ? (card.recurrenceDayOfMonth ?? null)
      : null;
  const monthlyOrdinal =
    isMonthlyOrYearly && monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
      ? (card.recurrenceMonthlyOrdinal ?? RecurrenceMonthlyOrdinals.First)
      : null;
  const monthlyDayType =
    isMonthlyOrYearly && monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
      ? (card.recurrenceMonthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday)
      : null;

  if (frequency === CardRecurrenceFrequencies.None) {
    return {
      frequency: CardRecurrenceFrequencies.None,
      intervalDays: 7,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 1,
      daysOfWeek: 0,
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: null,
      monthlyDayType: null,
      mode: CardRecurrenceModes.AfterCompletion,
      requeueImmediately: true,
      targetColumnId: null,
      resetChecklists: true,
    };
  }

  return {
    frequency,
    intervalDays,
    intervalUnit,
    intervalValue,
    daysOfWeek,
    dayOfMonth,
    monthlyPattern,
    monthlyOrdinal,
    monthlyDayType,
    mode: card.recurrenceMode ?? CardRecurrenceModes.AfterCompletion,
    requeueImmediately: card.recurrenceRequeueImmediately ?? false,
    targetColumnId: card.recurrenceTargetColumnId ?? null,
    resetChecklists: card.recurrenceResetChecklists ?? true,
  };
}

function recurrencesEqual(a: NormalizedBulkRecurrence, b: NormalizedBulkRecurrence): boolean {
  return (
    a.frequency === b.frequency &&
    a.intervalUnit === b.intervalUnit &&
    a.intervalValue === b.intervalValue &&
    a.daysOfWeek === b.daysOfWeek &&
    a.dayOfMonth === b.dayOfMonth &&
    a.monthlyPattern === b.monthlyPattern &&
    a.monthlyOrdinal === b.monthlyOrdinal &&
    a.monthlyDayType === b.monthlyDayType &&
    a.mode === b.mode &&
    a.requeueImmediately === b.requeueImmediately &&
    a.targetColumnId === b.targetColumnId &&
    a.resetChecklists === b.resetChecklists
  );
}

export function analyzeRecurrenceField(cards: readonly CardSummaryDto[]): RecurrenceFieldAnalysis {
  if (cards.length === 0) {
    return { isMixed: false, common: null };
  }
  const first = normalizeCardRecurrence(cards[0]);
  for (let i = 1; i < cards.length; i++) {
    if (!recurrencesEqual(first, normalizeCardRecurrence(cards[i]))) {
      return { isMixed: true, common: null };
    }
  }
  return { isMixed: false, common: first };
}

export function analyzeCustomField(
  cards: readonly CardSummaryDto[],
  fieldDef: BoardCustomFieldDto,
): CustomFieldAnalysis {
  if (cards.length === 0) {
    return {
      isMixed: false,
      commonText: '',
      commonNumber: '',
      commonDate: null,
      commonBool: null,
    };
  }

  const getValue = (card: CardSummaryDto) =>
    card.customFieldValues.find((v) => v.customFieldId === fieldDef.id) ?? null;

  switch (fieldDef.fieldType) {
    case CustomFieldTypes.Number: {
      const analysis = analyzeScalarField(cards, (c) => getValue(c)?.numberValue ?? null);
      return {
        isMixed: analysis.isMixed,
        commonText: '',
        commonNumber: analysis.commonValue !== null ? String(analysis.commonValue) : '',
        commonDate: null,
        commonBool: null,
      };
    }
    case CustomFieldTypes.Date: {
      const analysis = analyzeDateField(cards, (c) => getValue(c)?.dateValue ?? null);
      return {
        isMixed: analysis.isMixed,
        commonText: '',
        commonNumber: '',
        commonDate: analysis.commonDate,
        commonBool: null,
      };
    }
    case CustomFieldTypes.Checkbox: {
      const analysis = analyzeScalarField(cards, (c) => getValue(c)?.boolValue ?? null);
      return {
        isMixed: analysis.isMixed,
        commonText: '',
        commonNumber: '',
        commonDate: null,
        commonBool: analysis.commonValue,
      };
    }
    default: {
      // Text, Dropdown, Url
      const analysis = analyzeScalarField(cards, (c) => getValue(c)?.textValue?.trim() ?? '');
      return {
        isMixed: analysis.isMixed,
        commonText: analysis.commonValue ?? '',
        commonNumber: '',
        commonDate: null,
        commonBool: null,
      };
    }
  }
}
