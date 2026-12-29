import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardHubSummaryDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
} from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { BoardsHubComponent } from './boards-hub.component';

describe('BoardsHubComponent', () => {
  let fixture: ComponentFixture<BoardsHubComponent>;
  let component: BoardsHubComponent;
  const queryParamMap$ = new BehaviorSubject(convertToParamMap({}));
  const data$ = new BehaviorSubject<{ mode: string }>({ mode: 'work' });

  const mockHub: BoardHubSummaryDto = {
    folders: [
      {
        id: 'f-1',
        name: 'Homelab',
        color: '#2563eb',
        sortOrder: 0,
        createdAt: '',
        modifiedAt: '',
      },
    ],
    boards: [
      {
        id: 'b-1',
        title: 'NAS Upgrades',
        description: 'TrueNAS tasks',
        keyPrefix: 'NAS',
        icon: 'dns',
        accentColor: '#2563eb',
        backgroundType: BoardBackgroundTypes.Default,
        backgroundValue: null,
        defaultCardDensity: CardDensities.Comfortable,
        role: BoardRoles.Owner,
        isSharedWithMe: false,
        memberCount: 2,
        isFavorite: true,
        folderId: 'f-1',
        isArchived: false,
        archivedAt: null,
        activeCardCount: 4,
        overdueCardCount: 1,
        dueTodayCardCount: 1,
        overdueCards: [
          {
            cardId: 'card-od-1',
            cardKey: 'NAS-4',
            title: 'Replace failing drive',
            columnTitle: 'In Progress',
            dueDate: '2026-12-18T12:00:00Z',
          },
        ],
        dueTodayCards: [
          {
            cardId: 'card-dt-1',
            cardKey: 'NAS-5',
            title: 'Verify scrub logs',
            columnTitle: 'To Do',
            dueDate: '2026-12-20T12:00:00Z',
          },
        ],
        columnCount: 4,
        subBoardCount: 2,
        updatedAt: '2026-12-17T00:00:00Z',
      },
    ],
    focusCards: [],
  };

  const mockBoardService = {
    getHub: vi.fn().mockReturnValue(of(mockHub)),
    listBoards: vi.fn().mockReturnValue(of([])),
    updatePreferences: vi.fn(),
  };

  const mockWorkspaceQuery = {
    getMyFocus: vi.fn().mockReturnValue(
      of({
        overdue: [],
        dueToday: [],
        upcoming: [],
        inProgressAndOther: [],
        activeTimer: null,
      }),
    ),
  };

  const mockDialog = { open: vi.fn() };
  const mockSnackBar = { open: vi.fn() };

  beforeEach(async () => {
    queryParamMap$.next(convertToParamMap({}));
    data$.next({ mode: 'work' });
    mockBoardService.getHub.mockClear();
    mockBoardService.listBoards.mockClear();
    mockBoardService.updatePreferences.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardsHubComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            data: data$.asObservable(),
            queryParamMap: queryParamMap$.asObservable(),
            get snapshot() {
              return {
                data: data$.value,
                queryParamMap: queryParamMap$.value,
              };
            },
          },
        },
        { provide: BoardService, useValue: mockBoardService },
        { provide: WorkspaceQueryService, useValue: mockWorkspaceQuery },
        { provide: MatDialog, useValue: mockDialog },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardsHubComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders Your Work home with recent projects and switches to Projects Directory tab', () => {
    expect(component).toBeTruthy();
    expect(mockBoardService.getHub).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('Your Work');
    expect(fixture.nativeElement.textContent).toContain('NAS Upgrades');
    expect(fixture.nativeElement.textContent).toContain('1 overdue');

    (
      fixture.nativeElement.querySelector('[data-testid="hub-tab-projects"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Homelab');
  });

  it('filters projects by search query and shared filter pill in Projects tab', () => {
    (
      fixture.nativeElement.querySelector('[data-testid="hub-tab-projects"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector(
      '[data-testid="board-search-input"]',
    ) as HTMLInputElement;
    input.value = 'nonexistent';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('[data-testid="board-card"]').length).toBe(0);

    input.value = '';
    input.dispatchEvent(new Event('input'));
    const sharedBtn = fixture.nativeElement.querySelector(
      '[data-testid="filter-shared-btn"]',
    ) as HTMLElement;
    (sharedBtn.querySelector('button') ?? sharedBtn).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="board-card"]').length).toBe(0);
  });

  it('opens JSON board import dialog from hub overflow menu', () => {
    mockDialog.open.mockClear();
    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });

    (
      fixture.nativeElement.querySelector('[data-testid="hub-more-menu-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    (document.querySelector('[data-testid="import-json-board-btn"]') as HTMLButtonElement).click();

    expect(mockDialog.open).toHaveBeenCalledTimes(1);
  });

  it('hydrates Projects tab, archived filter, and search query from URL queryParamMap', () => {
    queryParamMap$.next(
      convertToParamMap({
        tab: 'projects',
        filter: 'archived',
        q: 'NAS',
      }),
    );
    fixture.detectChanges();

    expect(mockBoardService.listBoards).toHaveBeenCalledWith(true);
    const input = fixture.nativeElement.querySelector(
      '[data-testid="board-search-input"]',
    ) as HTMLInputElement;
    expect(input.value).toBe('NAS');
  });

  it('opens interactive overdue and due-today preview menus with direct card and board filter links', () => {
    const overdueBtn = fixture.nativeElement.querySelector(
      '[data-testid="board-overdue-pill"]',
    ) as HTMLButtonElement;
    expect(overdueBtn).toBeTruthy();
    overdueBtn.click();
    fixture.detectChanges();

    const overduePreview = document.querySelector(
      '[data-testid="hub-overdue-preview-item"]',
    ) as HTMLAnchorElement;
    expect(overduePreview).toBeTruthy();
    expect(overduePreview.textContent).toContain('NAS-4');
    expect(overduePreview.textContent).toContain('Replace failing drive');
    expect(overduePreview.getAttribute('href')).toContain('/boards/b-1/cards/NAS-4');

    const overdueFilterLink = document.querySelector(
      '[data-testid="hub-filter-overdue-link"]',
    ) as HTMLAnchorElement;
    expect(overdueFilterLink).toBeTruthy();
    expect(overdueFilterLink.getAttribute('href')).toContain('due=overdue');

    // Close menu backdrop and open due-today menu
    (document.querySelector('.cdk-overlay-backdrop') as HTMLElement | null)?.click();
    fixture.detectChanges();

    const dueTodayBtn = fixture.nativeElement.querySelector(
      '[data-testid="board-due-today-pill"]',
    ) as HTMLButtonElement;
    expect(dueTodayBtn).toBeTruthy();
    expect(dueTodayBtn.textContent).toContain('1 due today');
    dueTodayBtn.click();
    fixture.detectChanges();

    const dueTodayPreview = document.querySelector(
      '[data-testid="hub-due-today-preview-item"]',
    ) as HTMLAnchorElement;
    expect(dueTodayPreview).toBeTruthy();
    expect(dueTodayPreview.textContent).toContain('NAS-5');
    expect(dueTodayPreview.getAttribute('href')).toContain('/boards/b-1/cards/NAS-5');

    const dueTodayFilterLink = document.querySelector(
      '[data-testid="hub-filter-due-today-link"]',
    ) as HTMLAnchorElement;
    expect(dueTodayFilterLink).toBeTruthy();
    expect(dueTodayFilterLink.getAttribute('href')).toContain('due=dueToday');
  });

  it('renders flat work-item rows separated by mat-divider in overdue and assigned lists', () => {
    mockWorkspaceQuery.getMyFocus.mockReturnValueOnce(
      of({
        overdue: [
          {
            cardId: 'c-od-1',
            boardId: 'b-1',
            boardTitle: 'Household Chores',
            boardAccentColor: '#7c3aed',
            cardKey: 'CHORE-1',
            title: 'Pay utility bill',
            columnId: 'col-1',
            columnTitle: 'To Do',
            columnStage: ColumnStages.Backlog,
            doneColumnId: 'col-done',
            priority: CardPriorities.High,
            startDate: null,
            dueDate: '2026-12-15T12:00:00Z',
            storyPoints: null,
            isBlocked: false,
            totalTrackedSeconds: 0,
            hasRunningTimer: false,
            timeTrackingEnabled: false,
          },
          {
            cardId: 'c-od-2',
            boardId: 'b-1',
            boardTitle: 'Household Chores',
            boardAccentColor: '#7c3aed',
            cardKey: 'CHORE-2',
            title: 'Take out recycling',
            columnId: 'col-1',
            columnTitle: 'To Do',
            columnStage: ColumnStages.Backlog,
            doneColumnId: 'col-done',
            priority: CardPriorities.Medium,
            startDate: null,
            dueDate: '2026-12-16T12:00:00Z',
            storyPoints: null,
            isBlocked: false,
            totalTrackedSeconds: 0,
            hasRunningTimer: false,
            timeTrackingEnabled: false,
          },
        ],
        dueToday: [],
        upcoming: [
          {
            cardId: 'c-up-1',
            boardId: 'b-1',
            boardTitle: 'Household Chores',
            boardAccentColor: '#7c3aed',
            cardKey: 'CHORE-20',
            title: 'Dust',
            columnId: 'col-1',
            columnTitle: 'To Do',
            columnStage: ColumnStages.Active,
            doneColumnId: 'col-done',
            priority: CardPriorities.None,
            startDate: null,
            dueDate: '2027-01-02T12:00:00Z',
            storyPoints: null,
            isBlocked: false,
            totalTrackedSeconds: 0,
            hasRunningTimer: false,
            timeTrackingEnabled: false,
          },
          {
            cardId: 'c-up-2',
            boardId: 'b-1',
            boardTitle: 'Household Chores',
            boardAccentColor: '#7c3aed',
            cardKey: 'CHORE-8',
            title: 'Vacuum the Rug',
            columnId: 'col-1',
            columnTitle: 'To Do',
            columnStage: ColumnStages.Active,
            doneColumnId: 'col-done',
            priority: CardPriorities.None,
            startDate: null,
            dueDate: '2027-01-02T12:00:00Z',
            storyPoints: null,
            isBlocked: false,
            totalTrackedSeconds: 0,
            hasRunningTimer: false,
            timeTrackingEnabled: false,
          },
        ],
        inProgressAndOther: [],
        activeTimer: null,
      }),
    );

    fixture = TestBed.createComponent(BoardsHubComponent);
    fixture.detectChanges();

    const overdueList = fixture.nativeElement.querySelector(
      '.work-item-list.is-overdue',
    ) as HTMLElement;
    expect(overdueList).toBeTruthy();
    expect(overdueList.querySelectorAll('a.work-item-row').length).toBe(2);
    expect(overdueList.querySelectorAll('mat-divider.work-item-divider').length).toBe(1);

    const assignedList = fixture.nativeElement.querySelector(
      '.work-item-list:not(.is-overdue)',
    ) as HTMLElement;
    expect(assignedList).toBeTruthy();
    expect(assignedList.querySelectorAll('a.work-item-row').length).toBe(2);
    expect(assignedList.querySelectorAll('mat-divider.work-item-divider').length).toBe(1);
    expect(assignedList.textContent).toContain('Dust');
    expect(assignedList.textContent).toContain('Vacuum the Rug');
  });
});
