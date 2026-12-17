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

  const todayIso = new Date().toISOString().slice(0, 10);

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
    dueDate: `${todayIso}T12:00:00.000Z`,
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

    const weekBtn = fixture.nativeElement.querySelector(
      '[data-testid="calendar-mode-week"]',
    ) as HTMLButtonElement;
    weekBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('.calendar-day-cell').length).toBe(7);
  });
});
