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
import { BoardListViewComponent } from './board-list-view.component';

describe('BoardListViewComponent', () => {
  let fixture: ComponentFixture<BoardListViewComponent>;

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Roadmap',
    description: null,
    keyPrefix: 'RD',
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
        position: '7',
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
        id: 'c-2',
        boardId: 'b-1',
        title: 'Done',
        position: 'V',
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

  const mockCard: CardSummaryDto = {
    id: 'card-1',
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'RD-1',
    title: 'List Item Task',
    position: 'V',
    priority: CardPriorities.Medium,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: 5,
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
    totalTrackedSeconds: 125,
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardListViewComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardListViewComponent);
    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('cards', [mockCard]);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();
  });

  it('renders rows and emits inline priority changes', () => {
    expect(fixture.nativeElement.textContent).toContain('RD-1');
    expect(fixture.nativeElement.textContent).toContain('2m 05s');

    const spy = vi.fn();
    fixture.componentInstance.inlineUpdateCard.subscribe(spy);

    const prioSelect = fixture.nativeElement.querySelector(
      '[data-testid="list-priority-select"]',
    ) as HTMLElement;
    prioSelect.click();
    fixture.detectChanges();

    const urgentOpt = Array.from(document.querySelectorAll('mat-option')).find((opt) =>
      opt.textContent?.includes('Urgent'),
    ) as HTMLElement;
    urgentOpt.click();
    fixture.detectChanges();

    expect(spy).toHaveBeenCalledWith({
      card: mockCard,
      patch: { priority: CardPriorities.Urgent },
    });
  });
});
