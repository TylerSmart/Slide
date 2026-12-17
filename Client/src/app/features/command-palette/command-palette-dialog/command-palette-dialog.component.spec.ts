import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { CardPriorities } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { CommandPaletteDialogComponent } from './command-palette-dialog.component';

describe('CommandPaletteDialogComponent', () => {
  let fixture: ComponentFixture<CommandPaletteDialogComponent>;
  const mockSearch = vi.fn().mockReturnValue(
    of({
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
    }),
  );

  beforeEach(async () => {
    vi.useFakeTimers();
    mockSearch.mockClear();

    await TestBed.configureTestingModule({
      imports: [CommandPaletteDialogComponent],
      providers: [
        provideRouter([]),
        { provide: MatDialogRef, useValue: { close: vi.fn() } },
        { provide: WorkspaceQueryService, useValue: { search: mockSearch } },
        { provide: BoardService, useValue: { listBoards: vi.fn().mockReturnValue(of([])) } },
        { provide: CardService, useValue: { createCard: vi.fn() } },
        { provide: MatSnackBar, useValue: { open: vi.fn() } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CommandPaletteDialogComponent);
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(200);
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('renders search results for boards and cards', () => {
    expect(mockSearch).toHaveBeenCalled();
    expect(fixture.nativeElement.textContent).toContain('Product');
    expect(fixture.nativeElement.textContent).toContain('PRD-7');
    expect(fixture.nativeElement.textContent).toContain('Ship Search');
  });
});
