import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { CardPriorities } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { CommandPaletteDialogComponent } from './command-palette-dialog.component';

describe('CommandPaletteDialogComponent', () => {
  let fixture: ComponentFixture<CommandPaletteDialogComponent>;
  let mockDialogClose: ReturnType<typeof vi.fn>;
  let router: Router;
  const mockSearch = vi.fn();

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

    await TestBed.configureTestingModule({
      imports: [CommandPaletteDialogComponent],
      providers: [
        provideRouter([]),
        { provide: MatDialogRef, useValue: { close: mockDialogClose } },
        { provide: WorkspaceQueryService, useValue: { search: mockSearch } },
        { provide: BoardService, useValue: { listBoards: vi.fn().mockReturnValue(of([])) } },
        { provide: CardService, useValue: { createCard: vi.fn() } },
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

  it('renders grouped sections for actions, boards, and cards', () => {
    expect(mockSearch).toHaveBeenCalled();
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
  });

  it('supports keyboard navigation and Enter selection without scrollIntoView crash', () => {
    const input = fixture.nativeElement.querySelector(
      '[data-testid="command-palette-input"]',
    ) as HTMLInputElement;

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }));
    fixture.detectChanges();
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();

    expect(mockDialogClose).toHaveBeenCalledTimes(1);
    expect(router.navigate).toHaveBeenCalledWith(['/boards', 'b-1', 'cards', 'PRD-7']);
  });
});
