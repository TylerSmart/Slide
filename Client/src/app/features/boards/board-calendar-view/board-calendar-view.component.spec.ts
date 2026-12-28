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

  it('computes multi-day drag delta from the dragged day cell and emits clear dates on unscheduled drop', () => {
    const emitted: {
      card: CardSummaryDto;
      startDate: string | null;
      dueDate: string | null;
    }[] = [];
    fixture.componentInstance.rescheduleCard.subscribe((e) => emitted.push(e));

    const multiDayCard: CardSummaryDto = {
      ...scheduledCard,
      id: 'card-multi',
      cardKey: 'CAL-9',
      startDate: '2026-12-10T12:00:00.000Z',
      dueDate: '2026-12-15T12:00:00.000Z',
    };

    // Dragging the start day cell (Dec 10) one day forward to Dec 11 shifts +1 day, NOT backward to Dec 6
    fixture.componentInstance['onDropOnDay']({
      item: { data: multiDayCard },
      previousContainer: { data: '2026-12-10' },
      container: { data: '2026-12-11' },
    } as never);

    expect(emitted.length).toBe(1);
    expect(emitted[0].startDate).toBe('2026-12-11T12:00:00.000Z');
    expect(emitted[0].dueDate).toBe('2026-12-16T12:00:00.000Z');

    // Dropping a scheduled card onto Unscheduled emits null dates
    fixture.componentInstance['onDropToUnscheduled']({
      item: { data: multiDayCard },
      previousContainer: { data: '2026-12-10' },
      container: { data: '' },
    } as never);

    expect(emitted.length).toBe(2);
    expect(emitted[1].startDate).toBeNull();
    expect(emitted[1].dueDate).toBeNull();
  });

  it('renders continuous multi-day week-row span bars across week boundaries and supports span drag', () => {
    const crossWeekCard: CardSummaryDto = {
      ...scheduledCard,
      id: 'card-span',
      cardNumber: 20,
      cardKey: 'CAL-20',
      title: 'Cross Week Sprint',
      startDate: '2026-12-10T12:00:00.000Z', // Thursday Dec 10 (week 2)
      dueDate: '2026-12-15T12:00:00.000Z', // Tuesday Dec 15 (week 3)
    };
    fixture.componentRef.setInput('dateIso', '2026-12-10');
    fixture.componentRef.setInput('cards', [crossWeekCard]);
    fixture.detectChanges();

    const spanBars = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="calendar-card-CAL-20"]'),
    ) as HTMLElement[];
    expect(spanBars.length).toBe(2);
    expect(spanBars[0].classList.contains('is-span-start')).toBe(true);
    expect(spanBars[0].classList.contains('is-span-end')).toBe(false);
    expect(spanBars[1].classList.contains('is-span-start')).toBe(false);
    expect(spanBars[1].classList.contains('is-span-end')).toBe(true);

    const emitted: {
      card: CardSummaryDto;
      startDate: string | null;
      dueDate: string | null;
    }[] = [];
    fixture.componentInstance.rescheduleCard.subscribe((e) => emitted.push(e));
    fixture.componentInstance['onDropOnDay']({
      item: { data: { card: crossWeekCard, originIso: '2026-12-13' } },
      previousContainer: { data: 'span-row' },
      container: { data: '2026-12-14' },
    } as never);
    expect(emitted[0].startDate).toBe('2026-12-11T12:00:00.000Z');
    expect(emitted[0].dueDate).toBe('2026-12-16T12:00:00.000Z');
  });

  it('emits createCardForDate from hover add button and persists collapsed Unscheduled panel', () => {
    localStorage.removeItem('slide.calendar.unscheduledCollapsed');
    const createdDates: string[] = [];
    fixture.componentInstance.createCardForDate.subscribe((d) => createdDates.push(d));

    const firstAddBtn = fixture.nativeElement.querySelector(
      '[data-testid="calendar-day-add-btn"]',
    ) as HTMLButtonElement;
    expect(firstAddBtn).toBeTruthy();
    firstAddBtn.click();
    expect(createdDates.length).toBe(1);

    const unscheduledToggle = fixture.nativeElement.querySelector(
      '[data-testid="calendar-toggle-unscheduled"]',
    ) as HTMLButtonElement;
    expect(fixture.nativeElement.querySelector('.unscheduled-strip')).toBeTruthy();
    unscheduledToggle.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.unscheduled-strip')).toBeNull();
    expect(localStorage.getItem('slide.calendar.unscheduledCollapsed')).toBe('1');
    unscheduledToggle.click();
    fixture.detectChanges();
    expect(localStorage.getItem('slide.calendar.unscheduledCollapsed')).toBe('0');
  });
});
