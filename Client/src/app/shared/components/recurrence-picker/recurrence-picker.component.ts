import { Component, computed, effect, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  CardRecurrenceFrequencies,
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyPatterns,
} from '../../../core/models/board.models';
import {
  RECURRENCE_MONTHLY_DAY_TYPE_OPTIONS,
  RECURRENCE_MONTHLY_ORDINAL_OPTIONS,
  RECURRENCE_WEEKDAYS,
  resolveCardRecurrenceSchedule,
} from '../../../core/utils/board-features';
import {
  MonthlySubOption,
  MonthlySubOptionKey,
  RecurrencePresetKey,
  RecurrencePresetOption,
  RecurrenceRuleValue,
  applyMonthlySubOption,
  buildMonthlySubOptions,
  buildRecurrencePresetOptions,
  buildScheduleForPreset,
  computeAnchorDateRecurrenceInfo,
  formatRecurrenceTriggerLabel,
  matchMonthlySubOption,
  matchPresetForSchedule,
  serializeRecurrenceValueKey,
} from '../../../core/utils/recurrence-presets';

@Component({
  selector: 'app-recurrence-picker',
  imports: [
    FormsModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
  ],
  templateUrl: './recurrence-picker.component.html',
  styleUrl: './recurrence-picker.component.scss',
})
export class RecurrencePickerComponent {
  readonly value = input.required<RecurrenceRuleValue>();
  readonly anchorDate = input<Date | null>(null);
  readonly label = input<string>('Repeat');
  readonly allowNone = input<boolean>(true);
  readonly allowMixed = input<boolean>(false);
  readonly isMixed = input<boolean>(false);
  readonly allowOnMoveToDone = input<boolean>(false);
  readonly isOnMoveToDone = input<boolean>(false);
  readonly compact = input<boolean>(false);
  readonly disabled = input<boolean>(false);
  readonly selectTestId = input<string>('recurrence-preset-select');
  readonly testIdPrefix = input<string>('recurrence');

  readonly valueChange = output<RecurrenceRuleValue>();
  readonly mixedSelected = output<void>();
  readonly moveToDoneSelected = output<void>();

  protected readonly weekdays = RECURRENCE_WEEKDAYS;
  protected readonly monthlyOrdinalOptions = RECURRENCE_MONTHLY_ORDINAL_OPTIONS;
  protected readonly monthlyDayTypeOptions = RECURRENCE_MONTHLY_DAY_TYPE_OPTIONS;
  protected readonly unitConstants = RecurrenceIntervalUnits;

  protected readonly selectedPreset = signal<RecurrencePresetKey>('none');
  protected readonly monthlySubChoice = signal<MonthlySubOptionKey>('anchor_day');

  private lastExternalStateKey: string | null = null;
  private lastAnchorKey: string | null = null;

  protected readonly resolvedSchedule = computed(() => {
    const val = this.value();
    return resolveCardRecurrenceSchedule(
      val.frequency,
      val.intervalDays,
      val.intervalUnit,
      val.intervalValue,
      val.daysOfWeek,
      val.dayOfMonth,
      val.monthlyPattern,
      val.monthlyOrdinal,
      val.monthlyDayType,
    );
  });

  protected readonly presetOptions = computed<readonly RecurrencePresetOption[]>(() =>
    buildRecurrencePresetOptions(this.anchorDate(), {
      allowNone: this.allowNone(),
      allowMixed: this.allowMixed(),
      allowOnMoveToDone: this.allowOnMoveToDone(),
    }),
  );

  protected readonly triggerLabel = computed<string>(() =>
    formatRecurrenceTriggerLabel(this.selectedPreset(), this.value(), this.anchorDate(), {
      allowNone: this.allowNone(),
      allowMixed: this.allowMixed(),
      allowOnMoveToDone: this.allowOnMoveToDone(),
    }),
  );

  protected readonly unitOptions = computed(() => {
    const plural = this.resolvedSchedule().interval !== 1;
    return [
      { value: RecurrenceIntervalUnits.Days, label: plural ? 'days' : 'day' },
      { value: RecurrenceIntervalUnits.Weeks, label: plural ? 'weeks' : 'week' },
      { value: RecurrenceIntervalUnits.Months, label: plural ? 'months' : 'month' },
      { value: RecurrenceIntervalUnits.Years, label: plural ? 'years' : 'year' },
    ];
  });

