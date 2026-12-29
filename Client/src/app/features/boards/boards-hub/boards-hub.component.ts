import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, OnInit, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatChipsModule } from '@angular/material/chips';
import { MatDialog } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, ParamMap, Router, RouterLink, convertToParamMap } from '@angular/router';
import { EMPTY, catchError, of } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  navigateWithQueryParams,
  paramMapToRecord,
  readEnumParam,
  serializeQueryParams,
} from '../../../core/utils/url-query-sync';
import {
  BoardDetailDto,
  BoardFolderDto,
  BoardRoles,
  BoardSummaryDto,
  CardPriority,
  FocusCardPreviewDto,
} from '../../../core/models/board.models';
import { FocusCardItemDto, MyFocusResponseDto } from '../../../core/models/workspace.models';
import { BoardService } from '../../../core/services/board/board.service';
import { OfflineOutboxService } from '../../../core/services/offline-outbox/offline-outbox.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { BoardDialogComponent } from '../board-dialog/board-dialog.component';
import { BoardJsonImportDialogComponent } from '../board-json-import-dialog/board-json-import-dialog.component';
import { BoardTemplatePickerDialogComponent } from '../board-template-picker-dialog/board-template-picker-dialog.component';
import { FolderDialogComponent } from '../folder-dialog/folder-dialog.component';

type HubTab = 'work' | 'projects';
type HubFilter = 'all' | 'starred' | 'owned' | 'shared' | 'archived';

const HUB_TABS: readonly HubTab[] = ['work', 'projects'];
const HUB_FILTERS: readonly HubFilter[] = ['all', 'starred', 'owned', 'shared', 'archived'];

interface FolderGroup {
  readonly folder: BoardFolderDto;
  readonly boards: readonly BoardSummaryDto[];
}

export interface WorkItemPreviewRow {
  readonly cardId: string;
  readonly boardId: string;
  readonly boardTitle: string;
  readonly boardAccentColor: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnTitle: string;
  readonly priority: CardPriority;
  readonly dueDate: string | null;
  readonly isOverdue: boolean;
}

const PRIORITY_NAMES: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

