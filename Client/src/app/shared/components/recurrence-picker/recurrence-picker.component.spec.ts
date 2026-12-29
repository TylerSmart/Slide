import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  CardRecurrenceFrequencies,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
} from '../../../core/models/board.models';
import { SLIDE_WEEKDAYS_MASK } from '../../../core/utils/board-features';
import { RecurrenceRuleValue } from '../../../core/utils/recurrence-presets';
import { RecurrencePickerComponent } from './recurrence-picker.component';

@Component({
  imports: [RecurrencePickerComponent],
  template: `
    <app-recurrence-picker
      [value]="value()"
      [anchorDate]="anchorDate()"
      [allowNone]="allowNone()"
      (valueChange)="onChanged($event)"
    />
  `,
})
class TestHostComponent {
  readonly value = signal<RecurrenceRuleValue>({
    frequency: CardRecurrenceFrequencies.None,
    intervalDays: 7,
    intervalUnit: RecurrenceIntervalUnits.Days,
    intervalValue: 1,
    daysOfWeek: 0,
    dayOfMonth: null,
    monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
    monthlyOrdinal: null,
    monthlyDayType: null,
  });
  readonly anchorDate = signal<Date | null>(new Date(2026, 1, 24)); // Tue Feb 24, 2026 (4th & last)
  readonly allowNone = signal(true);
  readonly emitted: RecurrenceRuleValue[] = [];
  coerceOrdinalDefaults = false;

  onChanged(next: RecurrenceRuleValue): void {
    this.emitted.push(next);
    this.value.set(
      this.coerceOrdinalDefaults
        ? {
            ...next,
            monthlyOrdinal: next.monthlyOrdinal ?? RecurrenceMonthlyOrdinals.First,
            monthlyDayType: next.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
          }
        : next,
    );
  }
}