  protected readonly monthlySubOptions = computed<readonly MonthlySubOption[]>(() =>
    buildMonthlySubOptions(
      this.anchorDate(),
      this.resolvedSchedule().unit === RecurrenceIntervalUnits.Years ? 'Yearly' : 'Monthly',
    ),
  );

  constructor() {
    effect(() => {
      const val = this.value();
      const anchor = this.anchorDate();
      const mixed = this.isMixed();
      const onDone = this.isOnMoveToDone();
      const allowNone = this.allowNone();
      const allowMixed = this.allowMixed();
      const allowOnDone = this.allowOnMoveToDone();

      const stateKey = `${serializeRecurrenceValueKey(val)}|${mixed}|${onDone}|${allowNone}|${allowMixed}|${allowOnDone}`;
      const anchorKey = anchor
        ? `${anchor.getFullYear()}-${anchor.getMonth()}-${anchor.getDate()}`
        : '';

      if (stateKey !== this.lastExternalStateKey) {
        this.lastExternalStateKey = stateKey;
        this.lastAnchorKey = anchorKey;
        const matched = matchPresetForSchedule(val, anchor, {
          allowNone,
          allowMixed,
          isMixed: mixed,
          allowOnMoveToDone: allowOnDone,
          isOnMoveToDone: onDone,
        });
        untracked(() => {
          this.selectedPreset.set(matched);
          if (matched === 'custom') {
            this.monthlySubChoice.set(matchMonthlySubOption(this.toCustomRuleValue(val), anchor));
          }
        });
        return;
      }

      if (anchorKey !== this.lastAnchorKey) {
        this.lastAnchorKey = anchorKey;
        untracked(() => {
          const currentPreset = this.selectedPreset();
          if (currentPreset === 'custom') {
            this.monthlySubChoice.set(matchMonthlySubOption(this.toCustomRuleValue(val), anchor));
            return;
          }
          if (
            currentPreset === 'weekly_on_day' ||
            currentPreset === 'monthly_ordinal_nth' ||
            currentPreset === 'monthly_ordinal_last' ||
            currentPreset === 'monthly_day_of_month'
          ) {
            const info = computeAnchorDateRecurrenceInfo(anchor);
            let targetPreset: RecurrencePresetKey = currentPreset;
            if (currentPreset === 'monthly_ordinal_nth' && info.nthOrdinal === null) {
              targetPreset = 'monthly_ordinal_last';
            } else if (currentPreset === 'monthly_ordinal_last' && !info.isLastWeekdayOfMonth) {
              targetPreset = 'monthly_ordinal_nth';
            }
            this.selectedPreset.set(targetPreset);
            const nextVal = buildScheduleForPreset(targetPreset, anchor, val);
            if (serializeRecurrenceValueKey(nextVal) !== serializeRecurrenceValueKey(val)) {
              this.emitValue(nextVal, false, false);
            }
          }
        });
      }
    });
  }

  protected onPresetSelected(nextPreset: RecurrencePresetKey): void {
    this.selectedPreset.set(nextPreset);
    if (nextPreset === 'mixed') {
      this.lastExternalStateKey = `${serializeRecurrenceValueKey(this.value())}|true|false|${this.allowNone()}|${this.allowMixed()}|${this.allowOnMoveToDone()}`;
      this.mixedSelected.emit();
      return;
    }
    if (nextPreset === 'on_move_to_done') {
      this.lastExternalStateKey = `${serializeRecurrenceValueKey(this.value())}|false|true|${this.allowNone()}|${this.allowMixed()}|${this.allowOnMoveToDone()}`;
      this.moveToDoneSelected.emit();
      return;
    }

    const nextVal = buildScheduleForPreset(nextPreset, this.anchorDate(), this.value());
    if (nextPreset === 'custom') {
      this.monthlySubChoice.set(matchMonthlySubOption(nextVal, this.anchorDate()));
    }
    this.emitValue(nextVal, false, false);
  }

  protected onIntervalValueChanged(raw: string | number): void {
    const parsed = Number(raw);
    if (!Number.isFinite(parsed)) {
      return;
    }
    const clamped = Math.min(3650, Math.max(1, Math.round(parsed)));
    const cur = this.toCustomRuleValue(this.value());
    this.emitValue({
      ...cur,
      intervalValue: clamped,
      intervalDays: cur.intervalUnit === RecurrenceIntervalUnits.Days ? clamped : cur.intervalDays,
    });
  }

