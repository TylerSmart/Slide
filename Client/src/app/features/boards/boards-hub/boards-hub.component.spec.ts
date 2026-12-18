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
});
