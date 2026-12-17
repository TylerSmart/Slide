import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardDetailDto,
  BoardFolderDto,
  BoardRoles,
  BoardSummaryDto,
  FocusCardPreviewDto,
} from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { BoardDialogComponent } from '../board-dialog/board-dialog.component';
import { BoardJsonImportDialogComponent } from '../board-json-import-dialog/board-json-import-dialog.component';
import { BoardTemplatePickerDialogComponent } from '../board-template-picker-dialog/board-template-picker-dialog.component';
import { FolderDialogComponent } from '../folder-dialog/folder-dialog.component';

type HubFilter = 'all' | 'starred' | 'owned' | 'shared' | 'archived';

interface FolderGroup {
  readonly folder: BoardFolderDto;
  readonly boards: readonly BoardSummaryDto[];
}

@Component({
  selector: 'app-boards-hub',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
  ],
  templateUrl: './boards-hub.component.html',
  styleUrl: './boards-hub.component.scss',
})
export class BoardsHubComponent implements OnInit {
  private readonly boardService = inject(BoardService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly searchQuery = signal('');
  protected readonly activeFilter = signal<HubFilter>('all');

  protected readonly folders = signal<BoardFolderDto[]>([]);
  protected readonly activeBoards = signal<BoardSummaryDto[]>([]);
  protected readonly archivedBoards = signal<BoardSummaryDto[]>([]);
  protected readonly focusCards = signal<FocusCardPreviewDto[]>([]);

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

  ngOnInit(): void {
    this.loadHub();
  }

  protected setFilter(filter: HubFilter): void {
    this.activeFilter.set(filter);
    if (filter === 'archived') {
      this.loadArchivedBoards();
    }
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
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load boards.'));
      },
    });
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
        message: `Remove folder "${folder.name}"? Boards inside will stay intact as ungrouped boards.`,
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
          this.snackBar.open('Updated board folder', 'Close', { duration: 2000 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move board to folder.'), 'Close', {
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
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive board.'), 'Close', {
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
        this.snackBar.open(apiErrorMessage(err, 'Unable to restore board.'), 'Close', {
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
          'Permanently delete this board and all columns, swimlanes, cards, checklists, and comments? This cannot be undone.',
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
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete board.'), 'Close', {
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
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load archived boards.')),
    });
  }
}