  protected onIntervalUnitChanged(unit: RecurrenceIntervalUnit): void {
    const cur = this.toCustomRuleValue(this.value());
    const info = computeAnchorDateRecurrenceInfo(this.anchorDate());
    const isMonthlyOrYearly =
      unit === RecurrenceIntervalUnits.Months || unit === RecurrenceIntervalUnits.Years;

    const nextVal: RecurrenceRuleValue = {
      ...cur,
      intervalUnit: unit,
      daysOfWeek: unit === RecurrenceIntervalUnits.Weeks ? cur.daysOfWeek || info.weekdayBit : 0,
      dayOfMonth: isMonthlyOrYearly ? (cur.dayOfMonth ?? info.dayOfMonth) : null,
      monthlyPattern: isMonthlyOrYearly ? cur.monthlyPattern : RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: isMonthlyOrYearly ? (cur.monthlyOrdinal ?? info.nthOrdinal ?? 1) : null,
      monthlyDayType: isMonthlyOrYearly ? (cur.monthlyDayType ?? info.monthlyDayType) : null,
    };

    if (isMonthlyOrYearly) {
      this.monthlySubChoice.set(matchMonthlySubOption(nextVal, this.anchorDate()));
    }
    this.emitValue(nextVal);
  }

  protected isWeekdaySelected(bit: number): boolean {
    return (this.resolvedSchedule().daysOfWeekMask & bit) !== 0;
  }

  protected toggleWeekday(bit: number): void {
    const cur = this.toCustomRuleValue(this.value());
    const mask = cur.daysOfWeek & 127;
    if ((mask & bit) !== 0 && (mask & ~bit) === 0) {
      return;
    }
    this.emitValue({
      ...cur,
      daysOfWeek: mask ^ bit,
    });
  }

  protected onMonthlySubSelected(subKey: MonthlySubOptionKey): void {
    this.monthlySubChoice.set(subKey);
    const cur = this.toCustomRuleValue(this.value());
    const nextVal = applyMonthlySubOption(subKey, this.anchorDate(), cur);
    this.emitValue(nextVal);
  }

  protected onCustomDayOfMonthChanged(raw: string | number | null): void {
    const cur = this.toCustomRuleValue(this.value());
    const info = computeAnchorDateRecurrenceInfo(this.anchorDate());
    if (raw === null || raw === '' || raw === undefined) {
      return;
    }
    const parsed = Number(raw);
    if (!Number.isFinite(parsed)) {
      return;
    }
    const clamped = Math.min(31, Math.max(1, Math.round(parsed)));
    this.emitValue({
      ...cur,
      dayOfMonth: clamped || info.dayOfMonth,
    });
  }

  protected onCustomOrdinalChanged(ordinal: RecurrenceMonthlyOrdinal): void {
    const cur = this.toCustomRuleValue(this.value());
    this.emitValue({
      ...cur,
      monthlyOrdinal: ordinal,
    });
  }

  protected onCustomDayTypeChanged(dayType: RecurrenceMonthlyDayType): void {
    const cur = this.toCustomRuleValue(this.value());
    this.emitValue({
      ...cur,
      monthlyDayType: dayType,
    });
  }

  private toCustomRuleValue(val: RecurrenceRuleValue): RecurrenceRuleValue {
    const resolved = resolveCardRecurrenceSchedule(
      val.frequency,
      val.intervalDays,
      val.intervalUnit,
      val.intervalValue,
      val.daysOfWeek,
      val.dayOfMonth,
      val.monthlyPattern,
      val.monthlyOrdinal,
      val.monthlyDayType,
    );
    return {
      frequency: CardRecurrenceFrequencies.Custom,
      intervalDays: val.intervalDays,
      intervalUnit: resolved.unit,
      intervalValue: resolved.interval,
      daysOfWeek: resolved.daysOfWeekMask,
      dayOfMonth: resolved.dayOfMonth,
      monthlyPattern: resolved.monthlyPattern,
      monthlyOrdinal: resolved.monthlyOrdinal,
      monthlyDayType: resolved.monthlyDayType,
    };
  }

  private emitValue(nextVal: RecurrenceRuleValue, mixed = false, onDone = false): void {
    this.lastExternalStateKey = `${serializeRecurrenceValueKey(nextVal)}|${mixed}|${onDone}|${this.allowNone()}|${this.allowMixed()}|${this.allowOnMoveToDone()}`;
    this.valueChange.emit(nextVal);
  }
}
