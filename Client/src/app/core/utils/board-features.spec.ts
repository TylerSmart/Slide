import {
  BoardFeatureSettingsDto,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  RecurrenceIntervalUnits,
} from '../models/board.models';
import {
  CARD_RECURRENCE_MODE_OPTIONS,
  DEFAULT_BOARD_FEATURES,
  DEFAULT_INITIAL_COLUMN_CARD_LIMIT,
  DEFAULT_RESOLUTION_OPTIONS,
  MINIMAL_CHORES_FEATURES,
  SIMPLE_TASKS_FEATURES,
  calculateNextRecurrenceDate,
  formatRecurrenceCadence,
  formatRecurrenceDateShort,
  formatRecurrencePreviewDetails,
  formatRequeueCountdown,
  isDuplicateResolution,
  resolutionTone,
  resolveBoardFeatures,
  resolveDoneCardRetentionDays,
  resolveInitialColumnCardLimit,
  resolveResolutionOptions,
} from './board-features';

describe('board-features utilities', () => {
  it('resolveBoardFeatures returns defaults when featureSettings is missing or partial', () => {
    expect(resolveBoardFeatures(null)).toEqual(DEFAULT_BOARD_FEATURES);
    expect(resolveBoardFeatures({ featureSettings: undefined })).toEqual(DEFAULT_BOARD_FEATURES);

    const partial = resolveBoardFeatures({
      featureSettings: {
        priority: false,
        recurrence: true,
      } as BoardFeatureSettingsDto,
    });
    expect(partial.priority).toBe(false);
    expect(partial.recurrence).toBe(true);
    expect(partial.storyPoints).toBe(true);
    expect(partial.treeView).toBe(true);
  });

  it('provides expected presets for chores and simple tasks', () => {
    expect(DEFAULT_BOARD_FEATURES.promptForResolutionOnDone).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.recurrence).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.dates).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.activity).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.labels).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.assignees).toBe(true);
    expect(MINIMAL_CHORES_FEATURES.promptForResolutionOnDone).toBe(false);
    expect(MINIMAL_CHORES_FEATURES.priority).toBe(false);
    expect(MINIMAL_CHORES_FEATURES.workItemTypes).toBe(false);
    expect(MINIMAL_CHORES_FEATURES.treeView).toBe(false);

    expect(SIMPLE_TASKS_FEATURES.priority).toBe(true);
    expect(SIMPLE_TASKS_FEATURES.recurrence).toBe(true);
    expect(SIMPLE_TASKS_FEATURES.storyPoints).toBe(false);
    expect(SIMPLE_TASKS_FEATURES.calendarView).toBe(true);
    expect(SIMPLE_TASKS_FEATURES.analyticsView).toBe(false);
  });

  it('formatRecurrenceCadence formats standard and custom intervals cleanly', () => {
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.None)).toBe('');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Daily)).toBe('Daily');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Weekly)).toBe('Weekly');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Biweekly)).toBe('Every 2 weeks');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Monthly)).toBe('Monthly');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.CustomDays, 1)).toBe('Daily');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.CustomDays, 5)).toBe('Every 5 days');
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Custom, 7, 1, 2, 4, null)).toBe(
      'Every 2 weeks on Tue',
    );
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Monthly, 30, 2, 1, 0, 15)).toBe(
      'Monthly on day 15',
    );
    expect(formatRecurrenceCadence(CardRecurrenceFrequencies.Yearly, 365, 3, 1, 0, null)).toBe(
      'Yearly',
    );
  });

  it('formatRequeueCountdown handles due now, hours, days, and invalid dates', () => {
    const nowMs = Date.parse('2026-12-18T12:00:00Z');
    expect(formatRequeueCountdown(null, nowMs)).toBe('');
    expect(formatRequeueCountdown('not-a-date', nowMs)).toBe('');
    expect(formatRequeueCountdown('2026-12-18T11:30:00Z', nowMs)).toBe('due now');
    expect(formatRequeueCountdown('2026-12-18T17:00:00Z', nowMs)).toBe('in 5h');
    expect(formatRequeueCountdown('2026-12-25T12:00:00Z', nowMs)).toBe('in 7d');

    expect(
      CARD_RECURRENCE_MODE_OPTIONS.some(
        (m) => m.value === CardRecurrenceModes.ImmediateOnCompletion,
      ),
    ).toBe(true);
  });

  it('resolveResolutionOptions, isDuplicateResolution, and resolutionTone behave cleanly', () => {
    expect(resolveResolutionOptions(null)).toEqual(DEFAULT_RESOLUTION_OPTIONS);
    expect(
      resolveResolutionOptions({
        featureSettings: {
          ...DEFAULT_BOARD_FEATURES,
          resolutionOptions: [' Fixed ', 'fixed', 'Duplicate'],
        },
      }),
    ).toEqual(['Fixed', 'Duplicate']);

    expect(isDuplicateResolution('Duplicate')).toBe(true);
    expect(isDuplicateResolution('Completed')).toBe(false);
    expect(resolutionTone('Completed')).toBe('done');
    expect(resolutionTone("Won't Do")).toBe('warn');
    expect(resolutionTone('Cannot Reproduce')).toBe('warn');
    expect(resolutionTone('Duplicate')).toBe('muted');
  });

  it('resolveInitialColumnCardLimit normalizes null, zero, negative, and upper-clamped values', () => {
    expect(resolveInitialColumnCardLimit(null)).toBe(DEFAULT_INITIAL_COLUMN_CARD_LIMIT);
    expect(
      resolveInitialColumnCardLimit({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, initialColumnCardLimit: null },
      }),
    ).toBe(15);
    expect(
      resolveInitialColumnCardLimit({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, initialColumnCardLimit: 0 },
      }),
    ).toBe(0);
    expect(
      resolveInitialColumnCardLimit({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, initialColumnCardLimit: -2 },
      }),
    ).toBe(0);
    expect(
      resolveInitialColumnCardLimit({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, initialColumnCardLimit: 999 },
      }),
    ).toBe(500);
    expect(
      resolveInitialColumnCardLimit({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, initialColumnCardLimit: 5 },
      }),
    ).toBe(5);
  });

  it('resolveBoardFeatures normalizes defaultCardSortField and defaultCardSortDirection', () => {
    const manual = resolveBoardFeatures({
      featureSettings: {
        ...DEFAULT_BOARD_FEATURES,
        defaultCardSortField: 'manual',
        defaultCardSortDirection: 'desc',
      },
    });
    expect(manual.defaultCardSortField).toBeNull();
    expect(manual.defaultCardSortDirection).toBeNull();

    const due = resolveBoardFeatures({
      featureSettings: {
        ...DEFAULT_BOARD_FEATURES,
        defaultCardSortField: 'dueDate',
        defaultCardSortDirection: null,
      },
    });
    expect(due.defaultCardSortField).toBe('dueDate');
    expect(due.defaultCardSortDirection).toBe('asc');
  });

  it('calculateNextRecurrenceDate mirrors backend parity, future anchors, clamping, and blank fallback', () => {
    expect(
      calculateNextRecurrenceDate({
        frequency: CardRecurrenceFrequencies.None,
        dueDate: new Date(2026, 11, 29),
      }),
    ).toBeNull();

    // Biweekly on Tue (bit 4): early, on-time, and late completions preserve Tuesday parity
    const biweeklyTueEarly = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Custom,
      unit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeekMask: 4,
      dueDate: new Date(2026, 11, 22),
      referenceDate: new Date(2026, 11, 21),
    });
    expect(biweeklyTueEarly).toEqual(new Date(2027, 0, 5));

    const biweeklyTueLate = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Custom,
      unit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeekMask: 4,
      dueDate: new Date(2026, 11, 8),
      referenceDate: new Date(2026, 11, 23),
    });
    expect(biweeklyTueLate).toEqual(new Date(2027, 0, 5));

    // Non-pinned future anchor advances from the future due date
    const futureUnpinned = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Biweekly,
      daysOfWeekMask: 0,
      dueDate: new Date(2026, 11, 29),
      referenceDate: new Date(2026, 11, 18),
    });
    expect(futureUnpinned).toEqual(new Date(2027, 0, 12));

    // Non-pinned late completion stays relative to referenceDate
    const lateUnpinned = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Custom,
      unit: RecurrenceIntervalUnits.Days,
      intervalValue: 10,
      dueDate: new Date(2026, 11, 1),
      referenceDate: new Date(2026, 11, 15),
    });
    expect(lateUnpinned).toEqual(new Date(2026, 11, 25));

    // Monthly day 31 clamps to Feb 28 in non-leap year 2027
    const monthlyClamped = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Monthly,
      dayOfMonth: 31,
      dueDate: new Date(2027, 0, 31),
      referenceDate: new Date(2027, 0, 31),
    });
    expect(monthlyClamped).toEqual(new Date(2027, 1, 28));

    // Yearly leap day Feb 29 clamps to Feb 28 in 2025
    const yearlyClamped = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Yearly,
      dayOfMonth: 29,
      dueDate: new Date(2024, 1, 29),
      referenceDate: new Date(2024, 1, 29),
    });
    expect(yearlyClamped).toEqual(new Date(2025, 1, 28));

    // Blank dueDate falls back to referenceDate (or upcoming dayOfMonth in same month)
    const blankMonthly = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Monthly,
      dayOfMonth: 25,
      dueDate: null,
      referenceDate: new Date(2026, 11, 18),
    });
    expect(blankMonthly).toEqual(new Date(2026, 11, 25));

    const blankWeekly = calculateNextRecurrenceDate({
      frequency: CardRecurrenceFrequencies.Weekly,
      dueDate: null,
      referenceDate: new Date(2026, 11, 18),
    });
    expect(blankWeekly).toEqual(new Date(2026, 11, 25));
  });

  it('formatRecurrencePreviewDetails formats first occurrence and next due/requeue labels', () => {
    const first = new Date(2026, 11, 29);
    const next = new Date(2027, 0, 12);

    const immediateWithDue = formatRecurrencePreviewDetails({
      frequency: CardRecurrenceFrequencies.Custom,
      unit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeekMask: 4,
      dueDate: first,
      referenceDate: new Date(2026, 11, 18),
      mode: CardRecurrenceModes.ImmediateOnCompletion,
    });
    expect(immediateWithDue).toBe(
      `First occurrence ${formatRecurrenceDateShort(first)} · Next due ${formatRecurrenceDateShort(next)}`,
    );

    const fixedWithDue = formatRecurrencePreviewDetails({
      frequency: CardRecurrenceFrequencies.Custom,
      unit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeekMask: 4,
      dueDate: first,
      referenceDate: new Date(2026, 11, 18),
      mode: CardRecurrenceModes.FixedSchedule,
    });
    expect(fixedWithDue).toBe(
      `First occurrence ${formatRecurrenceDateShort(first)} · Next requeue ${formatRecurrenceDateShort(next)}`,
    );

    const immediateBlank = formatRecurrencePreviewDetails({
      frequency: CardRecurrenceFrequencies.Weekly,
      dueDate: null,
      referenceDate: new Date(2026, 11, 18),
      mode: CardRecurrenceModes.ImmediateOnCompletion,
    });
    expect(immediateBlank).toContain(
      `Next due ${formatRecurrenceDateShort(new Date(2026, 11, 25))} if completed today`,
    );
    expect(immediateBlank).toContain('set Due date above');

    const fixedBlank = formatRecurrencePreviewDetails({
      frequency: CardRecurrenceFrequencies.Weekly,
      dueDate: null,
      referenceDate: new Date(2026, 11, 18),
      mode: CardRecurrenceModes.FixedSchedule,
    });
    expect(fixedBlank).toContain(
      `Next requeue ${formatRecurrenceDateShort(new Date(2026, 11, 25))}`,
    );
    expect(fixedBlank).toContain('set Due date above');
  });

  it('resolveDoneCardRetentionDays normalizes null, zero, negative, and upper-clamped values', () => {
    expect(resolveDoneCardRetentionDays(null)).toBe(0);
    expect(
      resolveDoneCardRetentionDays({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: null },
      }),
    ).toBe(0);
    expect(
      resolveDoneCardRetentionDays({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: -3 },
      }),
    ).toBe(0);
    expect(
      resolveDoneCardRetentionDays({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: 0 },
      }),
    ).toBe(0);
    expect(
      resolveDoneCardRetentionDays({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: 14 },
      }),
    ).toBe(14);
    expect(
      resolveDoneCardRetentionDays({
        featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: 9999 },
      }),
    ).toBe(3650);
  });
});
