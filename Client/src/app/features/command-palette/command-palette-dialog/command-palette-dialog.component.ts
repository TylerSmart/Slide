import {
  Component,
  DestroyRef,
  ElementRef,
  OnInit,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatRippleModule } from '@angular/material/core';
import { MatDialogContent, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import { Subject, debounceTime, switchMap } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import { BoardSummaryDto } from '../../../core/models/board.models';
import {
  GlobalSearchResultDto,
  SearchBoardHitDto,
  SearchCardHitDto,
} from '../../../core/models/workspace.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';

export type PaletteEntry =
  | { kind: 'action'; id: string; label: string; subtitle: string; icon: string }
  | { kind: 'board'; board: SearchBoardHitDto }
  | { kind: 'card'; card: SearchCardHitDto };

@Component({
  selector: 'app-command-palette-dialog',
  imports: [
    MatButtonModule,
    MatDialogContent,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatRippleModule,
    MatSelectModule,
  ],
  templateUrl: './command-palette-dialog.component.html',
  styleUrl: './command-palette-dialog.component.scss',
})
export class CommandPaletteDialogComponent implements OnInit {
  private readonly workspaceQueryService = inject(WorkspaceQueryService);
  private readonly boardService = inject(BoardService);
  private readonly cardService = inject(CardService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly dialogRef = inject(MatDialogRef<CommandPaletteDialogComponent>);

  protected readonly searchTrigger$ = new Subject<string>();
  protected readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');

  protected readonly query = signal('');
  protected readonly loading = signal(false);
  protected readonly searchResult = signal<GlobalSearchResultDto>({ boards: [], cards: [] });
  protected readonly selectedIndex = signal(0);

  // Quick-create inline mode
  protected readonly quickCreateOpen = signal(false);
  protected readonly quickBoards = signal<BoardSummaryDto[]>([]);
  protected readonly selectedBoardId = signal('');
  protected readonly quickCardTitle = signal('');
  protected readonly quickCreating = signal(false);

  protected readonly entries = computed<PaletteEntry[]>(() => {
    const res = this.searchResult();
    const list: PaletteEntry[] = [
      {
        kind: 'action',
        id: 'quick-create',
        label: 'Quick Create Card',
        subtitle: 'Create a card on any board right away',
        icon: 'add_box',
      },
      {
        kind: 'action',
        id: 'go-focus',
        label: 'Go to My Focus',
        subtitle: 'Open cross-board focus workbench',
        icon: 'center_focus_strong',
      },
      {
        kind: 'action',
        id: 'go-boards',
        label: 'Go to Boards Hub',
        subtitle: 'Browse all folders and boards',
        icon: 'view_kanban',
      },
    ];

    for (const board of res.boards) {
      list.push({ kind: 'board', board });
    }
    for (const card of res.cards) {
      list.push({ kind: 'card', card });
    }
    return list;
  });

  constructor() {
    afterNextRender(() => {
      this.searchInput()?.nativeElement.focus();
    });

    this.searchTrigger$
      .pipe(
        debounceTime(160),
        switchMap((term) => {
          this.loading.set(true);
          return this.workspaceQueryService.search(term, undefined, 25);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (result) => {
          this.searchResult.set(result);
          this.selectedIndex.set(result.cards.length > 0 ? 3 + result.boards.length : 0);
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
        },
      });
  }

  ngOnInit(): void {
    this.searchTrigger$.next('');
  }

  protected onSearchInput(value: string): void {
    this.query.set(value);
    this.searchTrigger$.next(value);
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (this.quickCreateOpen()) {
      return;
    }

    const total = this.entries().length;
    if (total === 0) {
      return;
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.selectedIndex.update((i) => (i + 1) % total);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.selectedIndex.update((i) => (i - 1 + total) % total);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const target = this.entries()[this.selectedIndex()];
      if (target) {
        this.activateEntry(target);
      }
    }
  }

  protected activateEntry(entry: PaletteEntry): void {
    if (entry.kind === 'action') {
      if (entry.id === 'go-focus') {
        this.dialogRef.close();
        void this.router.navigate(['/focus']);
      } else if (entry.id === 'go-boards') {
        this.dialogRef.close();
        void this.router.navigate(['/boards']);
      } else if (entry.id === 'quick-create') {
        this.openQuickCreate();
      }
      return;
    }

    if (entry.kind === 'board') {
      this.dialogRef.close();
      void this.router.navigate(['/boards', entry.board.id]);
      return;
    }

    this.dialogRef.close();
    void this.router.navigate(['/boards', entry.card.boardId, 'cards', entry.card.cardKey]);
  }

  protected openQuickCreate(): void {
    this.quickCreateOpen.set(true);
    this.boardService.listBoards(false).subscribe({
      next: (boards) => {
        this.quickBoards.set(boards);
        if (boards.length > 0 && !this.selectedBoardId()) {
          this.selectedBoardId.set(boards[0].id);
        }
      },
    });
  }

  protected submitQuickCreate(): void {
    const boardId = this.selectedBoardId();
    const title = this.quickCardTitle().trim();
    if (!boardId || !title || this.quickCreating()) {
      return;
    }

    this.quickCreating.set(true);
    this.boardService.getBoard(boardId, false).subscribe({
      next: (board) => {
        const targetCol = board.columns[0];
        if (!targetCol) {
          this.quickCreating.set(false);
          this.snackBar.open('Selected board has no active columns.', 'Close', { duration: 3000 });
          return;
        }
        this.cardService.createCard(boardId, { columnId: targetCol.id, title }).subscribe({
          next: (created) => {
            this.quickCreating.set(false);
            this.dialogRef.close();
            void this.router.navigate(['/boards', boardId, 'cards', created.cardKey]);
          },
          error: (err) => {
            this.quickCreating.set(false);
            this.snackBar.open(apiErrorMessage(err, 'Unable to create card.'), 'Close', {
              duration: 3500,
            });
          },
        });
      },
      error: (err) => {
        this.quickCreating.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to load board columns.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }
}
