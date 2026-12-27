import {
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  CustomFieldTypes,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import {
  analyzeCustomField,
  analyzeDateField,
  analyzeRecurrenceField,
  analyzeScalarField,
  analyzeTriStateCollection,
} from './bulk-edit-state';

function makeCard(overrides: Partial<CardSummaryDto> = {}): CardSummaryDto {
  return {
    id: overrides.id ?? 'c-1',
    boardId: 'b-1',
    columnId: 'col-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'SLD-1',
    title: 'Sample',
    position: 'V',
    priority: CardPriorities.Medium,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: null,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    labelIds: [],
    assignees: [],
    checklistItemCount: 0,
    completedChecklistItemCount: 0,
    commentCount: 0,
    attachmentCount: 0,
    linkCount: 0,
    isBlocked: false,
    activeBlockerCount: 0,
    createdAt: '2026-12-01T12:00:00Z',
    modifiedAt: '2026-12-01T12:00:00Z',
    customFieldValues: [],
    totalTrackedSeconds: 0,
    ...overrides,
  };
}

describe('bulk-edit-state utilities', () => {
  it('detects common vs mixed scalar fields', () => {
    const c1 = makeCard({ id: '1', priority: CardPriorities.High, storyPoints: 3 });
    const c2 = makeCard({ id: '2', priority: CardPriorities.High, storyPoints: 5 });

    expect(analyzeScalarField([c1, c2], (c) => c.priority)).toEqual({
      isMixed: false,
      commonValue: CardPriorities.High,
    });
    expect(analyzeScalarField([c1, c2], (c) => c.storyPoints)).toEqual({
      isMixed: true,
      commonValue: null,
    });
  });

  it('detects common vs mixed dates by UTC day', () => {
    const c1 = makeCard({ id: '1', dueDate: '2026-12-25T12:00:00Z' });
    const c2 = makeCard({ id: '2', dueDate: '2026-12-25T08:00:00Z' });
    const c3 = makeCard({ id: '3', dueDate: '2026-12-27T12:00:00Z' });

    const same = analyzeDateField([c1, c2], (c) => c.dueDate);
    expect(same.isMixed).toBe(false);
    expect(same.commonDate).toEqual(new Date(2026, 11, 25));

    const mixed = analyzeDateField([c1, c3], (c) => c.dueDate);
    expect(mixed.isMixed).toBe(true);
    expect(mixed.commonDate).toBeNull();
  });

  it('computes tri-state collections for labels and assignees', () => {
    const c1 = makeCard({ id: '1', labelIds: ['l1', 'l2'] });
    const c2 = makeCard({ id: '2', labelIds: ['l1'] });

    const res = analyzeTriStateCollection([c1, c2], ['l1', 'l2', 'l3'], (c) => c.labelIds);
    expect(res.get('l1')).toEqual({ id: 'l1', initial: 'all', selectedCount: 2, totalCount: 2 });
    expect(res.get('l2')).toEqual({ id: 'l2', initial: 'mixed', selectedCount: 1, totalCount: 2 });
    expect(res.get('l3')).toEqual({ id: 'l3', initial: 'none', selectedCount: 0, totalCount: 2 });
  });

  it('detects common vs mixed recurrence settings', () => {
    const c1 = makeCard({
      id: '1',
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
      recurrenceRequeueImmediately: true,
    });
    const c2 = makeCard({
      id: '2',
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
      recurrenceRequeueImmediately: true,
    });
    const c3 = makeCard({
      id: '3',
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceMode: CardRecurrenceModes.AfterCompletion,
      recurrenceRequeueImmediately: true,
    });

    expect(analyzeRecurrenceField([c1, c2]).isMixed).toBe(false);
    expect(analyzeRecurrenceField([c1, c2]).common?.frequency).toBe(
      CardRecurrenceFrequencies.Weekly,
    );
    expect(analyzeRecurrenceField([c1, c3]).isMixed).toBe(true);

    const m1 = makeCard({
      id: 'm1',
      recurrenceFrequency: CardRecurrenceFrequencies.Monthly,
      recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      recurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      recurrenceMonthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
    });
    const m2 = makeCard({
      id: 'm2',
      recurrenceFrequency: CardRecurrenceFrequencies.Monthly,
      recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      recurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      recurrenceMonthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
    });
    const m3 = makeCard({
      id: 'm3',
      recurrenceFrequency: CardRecurrenceFrequencies.Monthly,
      recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.LastDayOfMonth,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
    });
    expect(analyzeRecurrenceField([m1, m2]).isMixed).toBe(false);
    expect(analyzeRecurrenceField([m1, m2]).common?.monthlyPattern).toBe(
      RecurrenceMonthlyPatterns.OrdinalWeekday,
    );
    expect(analyzeRecurrenceField([m1, m3]).isMixed).toBe(true);
  });

  it('detects common vs mixed custom field values', () => {
    const dropdownField = {
      id: 'cf-env',
      boardId: 'b-1',
      name: 'Env',
      fieldType: CustomFieldTypes.Dropdown,
      options: ['Dev', 'Prod'],
      showOnCardFace: false,
      position: 'V',
      createdAt: '',
      modifiedAt: '',
    };
    const c1 = makeCard({
      id: '1',
      customFieldValues: [
        {
          customFieldId: 'cf-env',
          textValue: 'Prod',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
    });
    const c2 = makeCard({
      id: '2',
      customFieldValues: [
        {
          customFieldId: 'cf-env',
          textValue: 'Prod',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
    });
    const c3 = makeCard({
      id: '3',
      customFieldValues: [
        {
          customFieldId: 'cf-env',
          textValue: 'Dev',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
    });

    expect(analyzeCustomField([c1, c2], dropdownField)).toMatchObject({
      isMixed: false,
      commonText: 'Prod',
    });
    expect(analyzeCustomField([c1, c3], dropdownField)).toMatchObject({
      isMixed: true,
      commonText: '',
    });
  });
});
