import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
} from '../../../core/models/board.models';
import { CardDetailDto } from '../../../core/models/card.models';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import {
  DEFAULT_BOARD_FEATURES,
  MINIMAL_CHORES_FEATURES,
  formatRecurrenceDateShort,
} from '../../../core/utils/board-features';
import { CreateCardDialogComponent, CreateCardDialogData } from './create-card-dialog.component';

describe('CreateCardDialogComponent', () => {
  const mockDialogRef = { close: vi.fn() };
  const mockSnackBar = { open: vi.fn() };
  const mockCardService = { createCard: vi.fn() };
  const mockCollaborationService = { uploadAttachment: vi.fn() };

  const baseBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Core Platform',
    description: null,
    keyPrefix: 'CORE',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '',
    modifiedAt: '',
    members: [
      {
        userId: 'u-1',
        username: 'maya.chen',
        role: BoardRoles.Owner,
        isFavorite: false,
        folderId: null,
      },
    ],
    columns: [
      {
        id: 'col-backlog',
        boardId: 'b-1',
        title: 'Backlog',
        position: '5',
        color: '#64748b',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Backlog,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'col-todo',
        boardId: 'b-1',
        title: 'To Do',
        position: '7',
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
        position: 'V',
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
      { id: 'lbl-1', boardId: 'b-1', name: 'Backend', color: '#2563eb' },
      { id: 'lbl-2', boardId: 'b-1', name: 'Security', color: '#dc2626' },
    ],
    cards: [],
    customFields: [],
    savedViews: [],
    featureSettings: DEFAULT_BOARD_FEATURES,
    workItemTypes: [
      {
        id: 'wit-story',
        boardId: 'b-1',
        name: 'Story',
        icon: 'bookmark',
        color: '#16a34a',
        description: null,
        hierarchyLevel: 0,
        isDefault: true,
        position: '7',
        allowedStatusIds: [],
      },
      {
        id: 'wit-incident',
        boardId: 'b-1',
        name: 'Incident',
        icon: 'crisis_alert',
        color: '#dc2626',
        description: null,
        hierarchyLevel: 0,
        isDefault: false,
        position: 'V',
        allowedStatusIds: ['col-todo', 'col-done'],
      },
    ],
  };

  const sampleCreatedCard = (num: number, title: string): CardDetailDto => ({
    id: `card-${num}`,
    boardId: 'b-1',
    columnId: 'col-todo',
    swimlaneId: null,
    cardNumber: num,
    cardKey: `CORE-${num}`,
    title,
    descriptionMarkdown: null,
    position: 'V',
    priority: CardPriorities.High,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: 5,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    labelIds: ['lbl-1'],
    assignees: [],
    isBlocked: false,
    activeBlockerCount: 0,
    createdAt: '',
    modifiedAt: '',
    columnEnteredAt: '',
    customFieldValues: [],
    totalTrackedSeconds: 0,
    checklists: [],
    comments: [],
    activities: [],
    attachments: [],
    links: [],
    timeEntries: [],
  });

  async function setup(data: CreateCardDialogData): Promise<{
    fixture: ComponentFixture<CreateCardDialogComponent>;
    component: CreateCardDialogComponent;
  }> {
    mockDialogRef.close.mockClear();
    mockSnackBar.open.mockClear();
    mockCardService.createCard.mockReset();
    mockCollaborationService.uploadAttachment.mockReset();

    await TestBed.configureTestingModule({
      imports: [CreateCardDialogComponent],
      providers: [
        { provide: CardService, useValue: mockCardService },
        { provide: CardCollaborationService, useValue: mockCollaborationService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MatSnackBar, useValue: mockSnackBar },
        { provide: MAT_DIALOG_DATA, useValue: data },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(CreateCardDialogComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    return { fixture, component };
  }

  it('excludes Done columns, respects work item type allowed statuses, and submits complete payload', async () => {
    const { fixture, component } = await setup({
      board: baseBoard,
      initialColumnId: 'col-backlog',
    });

    // Done column must never appear in availableColumns
    const colTitles = component['availableColumns']().map((c) => c.title);
    expect(colTitles).toEqual(['Backlog', 'To Do']);

    // Switching to Incident restricts to col-todo (still excluding col-done) and updates columnId
    component['onWorkItemTypeChange']('wit-incident');
    expect(component['availableColumns']().map((c) => c.title)).toEqual(['To Do']);
    expect(component['form'].controls.columnId.value).toBe('col-todo');

    const created = sampleCreatedCard(12, 'Fix incident failover');
    mockCardService.createCard.mockReturnValue(of(created));

    component['form'].patchValue({
      title: 'Fix incident failover',
      descriptionMarkdown: 'Investigate failover timeout',
      priority: CardPriorities.High,
      storyPoints: 5,
      labelIds: ['lbl-1'],
      assigneeIds: ['u-1'],
      startDate: new Date(2026, 11, 18),
      dueDate: new Date(2026, 11, 20),
    });
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="create-card-submit-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        columnId: 'col-todo',
        workItemTypeId: 'wit-incident',
        title: 'Fix incident failover',
        descriptionMarkdown: 'Investigate failover timeout',
        priority: CardPriorities.High,
        storyPoints: 5,
        labelIds: ['lbl-1'],
        assigneeIds: ['u-1'],
        startDate: '2026-12-18T12:00:00.000Z',
        dueDate: '2026-12-20T12:00:00.000Z',
      }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith({ createdCards: [created] });
  });

  it('hides disabled software fields on minimal chores boards and supports recurrence & labels', async () => {
    const choresBoard: BoardDetailDto = {
      ...baseBoard,
      featureSettings: MINIMAL_CHORES_FEATURES,
      labels: [{ id: 'lbl-bath', boardId: 'b-1', name: 'Master Bathroom', color: '#0ea5e9' }],
      workItemTypes: [
        {
          id: 'wit-chore',
          boardId: 'b-1',
          name: 'Chore',
          icon: 'cleaning_services',
          color: '#0d9488',
          description: null,
          hierarchyLevel: 0,
          isDefault: true,
          position: '7',
          allowedStatusIds: [],
        },
      ],
    };

    const { fixture, component } = await setup({
      board: choresBoard,
      initialColumnId: 'col-done', // Trying to pass Done should fall back to first non-Done column!
    });

    expect(component['dialogTitle']).toBe('Create Chore');
    expect(component['form'].controls.columnId.value).toBe('col-backlog');
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-priority-select"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-story-points-input"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-start-date-input"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-due-date-input"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-labels-select"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-recurrence-select"]'),
    ).toBeTruthy();

    const created = sampleCreatedCard(1, 'Scrub shower');
    mockCardService.createCard.mockReturnValue(of(created));
    component['form'].patchValue({
      title: 'Scrub shower',
      labelIds: ['lbl-bath'],
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceMode: CardRecurrenceModes.AfterCompletion,
    });
    component['submit']();

    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        columnId: 'col-backlog',
        title: 'Scrub shower',
        labelIds: ['lbl-bath'],
        recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
        recurrenceMode: CardRecurrenceModes.AfterCompletion,
      }),
    );
  });

  it('supports Create another batch entry and returns all created cards on close', async () => {
    const { component } = await setup({
      board: baseBoard,
      initialColumnId: 'col-todo',
    });

    const first = sampleCreatedCard(1, 'First chore');
    const second = sampleCreatedCard(2, 'Second chore');
    mockCardService.createCard.mockReturnValueOnce(of(first)).mockReturnValueOnce(of(second));

    component['createAnother'].set(true);
    component['form'].patchValue({ title: 'First chore', descriptionMarkdown: 'Details 1' });
    component['submit']();

    expect(mockDialogRef.close).not.toHaveBeenCalled();
    expect(component['createdCount']()).toBe(1);
    expect(component['form'].controls.title.value).toBe('');
    expect(mockSnackBar.open).toHaveBeenCalledWith('Created CORE-1', 'Close', expect.any(Object));

    component['createAnother'].set(false);
    component['form'].patchValue({ title: 'Second chore' });
    component['submit']();

    expect(mockDialogRef.close).toHaveBeenCalledWith({ createdCards: [first, second] });
  });

  it('defaults repeat mode to AfterCompletion with immediate toggle ON and submits custom biweekly Tuesday schedule', async () => {
    const choresBoard: BoardDetailDto = {
      ...baseBoard,
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const { fixture, component } = await setup({
      board: choresBoard,
      initialColumnId: 'col-todo',
    });

    expect(component['form'].controls.recurrenceMode.value).toBe(
      CardRecurrenceModes.AfterCompletion,
    );
    expect(component['form'].controls.recurrenceRequeueImmediately.value).toBe(true);

    mockCardService.createCard.mockReturnValue(of(sampleCreatedCard(9, 'Recycling curb')));
    component['form'].patchValue({
      title: 'Recycling curb',
      recurrenceFrequency: CardRecurrenceFrequencies.Custom,
      recurrenceIntervalUnit: RecurrenceIntervalUnits.Weeks,
      recurrenceIntervalValue: 2,
    });
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector(
        '[data-testid="create-card-recurrence-immediate-toggle"]',
      ),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-due-date-hint"]')?.textContent,
    ).toContain('Next occurrence calculates from when this card is completed.');

    component['form'].patchValue({
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
    });
    fixture.detectChanges();

    const tuesdayBtn = fixture.nativeElement.querySelector(
      '[data-testid="recurrence-weekday-2"]',
    ) as HTMLButtonElement;
    expect(tuesdayBtn).toBeTruthy();
    tuesdayBtn.click();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-due-date-hint"]')?.textContent,
    ).toContain('Set to anchor the first fixed schedule date.');

    component['form'].patchValue({
      dueDate: new Date(2026, 11, 29),
    });
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-due-date-hint"]')?.textContent,
    ).toContain('Anchors the fixed schedule.');
    const previewText = fixture.nativeElement.querySelector(
      '[data-testid="create-card-recurrence-preview"]',
    )?.textContent;
    expect(previewText).toContain('Every 2 weeks on Tue');
    expect(previewText).toContain(formatRecurrenceDateShort(new Date(2026, 11, 29)));
    expect(previewText).toContain(formatRecurrenceDateShort(new Date(2027, 0, 12)));

    component['submit']();
    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        title: 'Recycling curb',
        dueDate: '2026-12-29T12:00:00.000Z',
        recurrenceFrequency: CardRecurrenceFrequencies.Custom,
        recurrenceIntervalUnit: RecurrenceIntervalUnits.Weeks,
        recurrenceIntervalValue: 2,
        recurrenceDaysOfWeek: 4,
        recurrenceMode: CardRecurrenceModes.FixedSchedule,
        recurrenceRequeueImmediately: true,
      }),
    );
  });

  it('previews and submits Monthly OrdinalWeekday (1st Sunday) schedule cleanly', async () => {
    const choresBoard: BoardDetailDto = {
      ...baseBoard,
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const { fixture, component } = await setup({
      board: choresBoard,
      initialColumnId: 'col-todo',
    });

    mockCardService.createCard.mockReturnValue(of(sampleCreatedCard(10, 'HVAC Filter')));
    component['form'].patchValue({
      title: 'HVAC Filter',
      dueDate: new Date(2027, 0, 12), // Tuesday -> choosing 1st Sunday opens Custom -> another weekday
      recurrenceFrequency: CardRecurrenceFrequencies.Custom,
      recurrenceIntervalUnit: RecurrenceIntervalUnits.Months,
      recurrenceIntervalValue: 1,
      recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      recurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      recurrenceMonthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
      recurrenceRequeueImmediately: true,
    });
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-day-of-month-input"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-monthly-ordinal-select"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="recurrence-monthly-day-select"]'),
    ).toBeTruthy();
    const preview = fixture.nativeElement.querySelector(
      '[data-testid="create-card-recurrence-preview"]',
    )?.textContent;
    expect(preview).toContain('Monthly on the 1st Sunday');
    expect(preview).toContain(formatRecurrenceDateShort(new Date(2027, 1, 7)));

    component['submit']();
    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        title: 'HVAC Filter',
        recurrenceFrequency: CardRecurrenceFrequencies.Custom,
        recurrenceIntervalUnit: RecurrenceIntervalUnits.Months,
        recurrenceDayOfMonth: null,
        recurrenceMonthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        recurrenceMonthlyOrdinal: RecurrenceMonthlyOrdinals.First,
        recurrenceMonthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      }),
    );
  });

  it('supports Google Calendar presets (Weekly on weekday, Monthly fourth/last, Every weekday)', async () => {
    const choresBoard: BoardDetailDto = {
      ...baseBoard,
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const { fixture, component } = await setup({
      board: choresBoard,
      initialColumnId: 'col-todo',
    });

    mockCardService.createCard.mockReturnValue(of(sampleCreatedCard(11, 'Standup')));
    component['form'].patchValue({
      title: 'Standup',
      dueDate: new Date(2026, 1, 24), // Tue Feb 24, 2026 (4th & last Tuesday)
    });
    fixture.detectChanges();

    // Select Every weekday (Mon - Fri) via recurrence-picker
    component['onRecurrenceChange']({
      frequency: CardRecurrenceFrequencies.Weekly,
      intervalDays: 7,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 1,
      daysOfWeek: 62,
      dayOfMonth: null,
      monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
      monthlyOrdinal: null,
      monthlyDayType: null,
    });
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="create-card-recurrence-preview"]')
        ?.textContent,
    ).toContain('Every weekday (Mon - Fri)');

    component['submit']();
    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        title: 'Standup',
        recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
        recurrenceDaysOfWeek: 62,
      }),
    );
  });

  it('queues pasted image files and uploads them right after card creation', async () => {
    const { fixture, component } = await setup({
      board: baseBoard,
      initialColumnId: 'col-todo',
    });

    const pastedImg = new File([new Uint8Array([1, 2])], 'mockup.png', { type: 'image/png' });
    component['onDescriptionImagePaste'](pastedImg);
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelectorAll('[data-testid="queued-attachment-chip"]').length,
    ).toBe(1);

    const created = sampleCreatedCard(25, 'Card with pasted image');
    mockCardService.createCard.mockReturnValue(of(created));
    mockCollaborationService.uploadAttachment.mockReturnValue(of({ id: 'att-99' }));

    component['form'].patchValue({ title: 'Card with pasted image' });
    component['submit']();

    expect(mockCollaborationService.uploadAttachment).toHaveBeenCalledWith(
      'b-1',
      'card-25',
      pastedImg,
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith({ createdCards: [created] });
  });
});
