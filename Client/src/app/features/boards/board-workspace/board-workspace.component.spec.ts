import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDatepickerInputEvent } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, EMPTY, Subject, of } from 'rxjs';
import { toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardEventEnvelope,
  BoardPresenceUserDto,
  BoardRoles,
  BulkCardActionTypes,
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
import { CreateCardDialogComponent } from '../create-card-dialog/create-card-dialog.component';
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
    bulkAction: vi.fn(),
  };
  const mockDialog = { open: vi.fn() };
  const mockSnackBar = { open: vi.fn().mockReturnValue({ onAction: () => EMPTY }) };
  const mockRealtimeService = {
    presence: signal<readonly BoardPresenceUserDto[]>([
      { userId: 'u-1', username: 'alice', connectionCount: 1 },
    ]),
    connectionState: signal<'disconnected' | 'connecting' | 'reconnecting' | 'connected'>(
      'connected',
    ),
    events$: new Subject<BoardEventEnvelope>(),
    reconnected$: new Subject<void>(),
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

  it('hides create button on Done columns and opens CreateCardDialog from non-Done columns', () => {
    const cols = fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]');
    expect(cols.length).toBe(2);
    expect(cols[0].querySelector('[data-testid="quick-add-trigger"]')).toBeTruthy();
    expect(cols[1].querySelector('[data-testid="quick-add-trigger"]')).toBeNull();

    const createdCard = {
      ...mockBoard.cards[0],
      id: 'card-2',
      cardNumber: 2,
      cardKey: 'SLD-2',
      title: 'Write E2E',
      descriptionMarkdown: null,
      checklists: [],
      comments: [],
      activities: [],
      attachments: [],
      links: [],
      timeEntries: [],
    };
    mockDialog.open.mockReturnValue({ afterClosed: () => of({ createdCards: [createdCard] }) });
    mockBoardService.getBoard.mockClear();

    const trigger = cols[0].querySelector('[data-testid="quick-add-trigger"]') as HTMLButtonElement;
    trigger.click();
    fixture.detectChanges();

    expect(mockDialog.open).toHaveBeenCalledWith(
      CreateCardDialogComponent,
      expect.objectContaining({
        data: expect.objectContaining({
          board: mockBoard,
          initialColumnId: 'c-1',
        }),
      }),
    );
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1', false, false, null);
    expect(mockSnackBar.open).toHaveBeenCalledWith('Created SLD-2', 'Close', expect.any(Object));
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

  it('toggles mobile filter drawer, counts active filters, and opens CreateCardDialog in non-Done column from header button', () => {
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
    expect(toggleBtn.querySelector('.mat-badge-content')?.textContent?.trim()).toBe('1');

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

    // Selecting Done tab on mobile still falls back to non-Done c-1 when creating
    const mobileTabs = fixture.nativeElement.querySelectorAll(
      'button.mobile-column-tab',
    ) as NodeListOf<HTMLButtonElement>;
    mobileTabs[1].click();
    fixture.detectChanges();

    mockDialog.open.mockClear();
    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });
    (
      fixture.nativeElement.querySelector(
        '[data-testid="header-create-card-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(mockDialog.open).toHaveBeenCalledWith(
      CreateCardDialogComponent,
      expect.objectContaining({
        data: expect.objectContaining({
          initialColumnId: 'c-1',
        }),
      }),
    );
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
    expect(fixture.nativeElement.querySelector('[data-testid="view-mode-timeline"]')).toBeNull();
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

    // Clicking To Do's "+ Create" opens CreateCardDialog with the chores board
    const cols = fixture.nativeElement.querySelectorAll('[data-testid="kanban-column"]');
    expect(cols[1].querySelector('[data-testid="quick-add-trigger"]')).toBeNull();
    mockDialog.open.mockClear();
    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });
    (cols[0].querySelector('[data-testid="quick-add-trigger"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(mockDialog.open).toHaveBeenCalledWith(
      CreateCardDialogComponent,
      expect.objectContaining({
        data: expect.objectContaining({
          board: expect.objectContaining({ id: 'b-1', featureSettings: MINIMAL_CHORES_FEATURES }),
          initialColumnId: 'c-1',
        }),
      }),
    );

    // Legacy Chores boards with dates=false still render due-date chips cleanly and avoid false overdue on today
    const todayDueIso = toMiddayUtcIso(new Date());
    const dueTodayChore = {
      ...choresBoard.cards[0],
      columnId: 'c-1',
      dueDate: todayDueIso,
    };
    component['board'].set({
      ...choresBoard,
      featureSettings: { ...MINIMAL_CHORES_FEATURES, dates: false },
      cards: [dueTodayChore],
    });
    fixture.detectChanges();

    const dueChip = fixture.nativeElement.querySelector(
      '[data-testid="card-due-date-chip"]',
    ) as HTMLElement;
    expect(dueChip).toBeTruthy();
    expect(dueChip.classList.contains('is-overdue')).toBe(false);
    expect(component['cardDueDateTooltip'](dueTodayChore)).toContain('(Due today)');
  });

  it('provides descriptive tooltips and test ids for all card footer metadata items', () => {
    const richBoard: BoardDetailDto = {
      ...mockBoard,
      projectBoards: [],
      featureSettings: { ...DEFAULT_BOARD_FEATURES, recurrence: true },
      cards: [
        {
          ...mockBoard.cards[0],
          dueDate: new Date(Date.now() - 2 * 86_400_000).toISOString(),
          checklistItemCount: 3,
          completedChecklistItemCount: 2,
          commentCount: 4,
          storyPoints: 5,
          totalTrackedSeconds: 3660,
          priority: CardPriorities.High,
          isBlocked: true,
          activeBlockerCount: 2,
          assignees: [
            {
              userId: 'u-1',
              username: 'maya.chen',
            },
          ],
          recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
          recurrenceIntervalDays: 7,
          recurrenceMode: CardRecurrenceModes.AfterCompletion,
        },
      ],
    };
    component['board'].set(richBoard);
    fixture.detectChanges();

    const richCard = richBoard.cards[0];
    expect(component['cardBlockedTooltip'](richCard)).toBe('Blocked by 2 open dependencies');
    expect(component['cardDueDateTooltip'](richCard)).toContain('(Overdue)');
    expect(component['cardChecklistTooltip'](richCard)).toBe('Checklist: 2 of 3 items completed');
    expect(component['cardCommentsTooltip'](richCard)).toBe('4 comments');
    expect(component['cardStoryPointsTooltip'](richCard)).toBe('5 story points');
    expect(component['cardTrackedTimeTooltip'](richCard)).toContain('Time tracked:');
    expect(component['cardPriorityTooltip'](CardPriorities.High)).toBe('Priority: High');
    expect(component['cardAssigneeTooltip']('maya.chen')).toBe('Assigned to maya.chen');
    expect(
      component['cardRecurrenceTooltip']({
        ...richCard,
        recurrenceMode: CardRecurrenceModes.AfterCompletion,
        recurrenceRequeueImmediately: true,
      }),
    ).toContain('After completion · Creates next card on Done');
    expect(
      component['cardRecurrenceTooltip']({
        ...richCard,
        recurrenceMode: CardRecurrenceModes.FixedSchedule,
        recurrenceRequeueImmediately: true,
      }),
    ).toContain('Fixed schedule · Creates next card on Done');

    expect(fixture.nativeElement.querySelector('[data-testid="card-blocked-badge"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-due-date-chip"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-checklist-chip"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-comments-chip"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="card-story-points-chip"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="card-tracked-time-chip"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-priority-chip"]')).toBeTruthy();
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

  it('auto-collapses empty group rows, supports manual toggle without persisting empty collapse, and reacts to filtering', () => {
    localStorage.clear();
    component['setGroupBy']('priority');
    fixture.detectChanges();

    const rows = fixture.nativeElement.querySelectorAll('[data-testid="swimlane-row"]');
    expect(rows.length).toBeGreaterThan(1);

    // Urgent (rows[0]) has 0 cards -> auto-collapsed and marked empty
    expect(rows[0].classList.contains('is-collapsed')).toBe(true);
    expect(rows[0].classList.contains('is-empty')).toBe(true);
    expect(rows[0].querySelector('.swimlane-cells')).toBeNull();
    expect(rows[0].querySelector('[data-testid="swimlane-row-count"]')?.textContent?.trim()).toBe(
      '0',
    );

    // High (rows[1]) has 1 card (card-1) -> starts expanded
    expect(rows[1].classList.contains('is-collapsed')).toBe(false);
    expect(rows[1].classList.contains('is-empty')).toBe(false);
    expect(rows[1].querySelector('.swimlane-cells')).toBeTruthy();

    // Manually expanding an empty row works temporarily
    const emptyCollapseBtn = rows[0].querySelector(
      '[data-testid="swimlane-collapse-btn"]',
    ) as HTMLButtonElement;
    emptyCollapseBtn.click();
    fixture.detectChanges();
    expect(rows[0].classList.contains('is-collapsed')).toBe(false);
    expect(rows[0].querySelector('.swimlane-cells')).toBeTruthy();

    // Re-collapsing an empty row does not persist it into collapsedSwimlaneRowIds
    emptyCollapseBtn.click();
    fixture.detectChanges();
    expect(rows[0].classList.contains('is-collapsed')).toBe(true);
    expect(component['collapsedSwimlaneRowIds']().has('priority-4')).toBe(false);

    // Filtering out card-1 auto-collapses High; clearing filter auto-expands it again
    component['searchQuery'].set('nonexistent');
    fixture.detectChanges();
    expect(rows[1].classList.contains('is-collapsed')).toBe(true);
    expect(rows[1].classList.contains('is-empty')).toBe(true);
    expect(rows[1].querySelector('.swimlane-cells')).toBeNull();

    component['searchQuery'].set('');
    fixture.detectChanges();
    expect(rows[1].classList.contains('is-collapsed')).toBe(false);
    expect(rows[1].querySelector('.swimlane-cells')).toBeTruthy();

    // Collapse/expand individual populated row persists in collapsedSwimlaneRowIds
    const highCollapseBtn = rows[1].querySelector(
      '[data-testid="swimlane-collapse-btn"]',
    ) as HTMLButtonElement;
    highCollapseBtn.click();
    fixture.detectChanges();
    expect(rows[1].classList.contains('is-collapsed')).toBe(true);
    expect(component['collapsedSwimlaneRowIds']().size).toBe(1);

    // All rows are now collapsed (High manually, others empty) -> button expands all including empty rows
    const toggleAllBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-all-swimlanes-btn"]',
    ) as HTMLButtonElement;
    expect(toggleAllBtn).toBeTruthy();
    expect(component['allSwimlaneRowsCollapsed']()).toBe(true);

    toggleAllBtn.click();
    fixture.detectChanges();
    expect(component['allSwimlaneRowsCollapsed']()).toBe(false);
    expect(rows[0].querySelector('.swimlane-cells')).toBeTruthy();
    expect(rows[1].querySelector('.swimlane-cells')).toBeTruthy();

    toggleAllBtn.click();
    fixture.detectChanges();
    expect(component['allSwimlaneRowsCollapsed']()).toBe(true);
    expect(rows[0].querySelector('.swimlane-cells')).toBeNull();
    expect(rows[1].querySelector('.swimlane-cells')).toBeNull();
  });

  it('resolves board default view mode from default shared saved view or feature settings', () => {
    expect(
      component['resolveEffectiveDefaultViewMode']({
        ...mockBoard,
        featureSettings: { ...DEFAULT_BOARD_FEATURES, defaultViewMode: 'calendar' },
        savedViews: [],
      }),
    ).toBe('calendar');

    expect(
      component['resolveEffectiveDefaultViewMode']({
        ...mockBoard,
        featureSettings: { ...DEFAULT_BOARD_FEATURES, defaultViewMode: 'calendar' },
        savedViews: [
          {
            id: 'sv-def',
            boardId: 'b-1',
            createdByUserId: 'u-1',
            createdByUsername: 'alice',
            name: 'Team List',
            viewMode: 'list',
            filterJson: '{}',
            isShared: true,
            isDefault: true,
            createdAt: '',
            modifiedAt: '',
          },
        ],
      }),
    ).toBe('list');
  });

  it('supports bulk due date assignment and clearing from list view and hides control when dates/recurrence disabled', () => {
    mockCardService.bulkAction.mockReset();
    mockCardService.bulkAction.mockReturnValue(
      of({ affectedCount: 1, affectedCardIds: ['card-1'] }),
    );

    component['selectViewMode']('list');
    fixture.detectChanges();

    const selectAllCheckbox = fixture.nativeElement.querySelector(
      '[data-testid="list-select-all-checkbox"] input',
    ) as HTMLInputElement;
    expect(selectAllCheckbox).toBeTruthy();
    selectAllCheckbox.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="bulk-action-bar"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-due-date-menu-btn"]'),
    ).toBeTruthy();

    const todayTarget = new Date();
    todayTarget.setHours(12, 0, 0, 0);
    const nextWeekTarget = new Date(todayTarget);
    nextWeekTarget.setDate(nextWeekTarget.getDate() + 7);

    component['runBulkDueDateOffset'](0);
    expect(mockCardService.bulkAction).toHaveBeenLastCalledWith('b-1', {
      cardIds: ['card-1'],
      action: BulkCardActionTypes.SetDueDate,
      dueDate: toMiddayUtcIso(todayTarget),
    });

    component['toggleCardSelection']('card-1');
    component['runBulkDueDateOffset'](7);
    expect(mockCardService.bulkAction).toHaveBeenLastCalledWith('b-1', {
      cardIds: ['card-1'],
      action: BulkCardActionTypes.SetDueDate,
      dueDate: toMiddayUtcIso(nextWeekTarget),
    });

    component['toggleCardSelection']('card-1');
    const mockTarget = { value: new Date(2026, 11, 29) as Date | null };
    component['onBulkDueDatePicked']({
      value: new Date(2026, 11, 29),
      target: mockTarget,
    } as unknown as MatDatepickerInputEvent<Date>);
    expect(mockTarget.value).toBeNull();
    expect(mockCardService.bulkAction).toHaveBeenLastCalledWith('b-1', {
      cardIds: ['card-1'],
      action: BulkCardActionTypes.SetDueDate,
      dueDate: '2026-12-29T12:00:00.000Z',
    });

    component['toggleCardSelection']('card-1');
    component['runBulkDueDate'](null);
    expect(mockCardService.bulkAction).toHaveBeenLastCalledWith('b-1', {
      cardIds: ['card-1'],
      action: BulkCardActionTypes.SetDueDate,
      dueDate: null,
    });

    // When both dates and recurrence features are disabled, bulk Due Date control is hidden
    component['board'].set({
      ...mockBoard,
      featureSettings: { ...DEFAULT_BOARD_FEATURES, dates: false, recurrence: false },
    });
    component['toggleCardSelection']('card-1');
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="bulk-due-date-menu-btn"]'),
    ).toBeNull();
  });

  it('filters dueToday items with removable chip and hides/shows expired Done cards based on retention days', () => {
    const today = new Date();
    const todayIso = toMiddayUtcIso(today);
    const yesterday = new Date(today);
    yesterday.setDate(yesterday.getDate() - 1);
    const yesterdayIso = toMiddayUtcIso(yesterday);
    const oldDoneIso = new Date(Date.now() - 20 * 86_400_000).toISOString();
    const recentDoneIso = new Date(Date.now() - 2 * 86_400_000).toISOString();

    component['board'].set({
      ...mockBoard,
      featureSettings: { ...DEFAULT_BOARD_FEATURES, doneCardRetentionDays: 7 },
      columnCardCounts: { 'c-1': 2, 'c-2': 2 },
      hiddenDoneColumnCardCounts: { 'c-2': 1 },
      cards: [
        { ...mockBoard.cards[0], id: 'c-today', cardKey: 'SLD-1', dueDate: todayIso },
        { ...mockBoard.cards[0], id: 'c-overdue', cardKey: 'SLD-2', dueDate: yesterdayIso },
        {
          ...mockBoard.cards[0],
          id: 'c-done-recent',
          cardKey: 'SLD-3',
          columnId: 'c-2',
          completedAt: recentDoneIso,
          columnEnteredAt: recentDoneIso,
        },
        {
          ...mockBoard.cards[0],
          id: 'c-done-old',
          cardKey: 'SLD-4',
          columnId: 'c-2',
          completedAt: oldDoneIso,
          columnEnteredAt: oldDoneIso,
        },
      ],
    });
    component['loadedFullBoardId'].set('b-1');
    fixture.detectChanges();

    // Done column hides old card (> 7d) and shows toggle button
    const doneCol = component['visibleBoardColumns']().find((c) => c.title === 'Done')!;
    expect(component['getBoardColumnCards'](doneCol).map((c) => c.id)).toEqual(['c-done-recent']);
    expect(component['boardColumnActiveCount'](doneCol)).toBe(1);
    expect(component['columnRemainingCardCount'](doneCol)).toBe(0);
    expect(component['hiddenDoneCountForBoardColumn'](doneCol)).toBe(1);

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-expired-done-btn"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(toggleBtn.textContent).toContain('Show 1 older (> 7d)');

    toggleBtn.click();
    fixture.detectChanges();
    expect(
      component['getBoardColumnCards'](doneCol)
        .map((c) => c.id)
        .sort(),
    ).toEqual(['c-done-old', 'c-done-recent']);
    expect(component['boardColumnActiveCount'](doneCol)).toBe(2);
    expect(toggleBtn.textContent).toContain('Hide 1 older (> 7d)');

    toggleBtn.click();
    fixture.detectChanges();
    expect(component['getBoardColumnCards'](doneCol).map((c) => c.id)).toEqual(['c-done-recent']);
    expect(component['boardColumnActiveCount'](doneCol)).toBe(1);
    expect(component['columnRemainingCardCount'](doneCol)).toBe(0);

    // Due Today filter shows only open due-today item and renders removable active chip
    component['filterDueState'].set('dueToday');
    fixture.detectChanges();
    expect(component['filteredCards']().map((c) => c.id)).toEqual(['c-today']);

    const dueChip = fixture.nativeElement.querySelector(
      '[data-testid="active-due-filter-chip"]',
    ) as HTMLButtonElement;
    expect(dueChip).toBeTruthy();
    expect(dueChip.textContent).toContain('Due Today');

    dueChip.click();
    fixture.detectChanges();
    expect(component['filterDueState']()).toBe('all');
    expect(
      fixture.nativeElement.querySelector('[data-testid="active-due-filter-chip"]'),
    ).toBeNull();
  });

  it('opens Filter Builder, evaluates composable AND/OR filters, syncs URL param f, and persists filters + listColumns in Saved Views', () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const cardA = {
      ...mockBoard.cards[0],
      id: 'fa-1',
      cardNumber: 1,
      cardKey: 'RD-1',
      title: 'Urgent API Fix',
      columnId: 'c-1',
      priority: CardPriorities.Urgent,
      labelIds: ['l-1'],
    };
    const cardB = {
      ...mockBoard.cards[0],
      id: 'fa-2',
      cardNumber: 2,
      cardKey: 'RD-2',
      title: 'Done Cleanup',
      columnId: 'c-2',
      priority: CardPriorities.Low,
      labelIds: [],
    };
    const cardC = {
      ...mockBoard.cards[0],
      id: 'fa-3',
      cardNumber: 3,
      cardKey: 'RD-3',
      title: 'Normal Backlog',
      columnId: 'c-1',
      priority: CardPriorities.Medium,
      labelIds: [],
    };
    component['board'].set({ ...mockBoard, cards: [cardA, cardB, cardC] });
    fixture.detectChanges();

    const filtersBtn = fixture.nativeElement.querySelector(
      '[data-testid="filters-menu-btn"]',
    ) as HTMLButtonElement;
    filtersBtn.click();
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="board-filter-builder"]'),
    ).toBeTruthy();

    // Apply OR filter: Status is Done OR Priority is Urgent -> matches fa-1 & fa-2
    component['filterGroup'].set({
      kind: 'group',
      id: 'g-test-or',
      logic: 'or',
      conditions: [
        { kind: 'rule', id: 'r-1', field: 'column', operator: 'is', value: 'c-2' },
        {
          kind: 'rule',
          id: 'r-2',
          field: 'priority',
          operator: 'is',
          value: String(CardPriorities.Urgent),
        },
      ],
    });
    fixture.detectChanges();
    expect(component['filteredCards']().map((c) => c.id)).toEqual(['fa-1', 'fa-2']);
    expect(filtersBtn.textContent).toContain('Filters (2)');
    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({
          f: expect.stringContaining('"l":"or"'),
        }),
      }),
    );

    // Close builder -> shows removable chip strip with ANY (OR) badge
    (
      fixture.nativeElement.querySelector(
        '[data-testid="close-filter-builder-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    const strip = fixture.nativeElement.querySelector(
      '[data-testid="active-filter-chips-strip"]',
    ) as HTMLElement;
    expect(strip).toBeTruthy();
    expect(strip.textContent).toContain('ANY (OR)');

    // Persist list columns and save current view payload
    component['onListVisibleColumnsChange'](['cardKey', 'title', 'stage']);
    const savedViewService = TestBed.inject(SavedViewService);
    const createViewSpy = vi.spyOn(savedViewService, 'createView').mockReturnValue(
      of({
        id: 'sv-created',
        boardId: mockBoard.id,
        createdByUserId: 'u-1',
        createdByUsername: 'alice',
        name: 'Triage OR',
        viewMode: 'list',
        filterJson: '{}',
        isShared: false,
        createdAt: '',
        modifiedAt: '',
      }),
    );
    component['viewMode'].set('list');
    component['newSavedViewName'].set('Triage OR');
    component['saveCurrentView']();

    expect(createViewSpy).toHaveBeenCalledTimes(1);
    const savedPayload = createViewSpy.mock.calls[0][1];
    const parsedPreset = JSON.parse(savedPayload.filterJson) as {
      filterGroup: { logic: string; conditions: unknown[] };
      listColumns: string[];
    };
    expect(parsedPreset.filterGroup.logic).toBe('or');
    expect(parsedPreset.filterGroup.conditions.length).toBe(2);
    expect(parsedPreset.listColumns).toEqual(['cardKey', 'title', 'stage']);

    // Clear and re-apply saved view restores both filter group and list columns
    component['board'].set({ ...mockBoard, cards: [cardA, cardB, cardC] });
    component['clearFilters']();
    component['onListVisibleColumnsChange'](null);
    fixture.detectChanges();
    expect(component['filteredCards']().length).toBe(3);
    expect(component['listVisibleColumns']()).toBeNull();

    component['applySavedView']({
      id: 'sv-1',
      boardId: mockBoard.id,
      createdByUserId: 'u-1',
      createdByUsername: 'alice',
      name: 'Triage OR',
      viewMode: 'list',
      filterJson: savedPayload.filterJson,
      isShared: false,
      createdAt: '',
      modifiedAt: '',
    });
    fixture.detectChanges();
    expect(component['filteredCards']().map((c) => c.id)).toEqual(['fa-1', 'fa-2']);
    expect(component['listVisibleColumns']()).toEqual(['cardKey', 'title', 'stage']);
  });

  it('groups cards into Flagged and Not Flagged swimlanes and shows amber badge on flagged cards', () => {
    const flaggedCard = {
      ...mockBoard.cards[0],
      id: 'fl-1',
      cardKey: 'SLD-10',
      title: 'Impeded task',
      isFlagged: true,
      flagNote: 'Waiting on review',
    };
    const normalCard = {
      ...mockBoard.cards[0],
      id: 'fl-2',
      cardKey: 'SLD-11',
      title: 'Normal task',
      isFlagged: false,
    };

    component['board'].set({ ...mockBoard, cards: [flaggedCard, normalCard] });
    component['setGroupBy']('flagged');
    fixture.detectChanges();

    const rows = component['swimlaneRows']();
    expect(rows.map((r) => r.title)).toEqual(['Flagged', 'Not Flagged']);
    expect(component['swimlaneRowCardCount'](rows[0])).toBe(1);
    expect(component['swimlaneRowCardCount'](rows[1])).toBe(1);
    expect(fixture.nativeElement.querySelector('[data-testid="card-flagged-badge"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.kanban-card.is-flagged')).toBeTruthy();
    expect(component['cardFlaggedTooltip'](flaggedCard)).toBe('Flagged: Waiting on review');
  });

  it('syncs calendarShowCompleted with ?calCompleted=1 query param and Saved Views', async () => {
    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    component['selectViewMode']('calendar');
    fixture.detectChanges();

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="calendar-toggle-completed"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(component['calendarShowCompleted']()).toBe(false);

    toggleBtn.click();
    fixture.detectChanges();

    expect(component['calendarShowCompleted']()).toBe(true);
    expect(navSpy).toHaveBeenCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({
          view: 'calendar',
          calCompleted: '1',
        }),
      }),
    );

    const savedViewService = TestBed.inject(SavedViewService);
    const createViewSpy = vi.spyOn(savedViewService, 'createView').mockReturnValue(
      of({
        id: 'sv-cal',
        boardId: mockBoard.id,
        createdByUserId: 'u-1',
        createdByUsername: 'alice',
        name: 'Calendar With Done',
        viewMode: 'calendar',
        filterJson: '{}',
        isShared: false,
        createdAt: '',
        modifiedAt: '',
      }),
    );

    component['newSavedViewName'].set('Calendar With Done');
    component['saveCurrentView']();

    expect(createViewSpy).toHaveBeenCalledTimes(1);
    const savedPayload = createViewSpy.mock.calls[0][1];
    const parsedPreset = JSON.parse(savedPayload.filterJson) as {
      calendarShowCompleted?: boolean;
    };
    expect(parsedPreset.calendarShowCompleted).toBe(true);

    // Toggling off removes calCompleted query param
    navSpy.mockClear();
    toggleBtn.click();
    fixture.detectChanges();
    await new Promise<void>((resolve) => setTimeout(resolve, 0));
    expect(component['calendarShowCompleted']()).toBe(false);
    const lastNavParams = navSpy.mock.calls[navSpy.mock.calls.length - 1]?.[1]?.queryParams as
      Record<string, string> | undefined;
    expect(lastNavParams?.['calCompleted']).toBeUndefined();

    // Hydrating from query params restores calendarShowCompleted = true
    queryParamMap$.next(convertToParamMap({ view: 'calendar', calCompleted: '1' }));
    fixture.detectChanges();
    expect(component['calendarShowCompleted']()).toBe(true);

    // Applying Saved View restores calendarShowCompleted = true even after clearing
    component['calendarShowCompleted'].set(false);
    fixture.detectChanges();
    component['applySavedView']({
      id: 'sv-cal',
      boardId: mockBoard.id,
      createdByUserId: 'u-1',
      createdByUsername: 'alice',
      name: 'Calendar With Done',
      viewMode: 'calendar',
      filterJson: savedPayload.filterJson,
      isShared: false,
      createdAt: '',
      modifiedAt: '',
    });
    fixture.detectChanges();
    expect(component['calendarShowCompleted']()).toBe(true);
  });

  it('fills the star icon only for the default shared saved view in the saved views menu', async () => {
    component['board'].set({
      ...mockBoard,
      role: BoardRoles.Owner,
      savedViews: [
        {
          id: 'sv-default',
          boardId: mockBoard.id,
          createdByUserId: 'u-1',
          createdByUsername: 'alice',
          name: 'Default Sprint',
          viewMode: 'board',
          filterJson: '{}',
          isShared: true,
          isDefault: true,
          createdAt: '',
          modifiedAt: '',
        },
        {
          id: 'sv-other',
          boardId: mockBoard.id,
          createdByUserId: 'u-1',
          createdByUsername: 'alice',
          name: 'Other Shared',
          viewMode: 'list',
          filterJson: '{}',
          isShared: true,
          isDefault: false,
          createdAt: '',
          modifiedAt: '',
        },
      ],
    });
    fixture.detectChanges();

    const trigger = fixture.nativeElement.querySelector(
      '[data-testid="saved-views-trigger"]',
    ) as HTMLButtonElement;
    expect(trigger).toBeTruthy();
    trigger.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const starButtons = Array.from(
      document.querySelectorAll('[data-testid="toggle-default-saved-view-btn"]'),
    ) as HTMLButtonElement[];
    expect(starButtons.length).toBe(2);

    const defaultIcon = starButtons[0].querySelector('mat-icon') as HTMLElement;
    expect(defaultIcon.textContent?.trim()).toBe('star');
    expect(defaultIcon.classList.contains('star-filled')).toBe(true);

    const nonDefaultIcon = starButtons[1].querySelector('mat-icon') as HTMLElement;
    expect(nonDefaultIcon.textContent?.trim()).toBe('star_outline');
    expect(nonDefaultIcon.classList.contains('star-filled')).toBe(false);

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
  });

  it('supports keyboard roving card focus (j/k/l/h), single-key triage (x/p), and gates view shortcuts by board features', () => {
    const secondCard = {
      ...mockBoard.cards[0],
      id: 'card-2',
      cardNumber: 2,
      cardKey: 'SLD-2',
      title: 'Second Task',
      columnId: 'c-2',
      position: 'V',
    };
    const basePb = mockBoard.projectBoards![0];
    const twoColBoard = {
      ...mockBoard,
      cards: [mockBoard.cards[0], secondCard],
      projectBoards: [
        {
          ...basePb,
          columns: [
            { ...basePb.columns[0], mappedStatusIds: ['c-1'] },
            { ...basePb.columns[1], mappedStatusIds: ['c-2'] },
          ],
        },
      ],
    };
    mockBoardService.getBoard.mockReturnValue(of(twoColBoard));
    component['loadBoard']('b-1');
    fixture.detectChanges();

    // j focuses first card in first column
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'j' }));
    fixture.detectChanges();
    expect(component['focusedCardId']()).toBe('card-1');

    // l moves focus right to second column
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'l' }));
    fixture.detectChanges();
    expect(component['focusedCardId']()).toBe('card-2');

    // h moves focus back left
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'h' }));
    fixture.detectChanges();
    expect(component['focusedCardId']()).toBe('card-1');

    // x toggles selection on focused card
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'x' }));
    fixture.detectChanges();
    expect(component['selectionMode']()).toBe(true);
    expect(component['selectedCardIds']().has('card-1')).toBe(true);

    // Esc clears focus ring first
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(component['focusedCardId']()).toBeNull();

    // Feature-gated shortcuts 3/4/5/6 stay ignored when disabled on board
    mockBoardService.getBoard.mockReturnValue(
      of({
        ...twoColBoard,
        featureSettings: {
          ...twoColBoard.featureSettings,
          calendarView: false,
          analyticsView: false,
          hierarchy: false,
          timelineView: false,
        },
      }),
    );
    component['loadBoard']('b-1');
    component['selectViewMode']('board');
    fixture.detectChanges();

    window.dispatchEvent(new KeyboardEvent('keydown', { key: '3' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '4' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '5' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '6' }));
    expect(component['viewMode']()).toBe('board');
  });

  it('renders server-side Epic rollup progress bar when childCardCount > 0', () => {
    const epicBoard: BoardDetailDto = {
      ...mockBoard,
      cards: [
        {
          id: 'epic-1',
          boardId: 'b-1',
          columnId: 'c-1',
          swimlaneId: null,
          cardNumber: 9,
          cardKey: 'SLD-9',
          title: 'Milestone Epic',
          position: 'a0',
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
          isBlocked: false,
          activeBlockerCount: 0,
          createdAt: '2026-12-17T00:00:00Z',
          modifiedAt: '2026-12-17T00:00:00Z',
          customFieldValues: [],
          totalTrackedSeconds: 0,
          childCardCount: 4,
          completedChildCardCount: 2,
          childStoryPointsTotal: 10,
          completedChildStoryPoints: 5,
        },
      ],
    };

    component['board'].set(epicBoard);
    fixture.detectChanges();

    const badge = fixture.nativeElement.querySelector(
      '[data-testid="card-epic-progress"]',
    ) as HTMLElement;
    expect(badge).toBeTruthy();
    expect(badge.textContent).toContain('2/4');
    const progressBar = badge.querySelector('.epic-progress-bar') as HTMLElement;
    expect(progressBar).toBeTruthy();
    expect(progressBar.getAttribute('aria-valuenow')).toBe('50');
  });

  it('redirects active timeline view and ignores timeline selection/saved view when timelineView is disabled', () => {
    component['selectViewMode']('timeline');
    expect(component['viewMode']()).toBe('timeline');

    const disabledBoard: BoardDetailDto = {
      ...mockBoard,
      featureSettings: {
        ...DEFAULT_BOARD_FEATURES,
        timelineView: false,
        defaultViewMode: 'timeline',
      },
      savedViews: [],
    };
    mockBoardService.getBoard.mockReturnValue(of(disabledBoard));
    component['loadBoard']('b-1');
    fixture.detectChanges();

    expect(component['viewMode']()).toBe('board');
    expect(fixture.nativeElement.querySelector('[data-testid="view-mode-timeline"]')).toBeNull();
    expect(component['resolveEffectiveDefaultViewMode'](disabledBoard)).toBe('board');
    expect(
      component['resolveEffectiveDefaultViewMode']({
        ...disabledBoard,
        featureSettings: {
          ...DEFAULT_BOARD_FEATURES,
          timelineView: true,
          defaultViewMode: 'timeline',
        },
      }),
    ).toBe('timeline');

    component['selectViewMode']('timeline');
    expect(component['viewMode']()).toBe('board');

    component['applySavedView'](
      {
        id: 'sv-tl',
        boardId: 'b-1',
        createdByUserId: 'u-1',
        createdByUsername: 'alice',
        name: 'Timeline Preset',
        viewMode: 'timeline',
        filterJson: '{}',
        isShared: true,
        isDefault: false,
        createdAt: '',
        modifiedAt: '',
      },
      true,
    );
    expect(component['viewMode']()).toBe('board');
  });
});
