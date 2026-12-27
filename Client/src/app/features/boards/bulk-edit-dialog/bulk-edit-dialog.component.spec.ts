import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { of } from 'rxjs';
import {
  BoardDetailDto,
  BoardRoles,
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
  CustomFieldTypes,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { CardService } from '../../../core/services/card/card.service';
import { DEFAULT_BOARD_FEATURES } from '../../../core/utils/board-features';
import { BulkEditDialogComponent, BulkEditDialogData } from './bulk-edit-dialog.component';

describe('BulkEditDialogComponent', () => {
  const mockCardService = {
    bulkEditCards: vi.fn(),
  };
  const mockDialogRef = {
    close: vi.fn(),
  };

  const sampleCards: CardSummaryDto[] = [
    {
      id: 'c-1',
      boardId: 'b-1',
      columnId: 'col-todo',
      swimlaneId: null,
      cardNumber: 1,
      cardKey: 'SLD-1',
      title: 'Card One',
      position: 'V',
      priority: CardPriorities.High,
      startDate: null,
      dueDate: '2026-12-20T12:00:00Z',
      completedAt: null,
      storyPoints: 3,
      coverColor: null,
      coverAttachmentId: null,
      isArchived: false,
      archivedAt: null,
      labelIds: ['lbl-1'],
      assignees: [{ userId: 'u-1', username: 'alice' }],
      checklistItemCount: 0,
      completedChecklistItemCount: 0,
      commentCount: 0,
      attachmentCount: 0,
      linkCount: 0,
      isBlocked: false,
      activeBlockerCount: 0,
      createdAt: '2026-12-01T12:00:00Z',
      modifiedAt: '2026-12-01T12:00:00Z',
      customFieldValues: [
        {
          customFieldId: 'cf-1',
          textValue: 'Prod',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
      totalTrackedSeconds: 0,
      recurrenceFrequency: CardRecurrenceFrequencies.None,
    },
    {
      id: 'c-2',
      boardId: 'b-1',
      columnId: 'col-todo',
      swimlaneId: null,
      cardNumber: 2,
      cardKey: 'SLD-2',
      title: 'Card Two',
      position: 'W',
      priority: CardPriorities.High,
      startDate: null,
      dueDate: '2026-12-25T12:00:00Z',
      completedAt: null,
      storyPoints: 8,
      coverColor: null,
      coverAttachmentId: null,
      isArchived: false,
      archivedAt: null,
      labelIds: ['lbl-1', 'lbl-2'],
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
      customFieldValues: [
        {
          customFieldId: 'cf-1',
          textValue: 'Dev',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
      totalTrackedSeconds: 0,
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
    },
  ];

  const sampleBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Main Board',
    description: null,
    keyPrefix: 'SLD',
    icon: 'dashboard',
    accentColor: '#2563eb',
    backgroundType: 0,
    backgroundValue: null,
    defaultCardDensity: 1,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '',
    modifiedAt: '',
    featureSettings: { ...DEFAULT_BOARD_FEATURES, recurrence: true },
    columns: [
      {
        id: 'col-todo',
        boardId: 'b-1',
        title: 'To Do',
        position: 'V',
        color: '#2563eb',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'col-done',
        boardId: 'b-1',
        title: 'Done',
        position: 'W',
        color: '#16a34a',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Done,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    swimlanes: [],
    labels: [
      { id: 'lbl-1', boardId: 'b-1', name: 'Backend', color: '#2563eb', position: 0 },
      { id: 'lbl-2', boardId: 'b-1', name: 'Urgent', color: '#dc2626', position: 1 },
    ],
    members: [
      {
        userId: 'u-1',
        username: 'alice',
        role: BoardRoles.Owner,
        isFavorite: false,
        folderId: null,
      },
    ],
    cards: sampleCards,
    customFields: [
      {
        id: 'cf-1',
        boardId: 'b-1',
        name: 'Env',
        fieldType: CustomFieldTypes.Dropdown,
        options: ['Dev', 'Prod'],
        showOnCardFace: false,
        position: 'V',
        createdAt: '',
        modifiedAt: '',
      },
    ],
    savedViews: [],
    workItemTypes: [],
    projectBoards: [],
  };

  async function setup() {
    mockCardService.bulkEditCards.mockReset();
    mockDialogRef.close.mockReset();

    await TestBed.configureTestingModule({
      imports: [BulkEditDialogComponent],
      providers: [
        provideAnimationsAsync(),
        { provide: CardService, useValue: mockCardService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: { board: sampleBoard, cards: sampleCards } as BulkEditDialogData,
        },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(BulkEditDialogComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    return { fixture, component };
  }

  it('pre-populates matching fields and marks differing fields as Mixed', async () => {
    const { fixture, component } = await setup();

    // Matching: Status, Priority
    expect(component['columnAnalysis'].isMixed).toBe(false);
    expect(component['priorityAnalysis'].isMixed).toBe(false);
    expect(component['priorityValue']()).toBe(CardPriorities.High);
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-priority"]'),
    ).toBeNull();

    // Mixed: Due Date, Story Points, Label 'Urgent', Assignee 'alice', Recurrence, Env custom field
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-due-date"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-story-points"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-label-Urgent"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-assignee-alice"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-recurrence"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-field-mixed-cf-Env"]'),
    ).toBeTruthy();
    expect(component['changedFieldCount']()).toBe(0);
  });

  it('submits only explicitly modified fields across status, priority, labels, and custom fields', async () => {
    const { component } = await setup();
    mockCardService.bulkEditCards.mockReturnValue(
      of({ affectedCount: 2, affectedCardIds: ['c-1', 'c-2'] }),
    );

    component['onColumnChange']('col-done');
    component['onPriorityChange'](CardPriorities.Urgent);
    component['cycleLabelState']('lbl-2'); // mixed -> all (add to all)
    component['updateCustomFieldDropdown']('cf-1', 'Prod');
    component['onRecurrenceFrequencyChange'](CardRecurrenceFrequencies.Weekly);

    expect(component['changedFieldCount']()).toBe(5);

    component['submit']();

    expect(mockCardService.bulkEditCards).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        cardIds: ['c-1', 'c-2'],
        updateColumn: true,
        targetColumnId: 'col-done',
        updatePriority: true,
        priority: CardPriorities.Urgent,
        addLabelIds: ['lbl-2'],
        updateRecurrence: true,
        recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
        recurrenceRequeueImmediately: true,
        customFieldUpdates: [{ customFieldId: 'cf-1', textValue: 'Prod' }],
      }),
    );
    const callArg = mockCardService.bulkEditCards.mock.calls[0][1];
    expect(callArg.updateDueDate).toBeUndefined();
    expect(callArg.updateStoryPoints).toBeUndefined();
    expect(mockDialogRef.close).toHaveBeenCalledWith({ affectedCount: 2 });
  });

  it('submits monthly ordinal weekday recurrence fields on bulk edit', async () => {
    const { component } = await setup();
    mockCardService.bulkEditCards.mockReturnValue(
      of({ affectedCount: 2, affectedCardIds: ['c-1', 'c-2'] }),
    );

    component['onRecurrenceFrequencyChange'](CardRecurrenceFrequencies.Monthly);
    component['onRecurrenceMonthlyPatternChange'](RecurrenceMonthlyPatterns.OrdinalWeekday);
    component['onRecurrenceMonthlyOrdinalChange'](RecurrenceMonthlyOrdinals.First);
    component['onRecurrenceMonthlyDayTypeChange'](RecurrenceMonthlyDayTypes.Sunday);
    component['submit']();

    expect(mockCardService.bulkEditCards).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        updateRecurrence: true,
        recurrenceFrequency: CardRecurrenceFrequencies.Monthly,
        recurrenceDayOfMonth: null,
        recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        recurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinals.First,
        recurrenceMonthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      }),
    );
  });

  it('submits Google Calendar Every weekday and Custom biweekly rules via recurrence picker', async () => {
    const { component } = await setup();
    mockCardService.bulkEditCards.mockReturnValue(
      of({ affectedCount: 2, affectedCardIds: ['c-1', 'c-2'] }),
    );

    component['onRecurrencePickerChange']({
      frequency: CardRecurrenceFrequencies.Custom,
      intervalDays: 14,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeek: 20, // Tue + Thu
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: null,
      monthlyDayType: null,
    });
    expect(component['recurrencePreviewLabel']()).toBe('Every 2 weeks on Tue, Thu');

    component['submit']();
    expect(mockCardService.bulkEditCards).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        updateRecurrence: true,
        recurrenceFrequency: CardRecurrenceFrequencies.Custom,
        recurrenceIntervalUnit: RecurrenceIntervalUnits.Weeks,
        recurrenceIntervalValue: 2,
        recurrenceDaysOfWeek: 20,
      }),
    );
  });
});
