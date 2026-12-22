import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { BoardCalendarViewComponent } from './board-calendar-view.component';

describe('BoardCalendarViewComponent', () => {
  let fixture: ComponentFixture<BoardCalendarViewComponent>;

  const now = new Date();
  const localTodayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Calendar Board',
    description: null,
    keyPrefix: 'CAL',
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
    members: [],
    columns: [
      {
        id: 'c-1',
        boardId: 'b-1',
        title: 'To Do',
        position: 'V',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'c-done',
        boardId: 'b-1',
        title: 'Done',
        position: 'W',
        color: null,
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
    labels: [],
    cards: [],
    customFields: [],
    savedViews: [],
  };

  const scheduledCard: CardSummaryDto = {
    id: 'card-1',
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'CAL-1',
    title: 'Launch Day',
    position: 'V',
    priority: CardPriorities.High,
    startDate: null,
    dueDate: `${localTodayIso}T12:00:00.000Z`,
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
    createdAt: '',
    modifiedAt: '',
    customFieldValues: [],
    totalTrackedSeconds: 0,
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardCalendarViewComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardCalendarViewComponent);
    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('cards', [scheduledCard]);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();
  });

  it('plots scheduled cards and toggles month/week granularity', () => {
    expect(fixture.nativeElement.textContent).toContain('CAL-1');
    expect(fixture.nativeElement.querySelectorAll('.calendar-day-cell').length).toBe(42);

    const now = new Date();
    const localTodayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const todayCellMonth = fixture.nativeElement.querySelector(
      `[data-testid="calendar-day-${localTodayIso}"]`,
    ) as HTMLElement;
    expect(todayCellMonth).toBeTruthy();
    expect(todayCellMonth.classList.contains('is-today')).toBe(true);
    expect(
      todayCellMonth.querySelector('[data-testid="calendar-today-badge"]')?.textContent?.trim(),
    ).toBe('Today');

    const weekBtn = fixture.nativeElement.querySelector(
      '[data-testid="calendar-mode-week"]',
    ) as HTMLButtonElement;
    weekBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('.calendar-day-cell').length).toBe(7);
    const todayCellWeek = fixture.nativeElement.querySelector(
      `[data-testid="calendar-day-${localTodayIso}"]`,
    ) as HTMLElement;
    expect(todayCellWeek.classList.contains('is-today')).toBe(true);
    expect(
      todayCellWeek.querySelector('[data-testid="calendar-today-badge"]')?.textContent?.trim(),
    ).toBe('Today');
  });

  it('hides completed cards by default, shows and styles them when toggled, and sorts them after open cards', () => {
    const doneScheduledCard: CardSummaryDto = {
      ...scheduledCard,
      id: 'card-done-1',
      columnId: 'c-done',
      cardNumber: 2,
      cardKey: 'CAL-2',
      title: 'Finished Prep',
      priority: CardPriorities.Urgent,
      dueDate: `${localTodayIso}T12:00:00.000Z`,
      completedAt: `${localTodayIso}T10:00:00.000Z`,
      resolution: 'Done',
    };
    const doneOverdueDateCard: CardSummaryDto = {
      ...scheduledCard,
      id: 'card-done-2',
      columnId: 'c-done',
      cardNumber: 3,
      cardKey: 'CAL-3',
      title: 'Past Due Done',
      priority: CardPriorities.Medium,
      dueDate: '2020-01-15T12:00:00.000Z',
      completedAt: '2020-01-14T12:00:00.000Z',
    };
    const doneUnscheduledCard: CardSummaryDto = {
      ...scheduledCard,
      id: 'card-done-3',
      columnId: 'c-done',
      cardNumber: 4,
      cardKey: 'CAL-4',
      title: 'Unscheduled Done',
      priority: CardPriorities.Low,
      dueDate: null,
      startDate: null,
      completedAt: `${localTodayIso}T11:00:00.000Z`,
    };

    fixture.componentRef.setInput('cards', [
      doneScheduledCard,
      scheduledCard,
      doneOverdueDateCard,
      doneUnscheduledCard,
    ]);
    fixture.detectChanges();

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="calendar-toggle-completed"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(toggleBtn.getAttribute('aria-pressed')).toBe('false');
    expect(toggleBtn.classList.contains('active-completed')).toBe(false);
    expect(toggleBtn.textContent).toContain('Show completed (3)');

    // Completed cards are hidden by default (scheduled & unscheduled)
    expect(fixture.nativeElement.querySelector('[data-testid="calendar-card-CAL-1"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="calendar-card-CAL-2"]')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="unscheduled-card-CAL-4"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="unscheduled-empty-state"]')?.textContent,
    ).toContain('1 completed hidden');

    // Toggle to show completed cards
    toggleBtn.click();
    fixture.detectChanges();

    expect(toggleBtn.getAttribute('aria-pressed')).toBe('true');
    expect(toggleBtn.classList.contains('active-completed')).toBe(true);

    const todayCell = fixture.nativeElement.querySelector(
      `[data-testid="calendar-day-${localTodayIso}"]`,
    ) as HTMLElement;
    const todayChipIds = Array.from(todayCell.querySelectorAll('.calendar-card-chip')).map((el) =>
      el.getAttribute('data-testid'),
    );
    // Open card CAL-1 comes before Urgent completed card CAL-2 on the same day
    expect(todayChipIds).toEqual(['calendar-card-CAL-1', 'calendar-card-CAL-2']);

    const doneChip = todayCell.querySelector('[data-testid="calendar-card-CAL-2"]') as HTMLElement;
    expect(doneChip.classList.contains('is-completed')).toBe(true);
    expect(doneChip.classList.contains('is-overdue')).toBe(false);
    expect(doneChip.querySelector('[data-testid="calendar-card-completed-icon"]')).toBeTruthy();

    // Even a completed card whose dueDate is in the past is styled completed and NOT overdue
    expect(fixture.componentInstance['isOverdue'](doneOverdueDateCard)).toBe(false);
    expect(fixture.componentInstance['isCompleted'](doneOverdueDateCard)).toBe(true);

    // Unscheduled completed card is visible and styled completed
    const unscheduledDoneChip = fixture.nativeElement.querySelector(
      '[data-testid="unscheduled-card-CAL-4"]',
    ) as HTMLElement;
    expect(unscheduledDoneChip).toBeTruthy();
    expect(unscheduledDoneChip.classList.contains('is-completed')).toBe(true);
    expect(
      unscheduledDoneChip.querySelector('[data-testid="calendar-card-completed-icon"]'),
    ).toBeTruthy();

    // Toggle off hides completed cards again
    toggleBtn.click();
    fixture.detectChanges();

    expect(toggleBtn.getAttribute('aria-pressed')).toBe('false');
    expect(fixture.nativeElement.querySelector('[data-testid="calendar-card-CAL-2"]')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="unscheduled-card-CAL-4"]'),
    ).toBeNull();
  });
});
