import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardHubSummaryDto,
  BoardRoles,
  CardDensities,
} from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { BoardsHubComponent } from './boards-hub.component';

describe('BoardsHubComponent', () => {
  let fixture: ComponentFixture<BoardsHubComponent>;
  let component: BoardsHubComponent;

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

  const mockDialog = { open: vi.fn() };
  const mockSnackBar = { open: vi.fn() };

  beforeEach(async () => {
    mockBoardService.getHub.mockClear();
    mockBoardService.updatePreferences.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardsHubComponent],
      providers: [
        provideRouter([]),
        { provide: BoardService, useValue: mockBoardService },
        { provide: MatDialog, useValue: mockDialog },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardsHubComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads hub and renders folder and starred board cards', () => {
    expect(component).toBeTruthy();
    expect(mockBoardService.getHub).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.textContent).toContain('Homelab');
    expect(fixture.nativeElement.textContent).toContain('NAS Upgrades');
    expect(fixture.nativeElement.textContent).toContain('1 overdue');
  });

  it('filters boards by search query and shared filter pill', () => {
    const input = fixture.nativeElement.querySelector(
      '[data-testid="board-search-input"]',
    ) as HTMLInputElement;
    input.value = 'nonexistent';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('[data-testid="board-card"]').length).toBe(0);

    input.value = '';
    input.dispatchEvent(new Event('input'));
    (
      fixture.nativeElement.querySelector('[data-testid="filter-shared-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="board-card"]').length).toBe(0);
  });

  it('opens JSON board import dialog from header button', () => {
    mockDialog.open.mockClear();
    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });

    (
      fixture.nativeElement.querySelector(
        '[data-testid="import-json-board-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockDialog.open).toHaveBeenCalledTimes(1);
  });
});