@Component({
  selector: 'app-boards-hub',
  imports: [
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatChipsModule,
    MatDividerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatListModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTabsModule,
    MatTooltipModule,
  ],
  templateUrl: './boards-hub.component.html',
  styleUrl: './boards-hub.component.scss',
})
export class BoardsHubComponent implements OnInit {
  private readonly boardService = inject(BoardService);
  private readonly offlineOutboxService = inject(OfflineOutboxService, { optional: true });
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly workspaceQueryService = inject(WorkspaceQueryService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly queryParamMap = toSignal(this.route.queryParamMap ?? EMPTY, {
    initialValue: this.route.snapshot?.queryParamMap ?? convertToParamMap({}),
  });
  private readonly routeData = toSignal(this.route.data ?? EMPTY, {
    initialValue: this.route.snapshot?.data ?? {},
  });
  private isHydratingFromRoute = false;
  private initialized = false;
  private pendingQuerySignature: string | null = null;
  private prevTab: HubTab = 'work';
  private pendingQuickCaptureHandled = false;

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly routeMode = signal<HubTab>('work');
  protected readonly activeHubTab = signal<HubTab>('work');
  protected readonly searchQuery = signal('');
  protected readonly activeFilter = signal<HubFilter>('all');

  protected readonly folders = signal<BoardFolderDto[]>([]);
  protected readonly activeBoards = signal<BoardSummaryDto[]>([]);
  protected readonly archivedBoards = signal<BoardSummaryDto[]>([]);
  protected readonly focusCards = signal<FocusCardPreviewDto[]>([]);
  protected readonly myFocus = signal<MyFocusResponseDto | null>(null);

  constructor() {
    effect(() => {
      const data = this.routeData();
      const qMap = this.queryParamMap();

      untracked(() => {
        if (!this.initialized) {
          return;
        }

        const mode: HubTab = data?.['mode'] === 'projects' ? 'projects' : 'work';
        const modeChanged = mode !== this.routeMode();
        if (modeChanged) {
          this.routeMode.set(mode);
        }

        const incomingSig = serializeQueryParams(paramMapToRecord(qMap));
        if (this.pendingQuerySignature !== null && !modeChanged) {
          if (incomingSig === this.pendingQuerySignature) {
            this.pendingQuerySignature = null;
          }
          return;
        }

        if (modeChanged || incomingSig !== serializeQueryParams(this.buildUrlQueryParams())) {
          this.pendingQuerySignature = null;
          this.hydrateFromQueryParams(qMap, mode);
          this.prevTab = this.activeHubTab();
          if (this.activeFilter() === 'archived') {
            this.loadArchivedBoards();
          }
        }
      });
    });

    effect(() => {
      if (!this.initialized || this.isHydratingFromRoute) {
        return;
      }

      const nextParams = this.buildUrlQueryParams();
      const nextTab = this.activeHubTab();
      const nextSig = serializeQueryParams(nextParams);
      const currentSig = serializeQueryParams(
        paramMapToRecord(untracked(() => this.queryParamMap())),
      );
      if (nextSig === currentSig || nextSig === this.pendingQuerySignature) {
        this.prevTab = nextTab;
        return;
      }

      const pushHistory = nextTab !== this.prevTab;
      this.prevTab = nextTab;
      this.pendingQuerySignature = nextSig;
      void navigateWithQueryParams(this.router, this.route, nextParams, !pushHistory).then(() => {
        if (this.pendingQuerySignature === nextSig) {
          this.pendingQuerySignature = null;
        }
      });
    });
  }

  protected readonly recentBoards = computed(() =>
    [...this.activeBoards()]
      .sort((a, b) => Date.parse(b.updatedAt || '0') - Date.parse(a.updatedAt || '0'))
      .slice(0, 4),
  );

  protected readonly starredQuickBoards = computed(() =>
    this.activeBoards().filter((b) => b.isFavorite),
  );

  protected readonly filteredBoards = computed(() => {
    const query = this.searchQuery().trim().toLowerCase();
    const filter = this.activeFilter();
    const source = filter === 'archived' ? this.archivedBoards() : this.activeBoards();

    return source.filter((board) => {
      if (filter === 'starred' && !board.isFavorite) {
        return false;
      }
      if (filter === 'owned' && board.role !== BoardRoles.Owner) {
        return false;
      }
      if (filter === 'shared' && !board.isSharedWithMe) {
        return false;
      }
      if (!query) {
        return true;
      }
      return (
        board.title.toLowerCase().includes(query) ||
        board.keyPrefix.toLowerCase().includes(query) ||
        (board.description?.toLowerCase().includes(query) ?? false)
      );
    });
  });

  protected readonly starredBoards = computed(() => {
    if (this.activeFilter() === 'archived' || this.activeFilter() === 'starred') {
      return [];
    }
    return this.filteredBoards().filter((b) => b.isFavorite);
  });

  protected readonly folderGroups = computed<FolderGroup[]>(() => {
    if (this.activeFilter() !== 'all') {
      return [];
    }
    const boards = this.filteredBoards();
    return this.folders().map((folder) => ({
      folder,
      boards: boards.filter((b) => b.folderId === folder.id),
    }));
  });

  protected readonly ungroupedBoards = computed(() => {
    const boards = this.filteredBoards();
    if (this.activeFilter() !== 'all' || this.folders().length === 0) {
      return boards;
    }
    const folderIds = new Set(this.folders().map((f) => f.id));
    return boards.filter((b) => !b.folderId || !folderIds.has(b.folderId));
  });

  protected readonly assignedWorkRows = computed<{
    overdue: WorkItemPreviewRow[];
    upcoming: WorkItemPreviewRow[];
    total: number;
  }>(() => {
    const detail = this.myFocus();
    if (detail) {
      const mapDetail = (item: FocusCardItemDto, isOverdue: boolean): WorkItemPreviewRow => ({
        cardId: item.cardId,
        boardId: item.boardId,
        boardTitle: item.boardTitle,
        boardAccentColor: item.boardAccentColor,
        cardKey: item.cardKey,
        title: item.title,
        columnTitle: item.columnTitle,
        priority: item.priority,
        dueDate: item.dueDate,
        isOverdue,
      });
      const overdue = detail.overdue.map((item) => mapDetail(item, true));
      const upcoming = [...detail.dueToday, ...detail.upcoming, ...detail.inProgressAndOther].map(
        (item) => mapDetail(item, false),
      );
      return {
        overdue,
        upcoming,
        total: overdue.length + upcoming.length,
      };
    }

    const fallback = this.focusCards();
    const overdue = fallback.filter((fc) => fc.isOverdue);
    const upcoming = fallback.filter((fc) => !fc.isOverdue);
    return {
      overdue,
      upcoming,
      total: fallback.length,
    };
  });

  ngOnInit(): void {
    const initialMode: HubTab =
      this.route.snapshot?.data?.['mode'] === 'projects' ? 'projects' : 'work';
    this.routeMode.set(initialMode);
    this.hydrateFromQueryParams(this.route.snapshot?.queryParamMap, initialMode);
    this.prevTab = this.activeHubTab();
    this.initialized = true;
    if (this.activeFilter() === 'archived') {
      this.loadArchivedBoards();
    }
    this.loadHub();
  }

  protected setHubTab(tab: HubTab): void {
    this.activeHubTab.set(tab);
  }

  protected setFilter(filter: HubFilter): void {
    this.activeFilter.set(filter);
    if (filter === 'archived') {
      this.loadArchivedBoards();
    }
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_NAMES[priority] ?? 'None';
  }

  protected loadHub(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.boardService.getHub().subscribe({
      next: (hub) => {
        this.folders.set([...hub.folders]);
        this.activeBoards.set([...hub.boards]);
        this.focusCards.set([...hub.focusCards]);
        this.loading.set(false);
        this.handlePwaLaunchParams(hub.boards);
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load projects.'));
      },
    });

    this.workspaceQueryService
      .getMyFocus()
      .pipe(catchError(() => of(null)))
      .subscribe((focus) => {
        if (focus) {
          this.myFocus.set(focus);
          this.timeTrackingService.setActiveTimerSnapshot(focus.activeTimer);
        }
      });
  }

  private handlePwaLaunchParams(boards: readonly BoardSummaryDto[]): void {
    if (this.pendingQuickCaptureHandled) {
      return;
    }
    const qMap = this.route.snapshot?.queryParamMap;
    if (!qMap) {
      return;
    }
    const quickCreate = qMap.get('quickCreate') === '1';
    const shareTitle = qMap.get('shareTitle')?.trim() ?? '';
    const shareText = qMap.get('shareText')?.trim() ?? '';
    const shareUrl = qMap.get('shareUrl')?.trim() ?? '';
    if (!quickCreate && !shareTitle && !shareText && !shareUrl) {
      return;
    }

    this.pendingQuickCaptureHandled = true;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        quickCreate: null,
        shareTitle: null,
        shareText: null,
        shareUrl: null,
      },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });

    const targetBoard = boards[0];
    if (!targetBoard) {
      this.openCreateBoard();
      return;
    }

    const combinedTitle = shareTitle || shareText.slice(0, 120) || 'Quick captured card';
    const descParts = [shareText, shareUrl].filter((p) => p.length > 0 && p !== combinedTitle);
    const descriptionMarkdown = descParts.length > 0 ? descParts.join('\n\n') : null;

    if (shareTitle || shareText || shareUrl) {
      this.boardService.getBoard(targetBoard.id, false).subscribe({
        next: (detail) => {
          const firstCol = detail.columns[0];
          if (!firstCol) {
            return;
          }
          void import('../create-card-dialog/create-card-dialog.component').then(
            ({ CreateCardDialogComponent }) => {
              const ref = this.dialog.open(CreateCardDialogComponent, {
                width: '560px',
                maxWidth: '95vw',
                data: {
                  board: detail,
                  defaultColumnId: firstCol.id,
                  initialTitle: combinedTitle,
                  initialDescription: descriptionMarkdown,
                },
              });
              ref.afterClosed().subscribe((created?: { cardKey?: string }) => {
                if (created?.cardKey) {
                  void this.router.navigate(['/boards', targetBoard.id, 'cards', created.cardKey]);
                }
              });
            },
          );
        },
        error: () => {
          const snapshot = this.offlineOutboxService?.getBoardSnapshot(targetBoard.id);
          const colId = snapshot?.board.columns[0]?.id;
          if (colId) {
            this.offlineOutboxService?.enqueueCreateCard(targetBoard.id, {
              columnId: colId,
              title: combinedTitle,
              descriptionMarkdown,
            });
            this.snackBar.open('Offline — queued shared card to sync later.', 'Close', {
              duration: 4000,
            });
          }
        },
      });
      return;
    }

    void import('../../command-palette/command-palette-dialog/command-palette-dialog.component').then(
      ({ CommandPaletteDialogComponent }) => {
        const ref = this.dialog.open(CommandPaletteDialogComponent, {
          width: '640px',
          maxWidth: '95vw',
          panelClass: 'command-palette-panel',
        });
        const comp = ref.componentInstance as unknown as { openQuickCreate?: () => void };
        setTimeout(() => comp?.openQuickCreate?.());
      },
    );
  }

  protected openCreateBoard(defaultFolderId: string | null = null): void {
    const ref = this.dialog.open(BoardDialogComponent, {
      width: '540px',
      maxWidth: '95vw',
      data: {
        folders: this.folders(),
        defaultFolderId,
      },
    });

    ref.afterClosed().subscribe((created?: BoardDetailDto) => {
      if (created?.id) {
        void this.router.navigate(['/boards', created.id]);
      }
    });
  }

  protected openCreateFromTemplate(defaultFolderId: string | null = null): void {
    const ref = this.dialog.open(BoardTemplatePickerDialogComponent, {
      width: '680px',
      maxWidth: '95vw',
      data: {
        folders: this.folders(),
        defaultFolderId,
      },
    });

    ref.afterClosed().subscribe((created?: BoardDetailDto) => {
      if (created?.id) {
        void this.router.navigate(['/boards', created.id]);
      }
    });
  }

  protected openImportJsonBoard(defaultFolderId: string | null = null): void {
    const ref = this.dialog.open(BoardJsonImportDialogComponent, {
      width: '640px',
      maxWidth: '95vw',
      data: {
        folders: this.folders(),
        defaultFolderId,
      },
    });

    ref.afterClosed().subscribe((created?: BoardDetailDto) => {
      if (created?.id) {
        void this.router.navigate(['/boards', created.id]);
      }
    });
  }

  protected openEditBoard(board: BoardSummaryDto): void {
    const ref = this.dialog.open(BoardDialogComponent, {
      width: '540px',
      maxWidth: '95vw',
      data: {
        board,
        folders: this.folders(),
      },
    });

    ref.afterClosed().subscribe((updated?: BoardSummaryDto) => {
      if (updated) {
        this.loadHub();
      }
    });
  }

  protected openCreateFolder(): void {
    const ref = this.dialog.open(FolderDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: null,
    });

    ref.afterClosed().subscribe((created?: BoardFolderDto) => {
      if (created) {
        this.activeHubTab.set('projects');
        this.activeFilter.set('all');
        this.loadHub();
      }
    });
  }

  protected openEditFolder(folder: BoardFolderDto): void {
    const ref = this.dialog.open(FolderDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: { folder },
    });

    ref.afterClosed().subscribe((updated?: BoardFolderDto) => {
      if (updated) {
        this.loadHub();
      }
    });
  }

  protected deleteFolder(folder: BoardFolderDto): void {
    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: 'Delete Folder',
        message: `Remove folder "${folder.name}"? Projects inside will stay intact as ungrouped projects.`,
        confirmText: 'Delete Folder',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteFolder(folder.id).subscribe({
        next: () => {
          this.loadHub();
          this.snackBar.open(`Deleted folder "${folder.name}"`, 'Close', { duration: 2500 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete folder.'), 'Close', {
            duration: 4000,
          }),
      });
    });
  }

  protected toggleFavorite(board: BoardSummaryDto, event: Event): void {
    event.preventDefault();
    event.stopPropagation();

    const nextFav = !board.isFavorite;
    this.boardService.updatePreferences(board.id, { isFavorite: nextFav }).subscribe({
      next: (updated) => {
        this.activeBoards.update((list) => list.map((b) => (b.id === updated.id ? updated : b)));
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to update favorite.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected moveBoardToFolder(board: BoardSummaryDto, folderId: string | null): void {
    this.boardService
      .updatePreferences(board.id, {
        folderId,
        clearFolder: folderId === null,
      })
      .subscribe({
        next: (updated) => {
          this.activeBoards.update((list) => list.map((b) => (b.id === updated.id ? updated : b)));
          this.snackBar.open('Updated project folder', 'Close', { duration: 2000 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move project to folder.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected archiveBoard(board: BoardSummaryDto): void {
    this.boardService.archiveBoard(board.id).subscribe({
      next: () => {
        this.loadHub();
        const ref = this.snackBar.open(`Archived "${board.title}"`, 'Undo', { duration: 5000 });
        ref.onAction().subscribe(() => {
          this.restoreBoard(board);
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive project.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected restoreBoard(board: BoardSummaryDto): void {
    this.boardService.restoreBoard(board.id).subscribe({
      next: () => {
        this.loadHub();
        if (this.activeFilter() === 'archived') {
          this.loadArchivedBoards();
        }
        this.snackBar.open(`Restored "${board.title}"`, 'Close', { duration: 2500 });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to restore project.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected deleteBoardPermanently(board: BoardSummaryDto): void {
    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '420px',
      data: {
        title: `Delete "${board.title}"?`,
        message:
          'Permanently delete this project and all boards, statuses, work items, checklists, and comments? This cannot be undone.',
        confirmText: 'Delete Permanently',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteBoardPermanently(board.id).subscribe({
        next: () => {
          this.loadHub();
          if (this.activeFilter() === 'archived') {
            this.loadArchivedBoards();
          }
          this.snackBar.open(`Deleted "${board.title}"`, 'Close', { duration: 2500 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete project.'), 'Close', {
            duration: 3500,
          }),
      });
    });
  }

  protected isOwner(board: BoardSummaryDto): boolean {
    return board.role === BoardRoles.Owner;
  }

  private loadArchivedBoards(): void {
    this.boardService.listBoards(true).subscribe({
      next: (all) => {
        this.archivedBoards.set(all.filter((b) => b.isArchived));
      },
      error: (err) =>
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load archived projects.')),
    });
  }

  private hydrateFromQueryParams(qMap: ParamMap | null | undefined, defaultTab: HubTab): void {
    this.isHydratingFromRoute = true;
    try {
      this.activeHubTab.set(readEnumParam(qMap, 'tab', HUB_TABS, defaultTab));
      this.activeFilter.set(readEnumParam(qMap, 'filter', HUB_FILTERS, 'all'));
      this.searchQuery.set(qMap?.get('q') ?? '');
    } finally {
      this.isHydratingFromRoute = false;
    }
  }

  private buildUrlQueryParams(): Record<string, string> {
    const params: Record<string, string> = {};
    if (this.activeHubTab() !== this.routeMode()) {
      params['tab'] = this.activeHubTab();
    }
    if (this.activeFilter() !== 'all') {
      params['filter'] = this.activeFilter();
    }
    const query = this.searchQuery().trim();
    if (query) {
      params['q'] = query;
    }
    return params;
  }
}
