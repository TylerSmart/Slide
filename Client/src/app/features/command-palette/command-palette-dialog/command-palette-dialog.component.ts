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
import { MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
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
import { OfflineOutboxService } from '../../../core/services/offline-outbox/offline-outbox.service';
import { ThemeMode, ThemeService } from '../../../core/services/theme/theme.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';

export type PaletteSectionLabel = 'Quick Actions' | 'Projects & Boards' | 'Cards';

export type PaletteEntry =
  | {
      kind: 'action';
      section: 'Quick Actions';
      id: string;
      label: string;
      subtitle: string;
      icon: string;
      keywords: string;
    }
  | { kind: 'board'; section: 'Projects & Boards'; board: SearchBoardHitDto }
  | { kind: 'card'; section: 'Cards'; card: SearchCardHitDto };

const QUICK_ACTIONS: readonly Extract<PaletteEntry, { kind: 'action' }>[] = [
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'quick-create',
    label: 'Quick Create Card',
    subtitle: 'Create a card on any board right away',
    icon: 'add_box',
    keywords: 'quick create card add issue task',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'create-project',
    label: 'Create New Project',
    subtitle: 'Start a new board or folder workspace',
    icon: 'create_new_folder',
    keywords: 'create new project board workspace',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'go-work',
    label: 'Go to Your Work',
    subtitle: 'Open your cross-project work hub',
    icon: 'home_work',
    keywords: 'your work home overview recent boards',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'go-projects',
    label: 'Go to Projects',
    subtitle: 'Browse all folders and boards',
    icon: 'view_kanban',
    keywords: 'projects boards folders directory hub',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'go-focus',
    label: 'Go to My Focus',
    subtitle: 'Open cross-board focus workbench',
    icon: 'center_focus_strong',
    keywords: 'focus workbench overdue due today assigned',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'theme-light',
    label: 'Switch Theme: Light',
    subtitle: 'Use crisp light surface palette',
    icon: 'light_mode',
    keywords: 'theme light appearance bright mode',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'theme-dark',
    label: 'Switch Theme: Dark',
    subtitle: 'Use low-glare dark surface palette',
    icon: 'dark_mode',
    keywords: 'theme dark night appearance mode',
  },
  {
    kind: 'action',
    section: 'Quick Actions',
    id: 'theme-system',
    label: 'Switch Theme: System',
    subtitle: 'Follow operating system theme preference',
    icon: 'brightness_auto',
    keywords: 'theme system auto os appearance mode',
  },
];

type ActionEntry = Extract<PaletteEntry, { kind: 'action' }>;

function extractActiveBoardId(url: string): string | null {
  const match = /^\/boards\/([0-9a-fA-F-]{36})\b/.exec(url);
  return match ? match[1] : null;
}

/** Global Spotlight search & command palette for Slide boards, cards, and quick navigation. */
@Component({
  selector: 'app-command-palette-dialog',
  host: {
    '(keydown.escape)': 'onHostEscape($event)',
  },
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatDividerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatListModule,
    MatProgressSpinnerModule,
    MatSelectModule,
  ],
  templateUrl: './command-palette-dialog.component.html',
  styleUrl: './command-palette-dialog.component.scss',
})
export class CommandPaletteDialogComponent implements OnInit {
  private readonly hostRef = inject(ElementRef<HTMLElement>);
  private readonly workspaceQueryService = inject(WorkspaceQueryService);
  private readonly boardService = inject(BoardService);
  private readonly cardService = inject(CardService);
  private readonly offlineOutboxService = inject(OfflineOutboxService);
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly themeService = inject(ThemeService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly dialogRef = inject(MatDialogRef<CommandPaletteDialogComponent>);

  protected readonly searchTrigger$ = new Subject<string>();
  protected readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');
  protected readonly quickTitleInput = viewChild<ElementRef<HTMLInputElement>>('quickTitleInput');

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
    const q = this.query().trim().toLowerCase();
    const res = this.searchResult();
    const allActions: ActionEntry[] = [];

    const activeTimer = this.timeTrackingService.activeTimer();
    if (activeTimer) {
      allActions.push({
        kind: 'action',
        section: 'Quick Actions',
        id: 'stop-timer',
        label: `Stop Timer (${activeTimer.cardKey})`,
        subtitle: activeTimer.cardTitle,
        icon: 'stop_circle',
        keywords: 'stop timer pause running tracking time',
      });
    }

    const activeBoardId = extractActiveBoardId(this.router.url);
    if (activeBoardId) {
      allActions.push(
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-board',
          label: 'Switch View: Board',
          subtitle: 'Open Kanban columns on this project',
          icon: 'view_kanban',
          keywords: 'switch view board kanban columns',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-list',
          label: 'Switch View: List',
          subtitle: 'Open tabular spreadsheet view',
          icon: 'table_rows',
          keywords: 'switch view list table spreadsheet',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-calendar',
          label: 'Switch View: Calendar',
          subtitle: 'Open schedule calendar view',
          icon: 'calendar_month',
          keywords: 'switch view calendar schedule due dates',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-analytics',
          label: 'Switch View: Analytics',
          subtitle: 'Open CFD, cycle time, and throughput analytics',
          icon: 'insights',
          keywords: 'switch view analytics metrics cfd cycle time',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-tree',
          label: 'Switch View: Backlog / Tree',
          subtitle: 'Open Epic hierarchy & backlog tree view',
          icon: 'account_tree',
          keywords: 'switch view backlog tree hierarchy epics',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'view-timeline',
          label: 'Switch View: Timeline / Gantt',
          subtitle: 'Open schedule timeline, Epics & dependency graph',
          icon: 'view_timeline',
          keywords: 'switch view timeline gantt schedule dependencies',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'toggle-density',
          label: 'Toggle Card Density',
          subtitle: 'Cycle compact / comfortable / detailed card density',
          icon: 'density_medium',
          keywords: 'density compact detailed comfortable layout',
        },
        {
          kind: 'action',
          section: 'Quick Actions',
          id: 'open-shortcuts',
          label: 'Keyboard Shortcuts',
          subtitle: 'View board navigation and triage shortcuts',
          icon: 'keyboard',
          keywords: 'keyboard shortcuts hotkeys help',
        },
      );
    }