describe('RecurrencePickerComponent (Slide)', () => {
  let fixture: ComponentFixture<TestHostComponent>;
  let host: TestHostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TestHostComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(TestHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function getPicker(): RecurrencePickerComponent {
    return fixture.debugElement.children[0].componentInstance as RecurrencePickerComponent;
  }

  it('shows both fourth and last options for Feb 24, 2026 and only last for Dec 29, 2026', () => {
    const picker = getPicker();
    expect(picker['presetOptions']().map((o) => o.label)).toEqual([
      'Does not repeat',
      'Daily',
      'Weekly on Tuesday',
      'Monthly on the fourth Tuesday',
      'Monthly on the last Tuesday',
      'Monthly on the 24th',
      'Every weekday (Mon - Fri)',
      'Custom...',
    ]);

    host.anchorDate.set(new Date(2026, 11, 29)); // 5th Tue Dec 29
    fixture.detectChanges();
    const dec29Labels = picker['presetOptions']().map((o) => o.label);
    expect(dec29Labels).toContain('Monthly on the last Tuesday');
    expect(dec29Labels.some((l) => l.includes('fourth'))).toBe(false);
  });

  it('keeps Custom panel open during live edits and prevents deselecting last weekday', () => {
    const picker = getPicker();
    picker['onPresetSelected']('custom');
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-custom-panel"]'),
    ).toBeTruthy();
    expect(picker['selectedPreset']()).toBe('custom');

    // Temporarily change interval to 1 day (matches Daily preset semantically, but panel stays in Custom!)
    picker['onIntervalUnitChanged'](RecurrenceIntervalUnits.Days);
    fixture.detectChanges();
    picker['onIntervalValueChanged'](1);
    fixture.detectChanges();
    expect(picker['selectedPreset']()).toBe('custom');
    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-custom-panel"]'),
    ).toBeTruthy();

    // Switch back to Weeks and verify Sun-Sat pill order & non-empty guard
    picker['onIntervalUnitChanged'](RecurrenceIntervalUnits.Weeks);
    fixture.detectChanges();

    const sunBtn = fixture.nativeElement.querySelector(
      '[data-testid="recurrence-weekday-0"]',
    ) as HTMLElement;
    const sunAccessibleBtn = sunBtn.querySelector('button') ?? sunBtn;
    expect(sunAccessibleBtn.getAttribute('aria-label')).toBe('Sunday');

    // Feb 24 is Tuesday (bit 4). Trying to toggle Tue off when it's the only selected day does nothing.
    picker['toggleWeekday'](4);
    fixture.detectChanges();
    expect(host.value().daysOfWeek).toBe(4);

    // Selecting Thursday (bit 16) makes mask 20
    picker['toggleWeekday'](16);
    fixture.detectChanges();
    expect(host.value().daysOfWeek).toBe(20);
  });

  it('updates date-anchored preset when anchorDate changes while preserving custom', () => {
    const picker = getPicker();
    picker['onPresetSelected']('weekly_on_day');
    fixture.detectChanges();
    expect(host.value().daysOfWeek).toBe(4); // Tuesday

    // Change anchor date to Wed Feb 25, 2026 -> weekly_on_day updates daysOfWeek to Wed (8)
    host.anchorDate.set(new Date(2026, 1, 25));
    fixture.detectChanges();
    expect(host.value().daysOfWeek).toBe(8);
    expect(picker['triggerLabel']()).toBe('Weekly on Wednesday');

    // Switch to weekdays preset
    picker['onPresetSelected']('weekdays');
    fixture.detectChanges();
    expect(host.value().daysOfWeek).toBe(SLIDE_WEEKDAYS_MASK);
    expect(picker['triggerLabel']()).toBe('Every weekday (Mon - Fri)');

    // Custom monthly -> another weekday reveals ordinal + day selects
    picker['onPresetSelected']('custom');
    fixture.detectChanges();
    picker['onIntervalUnitChanged'](RecurrenceIntervalUnits.Months);
    fixture.detectChanges();
    picker['onMonthlySubSelected']('custom_weekday');
    fixture.detectChanges();
    picker['onCustomOrdinalChanged'](RecurrenceMonthlyOrdinals.First);
    fixture.detectChanges();
    picker['onCustomDayTypeChanged'](RecurrenceMonthlyDayTypes.Sunday);
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-monthly-ordinal-select"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-monthly-day-select"]'),
    ).toBeTruthy();
    expect(picker['triggerLabel']()).toBe('Monthly on the 1st Sunday');
  });

  it('promotes legacy Monthly rule to Custom when editing intervalValue or intervalUnit', () => {
    // Load an existing Monthly card (with 1st Sunday while anchorDate is Tue Feb 24 -> custom)
    host.value.set({
      frequency: CardRecurrenceFrequencies.Monthly,
      intervalDays: 30,
      intervalUnit: RecurrenceIntervalUnits.Days, // un-normalized legacy unit field
      intervalValue: 1,
      daysOfWeek: 0,
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
    });
    fixture.detectChanges();

    const picker = getPicker();
    expect(picker['selectedPreset']()).toBe('custom');
    expect(picker['resolvedSchedule']().unit).toBe(RecurrenceIntervalUnits.Months);

    picker['onIntervalValueChanged'](3);
    fixture.detectChanges();
    expect(host.value().frequency).toBe(CardRecurrenceFrequencies.Custom);
    expect(host.value().intervalUnit).toBe(RecurrenceIntervalUnits.Months);
    expect(host.value().intervalValue).toBe(3);
    expect(picker['triggerLabel']()).toBe('Every 3 months on the 1st Sunday');
  });

  it('stays in Custom when host coerces null monthlyOrdinal and monthlyDayType on Weekly -> Custom transition', () => {
    host.coerceOrdinalDefaults = true;
    host.value.set({
      frequency: CardRecurrenceFrequencies.Weekly,
      intervalDays: 7,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 1,
      daysOfWeek: 4,
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
    });
    fixture.detectChanges();

    const picker = getPicker();
    expect(picker['selectedPreset']()).toBe('weekly_on_day');

    picker['onPresetSelected']('custom');
    fixture.detectChanges();

    expect(picker['selectedPreset']()).toBe('custom');
    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-custom-panel"]'),
    ).toBeTruthy();
  });
});
