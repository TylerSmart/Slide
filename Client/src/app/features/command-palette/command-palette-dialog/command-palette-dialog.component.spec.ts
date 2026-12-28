import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { CardPriorities } from '../../../core/models/board.models';
import { ActiveTimerDto } from '../../../core/models/card.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import { ThemeService } from '../../../core/services/theme/theme.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { CommandPaletteDialogComponent } from './command-palette-dialog.component';

describe('CommandPaletteDialogComponent', () => {
  let fixture: ComponentFixture<CommandPaletteDialogComponent>;
  let mockDialogClose: ReturnType<typeof vi.fn>;
  let router: Router;
  const mockSearch = vi.fn();
  const mockActiveTimer = signal<ActiveTimerDto | null>(null);
  const mockStopTimer = vi.fn();
  const mockSetMode = vi.fn();

  const defaultResult = {
    boards: [
      {
        id: 'b-1',
        title: 'Product',
        keyPrefix: 'PRD',
        icon: 'view_kanban',
        accentColor: '#2563eb',
        description: null,
      },
    ],
    cards: [
      {
        cardId: 'c-1',
        boardId: 'b-1',
        boardTitle: 'Product',
        boardAccentColor: '#2563eb',
        cardKey: 'PRD-7',
        title: 'Ship Search',
        columnTitle: 'In Progress',
        priority: CardPriorities.High,
        dueDate: null,
        matchReason: 'Title',
        matchSnippet: 'Ship Search',
      },
    ],
  };

  beforeEach(async () => {
    vi.useFakeTimers();
    mockDialogClose = vi.fn();
    mockSearch.mockReset().mockReturnValue(of(defaultResult));
    mockActiveTimer.set(null);
    mockStopTimer.mockReset().mockReturnValue(of({}));
    mockSetMode.mockReset();

    await TestBed.configureTestingModule({
      imports: [CommandPaletteDialogComponent],
      providers: [
        provideRouter([]),
        { provide: MatDialogRef, useValue: { close: mockDialogClose } },
        { provide: MatDialog, useValue: { open: vi.fn(), openDialogs: [] } },
        { provide: WorkspaceQueryService, useValue: { search: mockSearch } },
        {
          provide: BoardService,
          useValue: {
            listBoards: vi.fn().mockReturnValue(
              of([
                { id: '11111111-1111-1111-1111-111111111111', title: 'Alpha' },
                { id: '22222222-2222-2222-2222-222222222222', title: 'Beta' },
              ]),
            ),
          },
        },
        { provide: CardService, useValue: { createCard: vi.fn() } },
        {
          provide: TimeTrackingService,
          useValue: { activeTimer: mockActiveTimer.asReadonly(), stopTimer: mockStopTimer },
        },
        { provide: ThemeService, useValue: { setMode: mockSetMode } },
        { provide: MatSnackBar, useValue: { open: vi.fn() } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);

    fixture = TestBed.createComponent(CommandPaletteDialogComponent);
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('renders grouped sections for actions, boards, and cards and keeps initial selection at index 0', () => {
    expect(mockSearch).toHaveBeenCalled();
    expect(fixture.componentInstance['selectedIndex']()).toBe(0);
    const text = fixture.nativeElement.textContent;
    expect(text).toContain('Quick Actions');
    expect(text).toContain('Projects & Boards');
    expect(text).toContain('Cards');
    expect(text).toContain('Product');
    expect(text).toContain('PRD-7');
    expect(text).toContain('Ship Search');
  });

  it('filters quick actions, shows empty state when unmatched, and clears back cleanly', async () => {
    mockSearch.mockReturnValue(of({ boards: [], cards: [] }));

    const input = fixture.nativeElement.querySelector(
      '[data-testid="command-palette-input"]',
    ) as HTMLInputElement;
    input.value = 'xyznomatch';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('No matches for "xyznomatch"');

    const clearBtn = fixture.nativeElement.querySelector(
      '[data-testid="command-palette-clear-btn"]',
    ) as HTMLButtonElement;
    expect(clearBtn).toBeTruthy();

    mockSearch.mockReturnValue(of(defaultResult));
    clearBtn.click();
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();

    expect(input.value).toBe('');
    expect(fixture.nativeElement.textContent).toContain('Quick Create Card');
    expect(fixture.componentInstance['selectedIndex']()).toBe(0);
  });

  it('supports keyboard navigation and Enter selection after searching for a card', async () => {
    mockSearch.mockReturnValue(of({ boards: [], cards: defaultResult.cards }));
    const input = fixture.nativeElement.querySelector(
      '[data-testid="command-palette-input"]',
    ) as HTMLInputElement;

    input.value = 'Ship';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }));
    fixture.detectChanges();
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();

    expect(mockDialogClose).toHaveBeenCalledTimes(1);
    expect(router.navigate).toHaveBeenCalledWith(['/boards', 'b-1', 'cards', 'PRD-7']);
  });

  it('exposes Stop Timer and Theme actions and preselects active board on Quick Create with Esc return', async () => {
    mockActiveTimer.set({
      entryId: 'te-1',
      boardId: '11111111-1111-1111-1111-111111111111',
      boardTitle: 'Alpha',
      cardId: 'c-1',
      cardKey: 'ALP-4',
      cardTitle: 'Track build',
      startedAt: '2026-12-20T00:00:00Z',
      note: null,
    });
    vi.spyOn(router, 'url', 'get').mockReturnValue('/boards/22222222-2222-2222-2222-222222222222');
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Stop Timer (ALP-4)');

    const input = fixture.nativeElement.querySelector(
      '[data-testid="command-palette-input"]',
    ) as HTMLInputElement;
    input.value = 'dark';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(mockSetMode).toHaveBeenCalledWith('dark');

    fixture.componentInstance['openQuickCreate']();
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(20);
    fixture.detectChanges();

    expect(fixture.componentInstance['selectedBoardId']()).toBe(
      '22222222-2222-2222-2222-222222222222',
    );
    const qcPanel = fixture.nativeElement.querySelector(
      '[data-testid="palette-quick-create"]',
    ) as HTMLElement;
    qcPanel.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(20);
    expect(fixture.componentInstance['quickCreateOpen']()).toBe(false);
    expect(mockDialogClose).toHaveBeenCalledTimes(1);
  });
});
