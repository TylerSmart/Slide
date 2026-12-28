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
import { BoardTimelineViewComponent } from './board-timeline-view.component';

describe('BoardTimelineViewComponent', () => {
  let fixture: ComponentFixture<BoardTimelineViewComponent>;
  let component: BoardTimelineViewComponent;

  const baseCard = (overrides: Partial<CardSummaryDto>): CardSummaryDto => ({
    id: 'c-1',
    boardId: 'b-1',
    columnId: 'col-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'TL-1',
    title: 'Sample item',
    position: 'a0',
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
    createdAt: '2026-12-01T00:00:00Z',
    modifiedAt: '2026-12-01T00:00:00Z',
    customFieldValues: [],
    totalTrackedSeconds: 0,
    ...overrides,
  });

  const now = new Date();
  const isoDay = (offsetDays: number): string => {
    const d = new Date(
      Date.UTC(now.getFullYear(), now.getMonth(), now.getDate() + offsetDays, 12, 0, 0),
    );
    return d.toISOString();
  };

  const epic = baseCard({
    id: 'epic-1',
    cardNumber: 1,
    cardKey: 'TL-1',
    title: 'Release Epic',
    position: 'a0',
    childCardCount: 2,
    completedChildCardCount: 1,
  });

  const blocker = baseCard({
    id: 'blocker-1',
    cardNumber: 2,
    cardKey: 'TL-2',
    title: 'Backend API',
    position: 'a1',
    parentCardId: 'epic-1',
    startDate: isoDay(1),
    dueDate: isoDay(6),
  });

  const dependent = baseCard({
    id: 'dep-1',
    cardNumber: 3,
    cardKey: 'TL-3',
    title: 'Frontend UI',
    position: 'a2',
    parentCardId: 'epic-1',
    startDate: isoDay(3),
    dueDate: isoDay(8),
  });

  const unscheduled = baseCard({
    id: 'unsched-1',
    cardNumber: 4,
    cardKey: 'TL-4',
    title: 'Backlog spike',
    position: 'a3',
  });

  const board: BoardDetailDto = {
    id: 'b-1',
    title: 'Timeline Board',
    description: null,
    keyPrefix: 'TL',
    icon: 'view_timeline',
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
        id: 'col-1',
        boardId: 'b-1',
        title: 'In Progress',
        position: 'a0',
        color: '#2563eb',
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
    cards: [epic, blocker, dependent, unscheduled],
    customFields: [],
    savedViews: [],
    dependencyEdges: [{ linkId: 'edge-1', sourceCardId: 'blocker-1', targetCardId: 'dep-1' }],
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardTimelineViewComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardTimelineViewComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('board', board);
    fixture.componentRef.setInput('cards', board.cards);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();
  });

  it('renders Epic rollup span, SVG dependency conflict edge, Today line, zoom toggle, and unscheduled schedule button', () => {
    expect(fixture.nativeElement.querySelector('[data-testid="timeline-view"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="timeline-today-line"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="timeline-bar-TL-1"].is-rollup'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="timeline-conflict-count"]')?.textContent,
    ).toContain('1 schedule conflict');
    expect(
      fixture.nativeElement.querySelector('[data-testid="timeline-conflict-edge"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="timeline-unscheduled-tray"]')?.textContent,
    ).toContain('TL-4');

    const dateChangeSpy = vi.fn();
    component.cardDatesChanged.subscribe(dateChangeSpy);

    const scheduleBtn = fixture.nativeElement.querySelector(
      '[data-testid="timeline-schedule-today-btn"]',
    ) as HTMLButtonElement;
    scheduleBtn.click();
    expect(dateChangeSpy).toHaveBeenCalledWith(
      expect.objectContaining({
        card: expect.objectContaining({ cardKey: 'TL-4' }),
      }),
    );

    component['setZoom']('week');
    fixture.detectChanges();
    expect(component['dayWidthPx']()).toBe(44);
  });

  it('supports pointer bar resize emitting updated dates', () => {
    const dateChangeSpy = vi.fn();
    component.cardDatesChanged.subscribe(dateChangeSpy);

    const blockerRow = component['scheduledRows']().find((r) => r.card.cardKey === 'TL-2')!;
    component['onBarPointerDown'](
      { button: 0, clientX: 100, stopPropagation: vi.fn() } as unknown as PointerEvent,
      blockerRow,
      'resize-end',
    );
    component['onWindowPointerMove']({ clientX: 148 } as PointerEvent);
    component['onWindowPointerUp']({ clientX: 148 } as PointerEvent);

    expect(dateChangeSpy).toHaveBeenCalledTimes(1);
    const emitted = dateChangeSpy.mock.calls[0][0];
    expect(emitted.card.cardKey).toBe('TL-2');
    expect(emitted.dueDate).not.toBe(blocker.dueDate);
  });
});