    allActions.push(...QUICK_ACTIONS);

    const actions = q
      ? allActions.filter(
          (a) =>
            a.label.toLowerCase().includes(q) ||
            a.subtitle.toLowerCase().includes(q) ||
            a.keywords.includes(q),
        )
      : allActions.slice(0, activeTimer ? 6 : 5);

    const list: PaletteEntry[] = [...actions];
    for (const board of res.boards) {
      list.push({ kind: 'board', section: 'Projects & Boards', board });
    }
    for (const card of res.cards) {
      list.push({ kind: 'card', section: 'Cards', card });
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
          this.selectedIndex.set(0);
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

  protected clearSearch(): void {
    this.query.set('');
    this.searchTrigger$.next('');
    this.searchInput()?.nativeElement.focus();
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
      this.scrollActiveIntoView();
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.selectedIndex.update((i) => (i - 1 + total) % total);
      this.scrollActiveIntoView();
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const target = this.entries()[this.selectedIndex()];
      if (target) {
        this.activateEntry(target);
      }
    }
  }

  private scrollActiveIntoView(): void {
    setTimeout(() => {
      const activeEl = this.hostRef.nativeElement.querySelector(
        '.result-item.active',
      ) as HTMLElement | null;
      if (typeof activeEl?.scrollIntoView === 'function') {
        activeEl.scrollIntoView({ block: 'nearest' });
      }
    });
  }

