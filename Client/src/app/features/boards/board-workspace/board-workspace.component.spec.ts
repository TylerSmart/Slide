import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, EMPTY, Subject, of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardEventEnvelope,
  BoardPresenceUserDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
} from '../../../core/models/board.models';
import { AnalyticsService } from '../../../core/services/analytics/analytics.service';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardService } from '../../../core/services/board/board.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { SavedViewService } from '../../../core/services/saved-view/saved-view.service';
import { TemplateService } from '../../../core/services/template/template.service';
import {
  DEFAULT_BOARD_FEATURES,
  MINIMAL_CHORES_FEATURES,
} from '../../../core/utils/board-features';
import { BoardWorkspaceComponent } from './board-workspace.component';

describe('BoardWorkspaceComponent', () => {
  let fixture: ComponentFixture<BoardWorkspaceComponent>;
  let component: BoardWorkspaceComponent;
  const paramMap$ = new BehaviorSubject(convertToParamMap({ boardId: 'b-1' }));
  const queryParamMap$ = new BehaviorSubject(convertToParamMap({}));

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Slide Roadmap',
    description: null,
    keyPrefix: 'SLD',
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
        color: '#2563eb',
        icon: null,
        wipLimit: 2,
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
    labels: [],
    cards: [
      {
        id: 'card-1',
        boardId: 'b-1',
        columnId: 'c-1',
        swimlaneId: null,
        cardNumber: 1,
        cardKey: 'SLD-1',
        title: 'Ship Phase 1',
        position: 'V',
        priority: CardPriorities.High,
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
        isBlocked: true,
        activeBlockerCount: 1,
        createdAt: new Date(Date.now() - 6 * 86_400_000).toISOString(),
        modifiedAt: '',
        columnEnteredAt: new Date(Date.now() - 5 * 86_400_000).toISOString(),
        customFieldValues: [],
        totalTrackedSeconds: 0,
        workItemTypeId: 'wit-story',
        workItemTypeName: 'Story',
        workItemTypeIcon: 'bookmark',
        workItemTypeColor: '#16a34a',
        workItemTypeHierarchyLevel: 0,
        parentCardId: 'epic-1',
        parentCardKey: 'SLD-9',
        parentCardTitle: 'Core Platform',
        parentCardColor: '#9333ea',
      },
    ],
    customFields: [],
    savedViews: [],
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
        position: 'V',
        allowedStatusIds: [],
      },
      {
        id: 'wit-bug',
        boardId: 'b-1',
        name: 'Bug',
        icon: 'bug_report',
        color: '#dc2626',
        description: null,
        hierarchyLevel: 0,
        isDefault: false,
        position: 'W',
        allowedStatusIds: ['c-2'],
      },
    ],
    projectBoards: [
      {
        id: 'pb-main',
        boardId: 'b-1',
        name: 'Main Board',
        description: null,
        icon: 'view_kanban',
        isDefault: true,
        position: 'V',
        filteredWorkItemTypeIds: [],
        columns: [
          {
            id: 'pbc-1',
            projectBoardId: 'pb-main',
            title: 'To Do',
            position: '7',
            wipLimit: 2,
            enforceWipLimit: false,
            isCollapsed: false,
            mappedStatusIds: ['c-1'],
          },
          {
            id: 'pbc-2',
            projectBoardId: 'pb-main',
            title: 'Done',
            position: 'V',
            wipLimit: null,
            enforceWipLimit: false,
            isCollapsed: false,
            mappedStatusIds: ['c-2'],
          },
        ],
      },
      {
        id: 'pb-bugs',
        boardId: 'b-1',
        name: 'Bug Triage',
        description: null,
        icon: 'bug_report',
        isDefault: false,
        position: 'W',
        filteredWorkItemTypeIds: ['wit-bug'],
        columns: [
          {
            id: 'pbc-3',
            projectBoardId: 'pb-bugs',
            title: 'Resolved Bugs',
            position: 'V',
            wipLimit: null,
            enforceWipLimit: false,
            isCollapsed: false,
            mappedStatusIds: ['c-2'],
          },
        ],
      },
    ],
  };

  const mockBoardService = {
    getBoard: vi.fn().mockReturnValue(of(mockBoard)),
    updateColumn: vi.fn(),
  };
  const mockCardService = {
    createCard: vi.fn(),
    moveCard: vi.fn(),
    getCard: vi.fn(),
    updateCard: vi.fn(),
    requeueCard: vi.fn(),
    getCardByKey: vi.fn(),
    listArchivedCards: vi.fn().mockReturnValue(of([])),
    listColumnCardsPage: vi.fn(),
    applyBoardSortOrder: vi.fn(),
  };
  const mockDialog = { open: vi.fn() };
  const mockSnackBar = { open: vi.fn().mockReturnValue({ onAction: () => EMPTY }) };
  const mockRealtimeService = {
    presence: signal<readonly BoardPresenceUserDto[]>([
      { userId: 'u-1', username: 'alice', connectionCount: 1 },
    ]),
    events$: new Subject<BoardEventEnvelope>(),
    connectBoard: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
  };
  const mockAnalyticsService = {
    getBoardAnalytics: vi.fn().mockReturnValue(
      of({
        boardId: 'b-1',
        windowDays: 30,
        activeCardCount: 1,
        activeStoryPoints: 0,
        completedInWindowCount: 0,
        completedInWindowPoints: 0,
        blockedCardCount: 1,
        overdueCardCount: 0,
        averageCycleTimeHours: null,
        medianCycleTimeHours: null,
        averageLeadTimeHours: null,
        medianLeadTimeHours: null,
        columnDistribution: [],
        weeklyThroughput: [],
        cumulativeFlow: [],
      }),
    ),
  };
  const mockCollaborationService = {
    getThumbnailObjectUrl: vi.fn().mockReturnValue(of('blob:thumb')),
    clearCache: vi.fn(),
  };

  beforeEach(async () => {
    localStorage.removeItem('slide.board.showBacklog.b-1');
    localStorage.removeItem('slide.board.sort.b-1');
    paramMap$.next(convertToParamMap({ boardId: 'b-1' }));
    queryParamMap$.next(convertToParamMap({}));
    mockBoardService.getBoard.mockClear();
    mockBoardService.getBoard.mockReturnValue(of(mockBoard));
    mockCardService.listColumnCardsPage.mockClear();
    mockCardService.applyBoardSortOrder.mockClear();
    mockCardService.moveCard.mockClear();
    mockCardService.createCard.mockClear();
    mockCardService.getCard.mockClear();
    mockCardService.updateCard.mockClear();
    mockCardService.requeueCard.mockClear();
    mockRealtimeService.connectBoard.mockClear();
    mockDialog.open.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardWorkspaceComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: paramMap$.asObservable(),
            queryParamMap: queryParamMap$.asObservable(),
            get snapshot() {
              return {
                paramMap: paramMap$.value,
                queryParamMap: queryParamMap$.value,
              };
            },
          },
        },
        { provide: BoardService, useValue: mockBoardService },
        { provide: CardService, useValue: mockCardService },
        {
          provide: SavedViewService,
          useValue: { createView: vi.fn(), deleteView: vi.fn() },
        },
        {
          provide: TemplateService,
          useValue: { saveBoardAsTemplate: vi.fn() },
        },
        { provide: BoardRealtimeService, useValue: mockRealtimeService },
        { provide: AnalyticsService, useValue: mockAnalyticsService },
        { provide: CardCollaborationService, useValue: mockCollaborationService },
        { provide: MatDialog, useValue: mockDialog },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardWorkspaceComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders project sidebar, epic lozenge, type icon, presence avatars, and blocked badge', () => {
    expect(component).toBeTruthy();
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1', false, true, null);
    expect(mockRealtimeService.connectBoard).toHaveBeenCalledWith('b-1');
    expect(fixture.nativeElement.querySelector('[data-testid="project-sidebar"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="presence-avatars"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-blocked-badge"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="card-epic-lozenge"]')?.textContent,
    ).toContain('SLD-9');
    expect(fixture.nativeElement.querySelector('[data-testid="card-type-icon"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="card-column-age-chip"]')?.textContent,
    ).toContain('5d');
    expect(fixture.nativeElement.textContent).toContain('Slide Roadmap');
    expect(fixture.nativeElement.textContent).toContain('Ship Phase 1');
  });

  it('creates card via inline quick-add composer with default work item type', () => {
    mockCardService.createCard.mockReturnValue(of({ id: 'card-2', cardKey: 'SLD-2' }));

    const trigger = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-trigger"]',
    ) as HTMLButtonElement;
    trigger.click();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-input"]',
    ) as HTMLInputElement;
    input.value = 'Write E2E';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="quick-add-submit-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({ columnId: 'c-1', title: 'Write E2E', workItemTypeId: 'wit-story' }),
    );
  });

  it('switches to specialized Bug Triage sub-board with mapped columns and opens dialogs from sidebar', () => {
    const navItems = fixture.nativeElement.querySelectorAll(
      '[data-testid="sub-board-nav-item"]',
    ) as NodeListOf<HTMLButtonElement>;
    expect(navItems.length).toBe(2);

    navItems[1].click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('Bug Triage');
    expect(fixture.nativeElement.textContent).toContain('Resolved Bugs');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="kanban-card"]').length).toBe(0);

    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });
    (
      fixture.nativeElement.querySelector(
        '[data-testid="manage-work-types-btn"]',
      ) as HTMLButtonElement
    ).click();
    expect(mockDialog.open).toHaveBeenCalledTimes(1);

    (
      fixture.nativeElement.querySelector(
        '[data-testid="view-mode-analytics"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('app-board-analytics-view')).toBeTruthy();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="board-portability-btn"]',
      ) as HTMLButtonElement
    ).click();
    expect(mockDialog.open).toHaveBeenCalledTimes(2);
  });

  it('toggles mobile filter drawer, counts active filters, and opens quick-add in active mobile column', () => {
    const filterBar = fixture.nativeElement.querySelector('.jira-filter-bar') as HTMLElement;
    expect(filterBar.classList.contains('mobile-filters-open')).toBe(false);

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="mobile-filter-toggle-btn"]',
    ) as HTMLButtonElement;
    toggleBtn.click();
    fixture.detectChanges();
    expect(filterBar.classList.contains('mobile-filters-open')).toBe(true);

    const typePill = fixture.nativeElement.querySelector(
      '[data-testid="type-filter-pill"]',
    ) as HTMLElement;
    (typePill.querySelector('button') ?? typePill).click();
    fixture.detectChanges();
    expect(toggleBtn.querySelector('.mobile-filter-count')?.textContent?.trim()).toBe('1');

    (
      fixture.nativeElement.querySelector(
        '[data-testid="mobile-filter-close-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(filterBar.classList.contains('mobile-filters-open')).toBe(false);
    expect(
      fixture.nativeElement.querySelector('[data-testid="mobile-active-filters-strip"]'),
    ).toBeTruthy();

    const mobileTabs = fixture.nativeElement.querySelectorAll(
      'button.mobile-column-tab',
    ) as NodeListOf<HTMLButtonElement>;
    mobileTabs[1].click();
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="header-create-card-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const cols = fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]');
    expect(cols[1].querySelector('[data-testid="quick-add-input"]')).toBeTruthy();
  });

  it('hydrates view, sub-board, sort, and filters from queryParamMap and syncs non-default state to URL', () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    queryParamMap$.next(
      convertToParamMap({
        view: 'list',
        sort: 'priority',
        dir: 'desc',
        board: 'pb-bugs',
        q: 'Ship',
        type: 'wit-story',
      }),
    );
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('app-board-list-view')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('Bug Triage');

    const filterInput = fixture.nativeElement.querySelector(
      '[data-testid="card-filter-input"]',
    ) as HTMLInputElement;
    expect(filterInput.value).toBe('Ship');

    navSpy.mockClear();
    (
      fixture.nativeElement.querySelector(
        '[data-testid="view-mode-analytics"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        replaceUrl: false,
        queryParams: expect.objectContaining({
          view: 'analytics',
          board: 'pb-bugs',
          q: 'Ship',
          type: 'wit-story',
        }),
      }),
    );
  });

  it('places cdkDrag cards directly inside cdkDropList zones, moves across columns without loading flash, and closes card without reloading board', () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const moreBtn = fixture.nativeElement.querySelector(
      '[data-testid="board-more-menu-btn"]',
    ) as HTMLButtonElement;
    expect(moreBtn).toBeTruthy();
    expect(moreBtn.classList.contains('compact-icon-btn')).toBe(false);

    const cardEl = fixture.nativeElement.querySelector(
      '[data-testid="kanban-card"]',
    ) as HTMLElement;
    expect(cardEl.parentElement?.classList.contains('card-drop-zone')).toBe(true);
    expect(cardEl.querySelector('a.card-title-link')?.getAttribute('draggable')).toBe('false');

    component['board'].set({
      ...mockBoard,
      featureSettings: { ...DEFAULT_BOARD_FEATURES, promptForResolutionOnDone: false },
    });
    mockCardService.moveCard.mockReturnValue(of(mockBoard.cards[0]));
    mockBoardService.getBoard.mockClear();

    component['onCardDrop']({
      previousContainer: { data: { boardColumnId: 'pbc-1', swimlaneId: null } },
      container: { data: { boardColumnId: 'pbc-2', swimlaneId: null } },
      previousIndex: 0,
      currentIndex: 0,
      item: { data: mockBoard.cards[0] },
    } as never);

    expect(component['loading']()).toBe(false);
    expect(mockCardService.moveCard).toHaveBeenCalledWith('b-1', 'card-1', {
      targetColumnId: 'c-2',
      targetSwimlaneId: null,
      beforeCardId: null,
      afterCardId: null,
    });

    mockBoardService.getBoard.mockClear();
    component['activeCard'].set({
      ...mockBoard.cards[0],
      descriptionMarkdown: null,
      checklists: [],
      comments: [],
      activities: [],
      attachments: [],
      links: [],
      timeEntries: [],
    });
    component['closeCardDrawer']();
    expect(component['activeCard']()).toBeNull();
    expect(mockBoardService.getBoard).not.toHaveBeenCalled();
    expect(navSpy).toHaveBeenCalledWith(['/boards', 'b-1'], { queryParamsHandling: 'preserve' });
  });

  it('marks kanban cards cdk-drag-disabled when user has read-only Viewer role', () => {
    const editableCard = fixture.nativeElement.querySelector(
      '[data-testid="kanban-card"]',
    ) as HTMLElement;
    expect(editableCard.classList.contains('cdk-drag')).toBe(true);
    expect(editableCard.classList.contains('cdk-drag-disabled')).toBe(false);

    component['board'].set({ ...mockBoard, role: BoardRoles.Viewer });
    fixture.detectChanges();

    const readonlyCard = fixture.nativeElement.querySelector(
      '[data-testid="kanban-card"]',
    ) as HTMLElement;
    expect(readonlyCard.classList.contains('cdk-drag-disabled')).toBe(true);
  });

  it('supports Backlog / Tree view via query param hydration, shortcut 5, tree creation, and reparenting', () => {
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);

    queryParamMap$.next(convertToParamMap({ view: 'tree' }));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('app-board-hierarchy-view')).toBeTruthy();
    expect(component['viewMode']()).toBe('tree');

    component['selectViewMode']('board');
    fixture.detectChanges();
    expect(component['viewMode']()).toBe('board');

    window.dispatchEvent(new KeyboardEvent('keydown', { key: '5' }));
    fixture.detectChanges();
    expect(component['viewMode']()).toBe('tree');

    const createdCard = { ...mockBoard.cards[0], id: 'card-new', cardKey: 'SLD-2' };
    mockCardService.createCard.mockReturnValue(of(createdCard));
    mockBoardService.getBoard.mockClear();

    component['onTreeCreateItem']({
      title: 'Child Task',
      columnId: 'c-1',
      workItemTypeId: 'wit-story',
      parentCardId: 'card-1',
    });

    expect(mockCardService.createCard).toHaveBeenCalledWith('b-1', {
      columnId: 'c-1',
      title: 'Child Task',
      workItemTypeId: 'wit-story',
      parentCardId: 'card-1',
    });
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1', false, false, null);

    mockCardService.getCard.mockReturnValue(
      of({
        ...mockBoard.cards[0],
        descriptionMarkdown: null,
        checklists: [],
        comments: [],
        activities: [],
        attachments: [],
        links: [],
        timeEntries: [],
      }),
    );
    mockCardService.updateCard.mockReturnValue(of(mockBoard.cards[0]));

    component['onTreeReparentCard']({ card: mockBoard.cards[0], parentCardId: null });
    expect(mockCardService.updateCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({ clearParentCard: true }),
    );
  });

  it('toggles project sidebar collapsed state and hides title metadata cleanly', () => {
    const shell = fixture.nativeElement.querySelector('.jira-workspace-shell') as HTMLElement;
    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-project-sidebar-btn"]',
    ) as HTMLButtonElement;

    expect(shell.classList.contains('sidebar-collapsed')).toBe(false);
    expect(fixture.nativeElement.querySelector('.sidebar-title-col')).toBeTruthy();
    expect(toggleBtn.getAttribute('aria-label')).toBe('Collapse project sidebar');

    toggleBtn.click();
    fixture.detectChanges();

    expect(shell.classList.contains('sidebar-collapsed')).toBe(true);
    expect(fixture.nativeElement.querySelector('.sidebar-title-col')).toBeNull();
    expect(toggleBtn.getAttribute('aria-label')).toBe('Expand project sidebar');

    toggleBtn.click();
    fixture.detectChanges();

    expect(shell.classList.contains('sidebar-collapsed')).toBe(false);
    expect(fixture.nativeElement.querySelector('.sidebar-title-col')).toBeTruthy();
    expect(toggleBtn.getAttribute('aria-label')).toBe('Collapse project sidebar');
  });

  it('simplifies workspace UI for minimal chores boards, enables location labels, creates recurring chore with notes & label, and displays recurrence/requeued pill', () => {
    const choresBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      labels: [
        { id: 'lbl-bath', boardId: 'b-1', name: 'Master Bathroom', color: '#0ea5e9' },
        { id: 'lbl-kitchen', boardId: 'b-1', name: 'Kitchen', color: '#f59e0b' },
      ],
      featureSettings: MINIMAL_CHORES_FEATURES,
      cards: [
        {
          ...mockBoard.cards[0],
          columnId: 'c-2',
          priority: CardPriorities.None,
          isBlocked: false,
          activeBlockerCount: 0,
          parentCardId: null,
          parentCardKey: null,
          labelIds: ['lbl-bath'],
          recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
          recurrenceIntervalDays: 7,
          recurrenceMode: CardRecurrenceModes.AfterCompletion,
          nextRequeueAt: new Date(Date.now() + 7 * 86_400_000).toISOString(),
        },
      ],
    };
    mockBoardService.getBoard.mockReturnValue(of(choresBoard));
    component['board'].set(choresBoard);
    fixture.detectChanges();

    // Hides disabled views & software fields, while keeping Labels enabled for chore rooms
    expect(fixture.nativeElement.querySelector('[data-testid="view-mode-tree"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="view-mode-calendar"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="view-mode-analytics"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="manage-work-types-btn"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="labels-btn"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-type-icon"]')).toBeNull();

    // Shows recurrence pill on card face
    const recurrenceBadge = fixture.nativeElement.querySelector(
      '[data-testid="card-recurrence-badge"]',
    ) as HTMLElement;
    expect(recurrenceBadge).toBeTruthy();
    expect(recurrenceBadge.textContent).toContain('Weekly');

    // Completed & already-requeued Done card shows "Weekly · Requeued"
    component['board'].set({
      ...choresBoard,
      cards: [
        {
          ...choresBoard.cards[0],
          nextRequeueAt: null,
          lastRequeuedAt: new Date().toISOString(),
        },
      ],
    });
    fixture.detectChanges();
    expect(
      (fixture.nativeElement.querySelector('[data-testid="card-recurrence-badge"]') as HTMLElement)
        .textContent,
    ).toContain('Weekly · Requeued');

    // Manual requeue action from board card menu announces new card key
    const requeuedCardDetail = {
      ...choresBoard.cards[0],
      id: 'card-9',
      cardNumber: 9,
      cardKey: 'SLD-9',
      columnId: 'c-1',
      nextRequeueAt: null,
      descriptionMarkdown: null,
      checklists: [],
      comments: [],
      activities: [],
      attachments: [],
      links: [],
      timeEntries: [],
    };
    mockCardService.requeueCard.mockReturnValue(of(requeuedCardDetail));
    component['requeueCardFromBoard'](choresBoard.cards[0]);
    expect(mockCardService.requeueCard).toHaveBeenCalledWith('b-1', 'card-1');
    expect(mockSnackBar.open).toHaveBeenCalledWith(
      'Requeued SLD-1 as SLD-9',
      'Close',
      expect.any(Object),
    );

    // Open quick-add -> hides work-item type dropdown, shows room Labels selector, notes & weekly cadence
    mockCardService.createCard.mockReturnValue(of({ id: 'card-chore-2', cardKey: 'SLD-2' }));
    (
      fixture.nativeElement.querySelector('[data-testid="quick-add-trigger"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="quick-add-type-select"]')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="quick-add-labels-select"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="quick-add-recurrence-select"]'),
    ).toBeTruthy();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="quick-add-toggle-desc-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-input"]',
    ) as HTMLInputElement;
    titleInput.value = 'Scrub bathroom sink';
    titleInput.dispatchEvent(new Event('input'));

    const descInput = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-desc-input"]',
    ) as HTMLTextAreaElement;
    descInput.value = 'Wipe mirror too';
    descInput.dispatchEvent(new Event('input'));

    component['quickAddLabelIds'].set(['lbl-bath']);
    component['quickAddRecurrenceFrequency'].set(CardRecurrenceFrequencies.Weekly);
    component['quickAddRecurrenceMode'].set(CardRecurrenceModes.AfterCompletion);
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="quick-add-submit-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        columnId: 'c-1',
        title: 'Scrub bathroom sink',
        descriptionMarkdown: 'Wipe mirror too',
        labelIds: ['lbl-bath'],
        recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
        recurrenceMode: CardRecurrenceModes.AfterCompletion,
      }),
    );
  });

  it('prompts resolution dialog when moving card to Done on enabled boards and displays resolution badge', () => {
    const resBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      featureSettings: {
        ...mockBoard.featureSettings!,
        priority: true,
        storyPoints: true,
        dates: true,
        coverBanner: true,
        labels: true,
        assignees: true,
        workItemTypes: true,
        hierarchy: true,
        checklists: true,
        timeTracking: true,
        attachments: true,
        links: true,
        comments: true,
        activity: true,
        columnAge: true,
        recurrence: false,
        treeView: true,
        calendarView: true,
        analyticsView: true,
        promptForResolutionOnDone: true,
        resolutionOptions: ['Completed', 'Duplicate'],
      },
      cards: [
        {
          ...mockBoard.cards[0],
          columnId: 'c-1',
          resolution: null,
        },
      ],
    };
    mockBoardService.getBoard.mockReturnValue(of(resBoard));
    component['board'].set(resBoard);
    fixture.detectChanges();

    mockCardService.moveCard.mockClear();
    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });
    component['moveCardToColumn'](resBoard.cards[0], 'c-2', 'Done');
    expect(mockDialog.open).toHaveBeenCalledTimes(1);
    expect(mockCardService.moveCard).not.toHaveBeenCalled();

    mockCardService.moveCard.mockReturnValue(
      of({ ...resBoard.cards[0], columnId: 'c-2', resolution: 'Duplicate' }),
    );
    mockDialog.open.mockReturnValue({
      afterClosed: () =>
        of({
          resolution: 'Duplicate',
          closingCommentMarkdown: 'Dup of SLD-0',
          duplicateOfCardId: null,
        }),
    });
    component['moveCardToColumn'](resBoard.cards[0], 'c-2', 'Done');
    expect(mockCardService.moveCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({
        targetColumnId: 'c-2',
        resolution: 'Duplicate',
        closingCommentMarkdown: 'Dup of SLD-0',
        duplicateOfCardId: null,
      }),
    );

    component['board'].set({
      ...resBoard,
      cards: [{ ...resBoard.cards[0], columnId: 'c-2', resolution: 'Duplicate' }],
    });
    fixture.detectChanges();
    const resBadge = fixture.nativeElement.querySelector(
      '[data-testid="card-resolution-badge"]',
    ) as HTMLElement;
    expect(resBadge).toBeTruthy();
    expect(resBadge.textContent).toContain('Duplicate');
  });

  it('renders collapsed kanban column as compact 48px rail with chevron_right icon and expands on click', () => {
    const collapsedBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      columns: [{ ...mockBoard.columns[0], isCollapsed: true }, mockBoard.columns[1]],
    };
    mockBoardService.getBoard.mockReturnValue(of(collapsedBoard));
    mockBoardService.updateColumn.mockReturnValue(
      of({ ...collapsedBoard.columns[0], isCollapsed: false }),
    );
    component['board'].set(collapsedBoard);
    fixture.detectChanges();

    const collapsedCol = fixture.nativeElement.querySelector(
      '[data-testid="kanban-column-collapsed"]',
    ) as HTMLElement;
    expect(collapsedCol).toBeTruthy();
    const styles = getComputedStyle(collapsedCol);
    expect(styles.minWidth).toBe('48px');
    expect(styles.maxWidth).toBe('48px');

    const railBtn = collapsedCol.querySelector('.collapsed-rail-btn') as HTMLButtonElement;
    const icon = railBtn.querySelector('mat-icon');
    expect(icon?.textContent?.trim()).toBe('chevron_right');

    railBtn.click();
    expect(mockBoardService.updateColumn).toHaveBeenCalledWith(
      'b-1',
      'c-1',
      expect.objectContaining({ isCollapsed: false }),
    );
  });

  it('toggles Backlog column visibility in Board view, remembers in localStorage, and syncs ?backlog=0', () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const backlogCol = {
      id: 'c-backlog',
      boardId: 'b-1',
      title: 'Backlog',
      position: '1',
      color: '#64748b',
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Backlog,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    };
    const backlogBoard: BoardDetailDto = {
      ...mockBoard,
      columns: [backlogCol, ...mockBoard.columns],
      projectBoards: [],
      columnCardCounts: { 'c-backlog': 6, 'c-1': 1, 'c-2': 0 },
    };
    mockBoardService.getBoard.mockReturnValue(of(backlogBoard));
    component['board'].set(backlogBoard);
    fixture.detectChanges();

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-backlog-col-btn"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]').length).toBe(3);

    toggleBtn.click();
    fixture.detectChanges();

    expect(component['showBacklogColumn']()).toBe(false);
    expect(localStorage.getItem('slide.board.showBacklog.b-1')).toBe('0');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]').length).toBe(2);
    expect(toggleBtn.textContent).toContain('Backlog (6)');
    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ backlog: '0' }),
      }),
    );

    toggleBtn.click();
    fixture.detectChanges();
    expect(component['showBacklogColumn']()).toBe(true);
    expect(localStorage.getItem('slide.board.showBacklog.b-1')).toBeNull();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]').length).toBe(3);
  });

  it('paginates capped columns with Load more and auto-fetches full board when switching to List view', () => {
    const pagedBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      columnCardCounts: { 'c-1': 1, 'c-2': 3 },
      cards: [
        mockBoard.cards[0],
        {
          ...mockBoard.cards[0],
          id: 'done-1',
          cardNumber: 2,
          cardKey: 'SLD-2',
          columnId: 'c-2',
          title: 'Done 1',
          position: '1',
        },
      ],
    };
    mockBoardService.getBoard.mockReturnValue(of(pagedBoard));
    component['board'].set(pagedBoard);
    component['boardCardsCapped'].set(true);
    fixture.detectChanges();

    const summary = fixture.nativeElement.querySelector(
      '[data-testid="column-loaded-summary"]',
    ) as HTMLElement;
    const loadMoreBtn = fixture.nativeElement.querySelector(
      '[data-testid="column-load-more-btn"]',
    ) as HTMLButtonElement;
    expect(summary.textContent?.trim()).toBe('Showing 1 of 3');
    expect(loadMoreBtn.textContent?.trim()).toBe('Load 2 more');

    mockCardService.listColumnCardsPage.mockReturnValue(
      of({
        cards: [
          {
            ...mockBoard.cards[0],
            id: 'done-2',
            cardNumber: 3,
            cardKey: 'SLD-3',
            columnId: 'c-2',
            title: 'Done 2',
            position: '2',
          },
          {
            ...mockBoard.cards[0],
            id: 'done-3',
            cardNumber: 4,
            cardKey: 'SLD-4',
            columnId: 'c-2',
            title: 'Done 3',
            position: '3',
          },
        ],
        totalCount: 3,
        skip: 1,
        take: 20,
        hasMore: false,
      }),
    );

    loadMoreBtn.click();
    fixture.detectChanges();

    expect(mockCardService.listColumnCardsPage).toHaveBeenCalledWith('b-1', ['c-2'], 1, 20);
    expect(
      fixture.nativeElement.querySelector('[data-testid="column-load-more-footer"]'),
    ).toBeNull();
    expect(component['board']()?.cards.filter((c) => c.columnId === 'c-2').length).toBe(3);

    // Switching to List view while boardCardsCapped is true forces uncapped getBoard load
    component['boardCardsCapped'].set(true);
    component['loadedFullBoardId'].set(null);
    mockBoardService.getBoard.mockClear();
    component['selectViewMode']('list');
    fixture.detectChanges();
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1', false, false, null);
  });

  it('sorts board cards across columns, persists sort in localStorage/URL, and reloads capped boards', () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const sortableBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      columnCardCounts: { 'c-1': 3, 'c-2': 0 },
      cards: [
        {
          ...mockBoard.cards[0],
          id: 'card-a',
          cardNumber: 1,
          cardKey: 'SLD-1',
          title: 'Unscheduled Task',
          position: '1',
          dueDate: null,
          priority: CardPriorities.Low,
          createdAt: '2026-06-01T10:00:00Z',
        },
        {
          ...mockBoard.cards[0],
          id: 'card-b',
          cardNumber: 2,
          cardKey: 'SLD-2',
          title: 'Later Task',
          position: '2',
          dueDate: '2026-06-15T12:00:00Z',
          priority: CardPriorities.High,
          createdAt: '2026-06-03T10:00:00Z',
        },
        {
          ...mockBoard.cards[0],
          id: 'card-c',
          cardNumber: 3,
          cardKey: 'SLD-3',
          title: 'Soonest Task',
          position: '3',
          dueDate: '2026-06-05T12:00:00Z',
          priority: CardPriorities.Urgent,
          createdAt: '2026-06-02T10:00:00Z',
        },
      ],
    };
    mockBoardService.getBoard.mockReturnValue(of(sortableBoard));
    component['board'].set(sortableBoard);
    component['loadedFullBoardId'].set(null);
    component['boardCardsCapped'].set(true);
    fixture.detectChanges();

    const sortBtn = fixture.nativeElement.querySelector(
      '[data-testid="board-sort-btn"]',
    ) as HTMLButtonElement;
    expect(sortBtn.textContent).toContain('Sort');

    mockBoardService.getBoard.mockClear();
    component['selectBoardSort']('dueDate');
    fixture.detectChanges();

    expect(component['boardSortField']()).toBe('dueDate');
    expect(component['boardSortDirection']()).toBe('asc');
    expect(sortBtn.textContent).toContain('Due date');
    expect(JSON.parse(localStorage.getItem('slide.board.sort.b-1') ?? '{}')).toEqual({
      field: 'dueDate',
      direction: 'asc',
    });
    expect(
      component['getBoardColumnCards'](component['visibleBoardColumns']()[0]).map((c) => c.cardKey),
    ).toEqual(['SLD-3', 'SLD-2', 'SLD-1']);
    expect(mockBoardService.getBoard).toHaveBeenCalledWith(
      'b-1',
      false,
      true,
      null,
      'dueDate',
      'asc',
    );
    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ sort: 'dueDate' }),
      }),
    );

    // Flipping direction switches to desc and omits nulls last still
    component['toggleBoardSortDirection']();
    fixture.detectChanges();
    expect(component['boardSortDirection']()).toBe('desc');
    expect(
      component['getBoardColumnCards'](component['visibleBoardColumns']()[0]).map((c) => c.cardKey),
    ).toEqual(['SLD-2', 'SLD-3', 'SLD-1']);
    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ sort: 'dueDate', dir: 'desc' }),
      }),
    );

    // Saved view round-trips sort field & direction
    component['applySavedView']({
      id: 'sv-1',
      boardId: 'b-1',
      createdByUserId: 'u-1',
      createdByUsername: 'alice',
      name: 'Recent',
      viewMode: 'board',
      filterJson: JSON.stringify({ boardSortField: 'createdAt', boardSortDirection: 'desc' }),
      isShared: false,
      createdAt: '',
      modifiedAt: '',
    });
    fixture.detectChanges();
    expect(component['boardSortField']()).toBe('createdAt');
    expect(component['boardSortDirection']()).toBe('desc');
    expect(
      component['getBoardColumnCards'](component['visibleBoardColumns']()[0]).map((c) => c.cardKey),
    ).toEqual(['SLD-2', 'SLD-3', 'SLD-1']);

    // Returning to manual clears stored sort
    component['selectBoardSort']('manual');
    fixture.detectChanges();
    expect(localStorage.getItem('slide.board.sort.b-1')).toBeNull();
    expect(
      component['getBoardColumnCards'](component['visibleBoardColumns']()[0]).map((c) => c.cardKey),
    ).toEqual(['SLD-1', 'SLD-2', 'SLD-3']);
  });

  it('guards same-column reorder when sorted and applies active sort into manual order', () => {
    component['selectBoardSort']('priority');
    fixture.detectChanges();

    const col = component['visibleBoardColumns']()[0];
    const doneCol = component['visibleBoardColumns']()[1];
    const sameColContainer = { data: { boardColumnId: col.id, swimlaneId: null } };
    const diffColContainer = { data: { boardColumnId: doneCol.id, swimlaneId: null } };

    // Same-column drag when sorted warns user instead of calling moveCard
    mockCardService.moveCard.mockClear();
    component['onCardDrop']({
      previousContainer: sameColContainer,
      container: sameColContainer,
      previousIndex: 0,
      currentIndex: 1,
      item: { data: mockBoard.cards[0] },
    } as never);
    expect(mockCardService.moveCard).not.toHaveBeenCalled();
    expect(mockSnackBar.open).toHaveBeenCalledWith(
      expect.stringContaining('Switch to Manual sort'),
      'Switch to Manual',
      expect.any(Object),
    );

    // Cross-column drag succeeds with null neighbor IDs so position doesn't corrupt manual order
    component['board'].set({
      ...mockBoard,
      featureSettings: { ...DEFAULT_BOARD_FEATURES, promptForResolutionOnDone: false },
    });
    mockCardService.moveCard.mockReturnValue(of({ ...mockBoard.cards[0], columnId: 'c-2' }));
    component['onCardDrop']({
      previousContainer: sameColContainer,
      container: diffColContainer,
      previousIndex: 0,
      currentIndex: 0,
      item: { data: mockBoard.cards[0] },
    } as never);
    expect(mockCardService.moveCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({
        targetColumnId: 'c-2',
        beforeCardId: null,
        afterCardId: null,
      }),
    );

    // Apply as manual order persists order via API and returns to manual mode
    mockDialog.open.mockReturnValue({ afterClosed: () => of(true) });
    mockCardService.applyBoardSortOrder.mockReturnValue(
      of({
        updatedCardCount: 1,
        updatedColumnCount: 1,
        sortField: 'priority',
        sortDirection: 'desc',
      }),
    );
    component['applyBoardSortAsManualOrder']();
    expect(mockCardService.applyBoardSortOrder).toHaveBeenCalledWith('b-1', {
      sortField: 'priority',
      sortDirection: 'desc',
      columnIds: null,
    });
    expect(component['boardSortField']()).toBe('manual');
    expect(localStorage.getItem('slide.board.sort.b-1')).toBeNull();
  });

  it('keeps project sidebar viewport-height and sticky beneath the top navbar', () => {
    const sidebar = fixture.nativeElement.querySelector(
      '[data-testid="project-sidebar"]',
    ) as HTMLElement;
    expect(sidebar).toBeTruthy();
    const styles = getComputedStyle(sidebar);
    expect(styles.position).toBe('sticky');
    expect(styles.alignSelf).toBe('flex-start');
  });
});