  protected activateEntry(entry: PaletteEntry): void {
    if (entry.kind === 'action') {
      if (entry.id === 'go-focus') {
        this.dialogRef.close();
        void this.router.navigate(['/focus']);
      } else if (entry.id === 'go-work') {
        this.dialogRef.close();
        void this.router.navigate(['/boards']);
      } else if (entry.id === 'go-projects') {
        this.dialogRef.close();
        void this.router.navigate(['/projects']);
      } else if (entry.id === 'quick-create') {
        this.openQuickCreate();
      } else if (entry.id === 'stop-timer') {
        const timer = this.timeTrackingService.activeTimer();
        this.dialogRef.close();
        if (timer) {
          this.timeTrackingService.stopTimer(timer.boardId, timer.cardId, timer.entryId).subscribe({
            next: () =>
              this.snackBar.open(`Stopped timer on ${timer.cardKey}`, 'Close', { duration: 2500 }),
            error: (err) =>
              this.snackBar.open(apiErrorMessage(err, 'Unable to stop timer.'), 'Close', {
                duration: 3500,
              }),
          });
        }
      } else if (
        entry.id === 'theme-light' ||
        entry.id === 'theme-dark' ||
        entry.id === 'theme-system'
      ) {
        const mode: ThemeMode =
          entry.id === 'theme-light' ? 'light' : entry.id === 'theme-dark' ? 'dark' : 'system';
        this.themeService.setMode(mode);
        this.dialogRef.close();
        this.snackBar.open(`Theme switched to ${mode}`, 'Close', { duration: 2000 });
      } else if (entry.id === 'create-project') {
        this.dialogRef.close();
        void import('../../boards/board-dialog/board-dialog.component').then(
          ({ BoardDialogComponent }) => {
            const ref = this.dialog.open(BoardDialogComponent, {
              width: '540px',
              maxWidth: '95vw',
              data: { folders: [] },
            });
            ref.afterClosed().subscribe((created?: BoardSummaryDto) => {
              if (created?.id) {
                void this.router.navigate(['/boards', created.id]);
              }
            });
          },
        );
      } else if (entry.id.startsWith('view-')) {
        const view = entry.id.replace('view-', '');
        const boardId = extractActiveBoardId(this.router.url);
        this.dialogRef.close();
        if (boardId) {
          void this.router.navigate(['/boards', boardId], {
            queryParams: { view },
            queryParamsHandling: 'merge',
          });
        }
      } else if (entry.id === 'toggle-density') {
        const boardId = extractActiveBoardId(this.router.url);
        const currentUrl = this.router.url;
        const densityMatch = /[?&]density=(\w+)/.exec(currentUrl);
        const currentDensity = densityMatch?.[1] ?? 'comfortable';
        const nextDensity =
          currentDensity === 'comfortable'
            ? 'compact'
            : currentDensity === 'compact'
              ? 'detailed'
              : 'comfortable';
        this.dialogRef.close();
        if (boardId) {
          void this.router.navigate(['/boards', boardId], {
            queryParams: { density: nextDensity === 'comfortable' ? null : nextDensity },
            queryParamsHandling: 'merge',
          });
        }
      } else if (entry.id === 'open-shortcuts') {
        this.dialogRef.close();
        void import('../../boards/shortcuts-help-dialog/shortcuts-help-dialog.component').then(
          ({ ShortcutsHelpDialogComponent }) => {
            this.dialog.open(ShortcutsHelpDialogComponent, {
              width: '520px',
              maxWidth: '95vw',
            });
          },
        );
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
    (this.dialogRef as { disableClose?: boolean }).disableClose = true;
    const activeBoardId = extractActiveBoardId(this.router.url);
    if (activeBoardId) {
      this.selectedBoardId.set(activeBoardId);
    }
    setTimeout(() => this.quickTitleInput()?.nativeElement.focus());

    this.boardService.listBoards(false).subscribe({
      next: (boards) => {
        this.quickBoards.set(boards);
        if (boards.length === 0) {
          return;
        }
        const currentSelected = this.selectedBoardId();
        if (!currentSelected || !boards.some((b) => b.id === currentSelected)) {
          this.selectedBoardId.set(boards[0].id);
        }
      },
    });
  }

  protected exitQuickCreate(): void {
    this.quickCreateOpen.set(false);
    (this.dialogRef as { disableClose?: boolean }).disableClose = false;
    setTimeout(() => this.searchInput()?.nativeElement.focus());
  }

  protected onQuickCreateEscape(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.exitQuickCreate();
  }

  protected onHostEscape(event: Event): void {
    if (this.quickCreateOpen()) {
      this.onQuickCreateEscape(event);
    }
  }

  protected submitQuickCreate(): void {
    const boardId = this.selectedBoardId();
    const title = this.quickCardTitle().trim();
    if (!boardId || !title || this.quickCreating()) {
      return;
    }

    const queueOffline = (columnId: string): void => {
      this.offlineOutboxService.enqueueCreateCard(boardId, { columnId, title });
      this.quickCreating.set(false);
      this.dialogRef.close();
      this.snackBar.open('Offline — queued card to sync when reconnected.', 'Close', {
        duration: 4000,
      });
    };

    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      const snapshot = this.offlineOutboxService.getBoardSnapshot(boardId);
      const fallbackColId = snapshot?.board.columns[0]?.id;
      if (fallbackColId) {
        queueOffline(fallbackColId);
        return;
      }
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
            const status = (err as { status?: number } | null)?.status;
            if (status === 0 || (typeof navigator !== 'undefined' && navigator.onLine === false)) {
              queueOffline(targetCol.id);
              return;
            }
            this.quickCreating.set(false);
            this.snackBar.open(apiErrorMessage(err, 'Unable to create card.'), 'Close', {
              duration: 3500,
            });
          },
        });
      },
      error: (err) => {
        const status = (err as { status?: number } | null)?.status;
        if (status === 0) {
          const snapshot = this.offlineOutboxService.getBoardSnapshot(boardId);
          const fallbackColId = snapshot?.board.columns[0]?.id;
          if (fallbackColId) {
            queueOffline(fallbackColId);
            return;
          }
        }
        this.quickCreating.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to load board columns.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }
}
