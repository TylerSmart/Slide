import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { DatePipe } from '@angular/common';
import { DestroyRef, Component, OnInit, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { debounceTime, fromEvent, switchMap } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardBackgroundTypes,
  BoardColumnDto,
  BoardDetailDto,
  BoardLabelDto,
  BoardRoles,
  BoardSwimlaneDto,
  BulkCardActionTypes,
  CardDensities,
  CardDensity,
  CardPriorities,
  CardPriority,
  ColumnStages,
  CustomFieldTypes,
  SavedBoardViewDto,
} from '../../../core/models/board.models';
import {
  BulkCardActionRequest,
  CardDetailDto,
  CardSummaryDto,
} from '../../../core/models/card.models';
import { BoardFilterPreset } from '../../../core/models/workspace.models';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardService } from '../../../core/services/board/board.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { SavedViewService } from '../../../core/services/saved-view/saved-view.service';
import { TemplateService } from '../../../core/services/template/template.service';
import { formatDurationSeconds } from '../../../core/services/time-tracking/time-tracking.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import {
  BoardAutomationDialogComponent,
  BoardAutomationDialogResult,
} from '../board-automation-dialog/board-automation-dialog.component';
import { BoardAnalyticsViewComponent } from '../board-analytics-view/board-analytics-view.component';
import { BoardCalendarViewComponent } from '../board-calendar-view/board-calendar-view.component';
import { BoardDialogComponent } from '../board-dialog/board-dialog.component';
import { BoardListViewComponent } from '../board-list-view/board-list-view.component';
import {
  BoardPortabilityDialogComponent,
  BoardPortabilityDialogResult,
} from '../board-portability-dialog/board-portability-dialog.component';
import { BoardShareDialogComponent } from '../board-share-dialog/board-share-dialog.component';
import { CardDetailDrawerComponent } from '../card-detail-drawer/card-detail-drawer.component';
import { ColumnDialogComponent } from '../column-dialog/column-dialog.component';
import { CustomFieldManagerDialogComponent } from '../custom-field-manager-dialog/custom-field-manager-dialog.component';
import { LabelManagerDialogComponent } from '../label-manager-dialog/label-manager-dialog.component';
import { ShortcutsHelpDialogComponent } from '../shortcuts-help-dialog/shortcuts-help-dialog.component';
import { SwimlaneDialogComponent } from '../swimlane-dialog/swimlane-dialog.component';

export type GroupByMode = 'none' | 'custom' | 'priority' | 'assignee' | 'label';
export type BoardViewMode = 'board' | 'list' | 'calendar' | 'analytics';
export type DueFilterState = 'all' | 'overdue' | 'dueSoon' | 'unscheduled';

interface DropTargetData {
  readonly columnId: string;
  readonly swimlaneId: string | null;
  readonly dynamicValue?: string | number | null;
}

interface SwimlaneRowView {
  readonly id: string;
  readonly title: string;
  readonly color: string | null;
  readonly swimlaneId: string | null;
  readonly dynamicValue?: string | number | null;
  readonly isCustom: boolean;
  readonly customLane?: BoardSwimlaneDto;
}

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

const PRIORITY_COLORS: Record<CardPriority, string> = {
  0: '#94a3b8',
  1: '#0ea5e9',
  2: '#d97706',
  3: '#ea580c',
  4: '#dc2626',
};

@Component({
  selector: 'app-board-workspace',
  imports: [
    DatePipe,
    RouterLink,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTooltipModule,
    CardDetailDrawerComponent,
    BoardListViewComponent,
    BoardCalendarViewComponent,
    BoardAnalyticsViewComponent,
  ],
  templateUrl: './board-workspace.component.html',
  styleUrl: './board-workspace.component.scss',
})
export class BoardWorkspaceComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly boardService = inject(BoardService);
  private readonly boardRealtimeService = inject(BoardRealtimeService);
  private readonly cardCollaborationService = inject(CardCollaborationService);
  private readonly cardService = inject(CardService);
  private readonly savedViewService = inject(SavedViewService);
  private readonly templateService = inject(TemplateService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  private readonly paramMap = toSignal(this.route.paramMap);
  private loadedBoardId: string | null = null;
  private loadedCardKey: string | null = null;

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly board = signal<BoardDetailDto | null>(null);
  protected readonly activeCard = signal<CardDetailDto | null>(null);
  protected readonly presenceUsers = this.boardRealtimeService.presence;
  protected readonly coverThumbUrls = signal<Record<string, string>>({});

  protected readonly viewMode = signal<BoardViewMode>('board');
  protected readonly searchQuery = signal('');
  protected readonly filterPriority = signal<CardPriority | null>(null);
  protected readonly filterLabelId = signal<string | null>(null);
  protected readonly filterAssigneeId = signal<string | null>(null);
  protected readonly filterDueState = signal<DueFilterState>('all');
  protected readonly showSaveViewComposer = signal(false);
  protected readonly newSavedViewName = signal('');
  protected readonly newSavedViewShared = signal(false);
  protected readonly savedViewBusy = signal(false);

  protected readonly selectionMode = signal(false);
  protected readonly selectedCardIds = signal<ReadonlySet<string>>(new Set());
  protected readonly bulkBusy = signal(false);

  protected readonly groupBy = signal<GroupByMode>('none');
  protected readonly density = signal<CardDensity>(CardDensities.Comfortable);
  protected readonly mobileActiveColumnId = signal<string | null>(null);

  protected readonly showArchivePanel = signal(false);
  protected readonly archivedCards = signal<CardSummaryDto[]>([]);
  protected readonly quickAddTargetKey = signal<string | null>(null);
  protected readonly quickAddTitle = signal('');
  protected readonly quickAddBusy = signal(false);

  protected readonly cardDensityConstants = CardDensities;
  protected readonly columnStageConstants = ColumnStages;
  protected readonly cardPriorityConstants = CardPriorities;

  protected readonly canEdit = computed(() => {
    const role = this.board()?.role;
    return role === BoardRoles.Owner || role === BoardRoles.Editor;
  });

  protected readonly isOwner = computed(() => this.board()?.role === BoardRoles.Owner);

  protected readonly backgroundClass = computed(() => {
    const bg = this.board()?.backgroundType;
    switch (bg) {
      case BoardBackgroundTypes.Tint:
        return 'tint';
      case BoardBackgroundTypes.Dots:
        return 'dots';
      case BoardBackgroundTypes.Grid:
        return 'grid';
      case BoardBackgroundTypes.CoverImage:
        return 'cover';
      default:
        return 'default';
    }
  });

  protected readonly coverImageStyle = computed(() => {
    const current = this.board();
    if (current?.backgroundType === BoardBackgroundTypes.CoverImage && current.backgroundValue) {
      return `url("${current.backgroundValue}")`;
    }
    return null;
  });

  protected readonly labelLookup = computed(() => {
    const map = new Map<string, BoardLabelDto>();
    for (const label of this.board()?.labels ?? []) {
      map.set(label.id, label);
    }
    return map;
  });

  protected readonly orderedColumns = computed(() => {
    return [...(this.board()?.columns ?? [])].sort((a, b) => a.position.localeCompare(b.position));
  });

  protected readonly activeMobileColumn = computed(() => {
    const cols = this.orderedColumns();
    if (cols.length === 0) {
      return null;
    }
    const selectedId = this.mobileActiveColumnId();
    return cols.find((c) => c.id === selectedId) ?? cols[0];
  });

  protected readonly filteredCards = computed(() => {
    const current = this.board();
    if (!current) {
      return [];
    }
    const query = this.searchQuery().trim().toLowerCase();
    const prio = this.filterPriority();
    const labelId = this.filterLabelId();
    const assigneeId = this.filterAssigneeId();
    const dueState = this.filterDueState();
    const doneColIds = new Set(
      current.columns.filter((c) => c.stage === ColumnStages.Done).map((c) => c.id),
    );
    const nowMs = Date.now();
    const sevenDaysMs = nowMs + 7 * 86_400_000;

    return current.cards.filter((c) => {
      if (c.isArchived) {
        return false;
      }
      if (
        query &&
        !c.title.toLowerCase().includes(query) &&
        !c.cardKey.toLowerCase().includes(query) &&
        !c.assignees.some((a) => a.username.toLowerCase().includes(query))
      ) {
        return false;
      }
      if (prio !== null && c.priority !== prio) {
        return false;
      }
      if (labelId && !c.labelIds.includes(labelId)) {
        return false;
      }
      if (assigneeId && !c.assignees.some((a) => a.userId === assigneeId)) {
        return false;
      }
      if (dueState === 'overdue') {
        if (!c.dueDate || doneColIds.has(c.columnId) || new Date(c.dueDate).getTime() >= nowMs) {
          return false;
        }
      } else if (dueState === 'dueSoon') {
        if (!c.dueDate || doneColIds.has(c.columnId)) {
          return false;
        }
        const dueMs = new Date(c.dueDate).getTime();
        if (dueMs < nowMs || dueMs > sevenDaysMs) {
          return false;
        }
      } else if (dueState === 'unscheduled') {
        if (c.dueDate || c.startDate) {
          return false;
        }
      }
      return true;
    });
  });

  protected readonly hasActiveFilters = computed(
    () =>
      this.searchQuery().trim().length > 0 ||
      this.filterPriority() !== null ||
      this.filterLabelId() !== null ||
      this.filterAssigneeId() !== null ||
      this.filterDueState() !== 'all',
  );

  protected readonly selectedCount = computed(() => this.selectedCardIds().size);

  protected readonly swimlaneRows = computed<SwimlaneRowView[]>(() => {
    const current = this.board();
    const mode = this.groupBy();
    if (!current || mode === 'none') {
      return [];
    }

    if (mode === 'custom') {
      const customLanes = [...current.swimlanes]
        .sort((a, b) => a.position.localeCompare(b.position))
        .map<SwimlaneRowView>((lane) => ({
          id: lane.id,
          title: lane.title,
          color: lane.color,
          swimlaneId: lane.id,
          isCustom: true,
          customLane: lane,
        }));

      return [
        ...customLanes,
        {
          id: 'general',
          title: 'General',
          color: null,
          swimlaneId: null,
          isCustom: false,
        },
      ];
    }

    if (mode === 'priority') {
      return [
        CardPriorities.Urgent,
        CardPriorities.High,
        CardPriorities.Medium,
        CardPriorities.Low,
        CardPriorities.None,
      ].map((priority) => ({
        id: `priority-${priority}`,
        title: `${PRIORITY_LABELS[priority]} Priority`,
        color: PRIORITY_COLORS[priority],
        swimlaneId: null,
        dynamicValue: priority,
        isCustom: false,
      }));
    }

    if (mode === 'assignee') {
      const memberRows: SwimlaneRowView[] = current.members.map((m) => ({
        id: `assignee-${m.userId}`,
        title: m.username,
        color: '#2563eb',
        swimlaneId: null,
        dynamicValue: m.userId,
        isCustom: false,
      }));
      return [
        ...memberRows,
        {
          id: 'assignee-none',
          title: 'Unassigned',
          color: '#64748b',
          swimlaneId: null,
          dynamicValue: null,
          isCustom: false,
        },
      ];
    }

    // mode === 'label'
    const labelRows: SwimlaneRowView[] = current.labels.map((l) => ({
      id: `label-${l.id}`,
      title: l.name,
      color: l.color,
      swimlaneId: null,
      dynamicValue: l.id,
      isCustom: false,
    }));
    return [
      ...labelRows,
      {
        id: 'label-none',
        title: 'Unlabeled',
        color: '#64748b',
        swimlaneId: null,
        dynamicValue: null,
        isCustom: false,
      },
    ];
  });

  constructor() {
    effect(() => {
      const params = this.paramMap();
      const boardId = params?.get('boardId') ?? null;
      const cardKey = params?.get('cardKey') ?? null;

      if (boardId && boardId !== this.loadedBoardId) {
        this.loadedBoardId = boardId;
        this.loadedCardKey = cardKey;
        this.loadBoard(boardId, cardKey);
        void this.boardRealtimeService.connectBoard(boardId);
        return;
      }

      if (boardId && cardKey !== this.loadedCardKey) {
        this.loadedCardKey = cardKey;
        if (cardKey) {
          this.loadCardByKey(boardId, cardKey);
        } else {
          this.activeCard.set(null);
        }
      }
    });

    this.boardRealtimeService.events$
      .pipe(debounceTime(180), takeUntilDestroyed(this.destroyRef))
      .subscribe((evt) => {
        if (this.loadedBoardId && evt.boardId === this.loadedBoardId) {
          this.loadBoard(this.loadedBoardId, this.loadedCardKey, true);
        }
      });

    if (typeof window !== 'undefined') {
      fromEvent<KeyboardEvent>(window, 'keydown')
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((event) => this.handleBoardShortcut(event));
    }

    this.destroyRef.onDestroy(() => {
      void this.boardRealtimeService.disconnect();
      this.cardCollaborationService.clearCache();
    });
  }

  ngOnInit(): void {
    const boardId = this.route.snapshot.paramMap.get('boardId');
    const cardKey = this.route.snapshot.paramMap.get('cardKey');
    if (boardId && !this.loadedBoardId) {
      this.loadedBoardId = boardId;
      this.loadedCardKey = cardKey;
      this.loadBoard(boardId, cardKey);
      void this.boardRealtimeService.connectBoard(boardId);
    }
  }

  protected loadBoard(
    boardId: string,
    cardKeyToOpen: string | null = this.loadedCardKey,
    silent = false,
  ): void {
    if (!silent) {
      this.loading.set(true);
    }
    this.errorMessage.set(null);

    this.boardService.getBoard(boardId, false).subscribe({
      next: (detail) => {
        this.board.set(detail);
        if (!silent) {
          this.density.set(detail.defaultCardDensity);
        }
        if (detail.swimlanes.length > 0 && this.groupBy() === 'none') {
          this.groupBy.set('custom');
        }
        if (
          detail.columns.length > 0 &&
          (!this.mobileActiveColumnId() ||
            !detail.columns.some((c) => c.id === this.mobileActiveColumnId()))
        ) {
          this.mobileActiveColumnId.set(detail.columns[0].id);
        }
        this.loading.set(false);
        this.loadCoverThumbnails(detail);
        if (cardKeyToOpen) {
          this.loadCardByKey(boardId, cardKeyToOpen);
        }
      },
      error: (err) => {
        this.loading.set(false);
        if (!silent) {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load board.'));
        }
      },
    });
  }

  protected openShareDialog(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(BoardShareDialogComponent, {
      width: '580px',
      maxWidth: '95vw',
      data: { board: current },
    });

    ref.afterClosed().subscribe((result) => {
      if (result === 'left') {
        void this.router.navigate(['/boards']);
      } else if (result) {
        this.loadBoard(current.id, this.loadedCardKey, true);
      }
    });
  }

  protected openLinkedCard(cardKey: string): void {
    const current = this.board();
    if (current) {
      void this.router.navigate(['/boards', current.id, 'cards', cardKey]);
    }
  }

  protected setGroupBy(mode: GroupByMode): void {
    this.groupBy.set(mode);
  }

  protected setDensity(density: CardDensity): void {
    this.density.set(density);
  }

  protected getColumnCards(columnId: string, row?: SwimlaneRowView): readonly CardSummaryDto[] {
    const mode = this.groupBy();
    return this.filteredCards()
      .filter((card) => {
        if (card.columnId !== columnId) {
          return false;
        }
        if (!row || mode === 'none') {
          return true;
        }
        if (mode === 'custom') {
          return card.swimlaneId === row.swimlaneId;
        }
        if (mode === 'priority') {
          return card.priority === row.dynamicValue;
        }
        if (mode === 'assignee') {
          return row.dynamicValue
            ? card.assignees.some((a) => a.userId === row.dynamicValue)
            : card.assignees.length === 0;
        }
        if (mode === 'label') {
          return row.dynamicValue
            ? card.labelIds.includes(String(row.dynamicValue))
            : card.labelIds.length === 0;
        }
        return true;
      })
      .sort((a, b) => a.position.localeCompare(b.position));
  }

  protected columnActiveCount(columnId: string): number {
    return (this.board()?.cards ?? []).filter((c) => c.columnId === columnId && !c.isArchived)
      .length;
  }

  protected isOverWip(col: BoardColumnDto): boolean {
    return col.wipLimit !== null && this.columnActiveCount(col.id) > col.wipLimit;
  }

  protected isCardOverdue(card: CardSummaryDto, col: BoardColumnDto): boolean {
    if (!card.dueDate || col.stage === ColumnStages.Done) {
      return false;
    }
    return new Date(card.dueDate).getTime() < Date.now();
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority];
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_COLORS[priority];
  }

  protected cardLabels(card: CardSummaryDto): BoardLabelDto[] {
    const map = this.labelLookup();
    return card.labelIds
      .map((id) => map.get(id))
      .filter((l): l is BoardLabelDto => l !== undefined);
  }

  protected openBoardSettings(): void {
    const current = this.board();
    if (!current || !this.isOwner()) {
      return;
    }

    const ref = this.dialog.open(BoardDialogComponent, {
      width: '540px',
      maxWidth: '95vw',
      data: { board: current, folders: [] },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openCreateColumn(): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ColumnDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: { boardId: current.id },
    });

    ref.afterClosed().subscribe((created) => {
      if (created) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openEditColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ColumnDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: { boardId: current.id, column },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected toggleColumnCollapse(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.boardService
      .updateColumn(current.id, column.id, {
        title: column.title,
        stage: column.stage,
        color: column.color,
        icon: column.icon,
        wipLimit: column.wipLimit,
        enforceWipLimit: column.enforceWipLimit,
        isCollapsed: !column.isCollapsed,
      })
      .subscribe({
        next: (updated) => {
          this.board.update((b) =>
            b ? { ...b, columns: b.columns.map((c) => (c.id === updated.id ? updated : c)) } : null,
          );
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to update column.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected shiftColumn(column: BoardColumnDto, direction: -1 | 1): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }
    const cols = this.orderedColumns();
    const index = cols.findIndex((c) => c.id === column.id);
    const targetIndex = index + direction;
    if (index < 0 || targetIndex < 0 || targetIndex >= cols.length) {
      return;
    }

    const remaining = cols.filter((c) => c.id !== column.id);
    const beforeId = targetIndex > 0 ? (remaining[targetIndex - 1]?.id ?? null) : null;
    const afterId = targetIndex < remaining.length ? (remaining[targetIndex]?.id ?? null) : null;

    this.boardService
      .moveColumn(current.id, column.id, { beforeColumnId: beforeId, afterColumnId: afterId })
      .subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move column.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected archiveColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.boardService.archiveColumn(current.id, column.id).subscribe({
      next: () => {
        this.loadBoard(current.id);
        const ref = this.snackBar.open(`Archived column "${column.title}"`, 'Undo', {
          duration: 5000,
        });
        ref.onAction().subscribe(() => {
          this.boardService
            .restoreColumn(current.id, column.id)
            .subscribe(() => this.loadBoard(current.id));
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive column.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected deleteColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete "${column.title}"?`,
        message: 'Permanently delete this column? All cards inside must be moved or deleted first.',
        confirmText: 'Delete Column',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteColumnPermanently(current.id, column.id).subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete column.'), 'Close', {
            duration: 4000,
          }),
      });
    });
  }

  protected openCreateSwimlane(): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(SwimlaneDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: { boardId: current.id },
    });

    ref.afterClosed().subscribe((created) => {
      if (created) {
        this.groupBy.set('custom');
        this.loadBoard(current.id);
      }
    });
  }

  protected openEditSwimlane(lane: BoardSwimlaneDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(SwimlaneDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: { boardId: current.id, swimlane: lane },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected deleteSwimlane(lane: BoardSwimlaneDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete Swimlane "${lane.title}"?`,
        message: 'Cards in this swimlane will move to General.',
        confirmText: 'Delete Swimlane',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteSwimlanePermanently(current.id, lane.id).subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete swimlane.'), 'Close', {
            duration: 3500,
          }),
      });
    });
  }

  protected openLabelManager(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(LabelManagerDialogComponent, {
      width: '460px',
      maxWidth: '95vw',
      data: { boardId: current.id, labels: current.labels, canEdit: this.canEdit() },
    });

    ref.afterClosed().subscribe(() => {
      this.loadBoard(current.id);
    });
  }

  protected openCustomFieldManager(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(CustomFieldManagerDialogComponent, {
      width: '560px',
      maxWidth: '95vw',
      data: {
        boardId: current.id,
        customFields: current.customFields,
        canEdit: this.isOwner(),
      },
    });

    ref.afterClosed().subscribe((changed) => {
      if (changed) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openAutomations(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(BoardAutomationDialogComponent, {
      width: '760px',
      maxWidth: '95vw',
      data: {
        board: current,
        isOwner: this.isOwner(),
        canEdit: this.canEdit(),
      },
    });

    ref.afterClosed().subscribe((result?: BoardAutomationDialogResult) => {
      if (result?.mutated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openPortability(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(BoardPortabilityDialogComponent, {
      width: '720px',
      maxWidth: '95vw',
      data: {
        board: current,
        canEdit: this.canEdit(),
      },
    });

    ref.afterClosed().subscribe((result?: BoardPortabilityDialogResult) => {
      if (result?.mutated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected saveAsTemplate(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    this.templateService
      .saveBoardAsTemplate(current.id, {
        name: `${current.title} Template`,
        description: current.description,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tpl) => {
          this.snackBar.open(`Saved "${tpl.name}" to your board templates.`, 'Close', {
            duration: 3000,
          });
        },
        error: (err) => {
          this.snackBar.open(apiErrorMessage(err, 'Unable to save board as template.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected openShortcutsHelp(): void {
    this.dialog.open(ShortcutsHelpDialogComponent, {
      width: '500px',
      maxWidth: '95vw',
    });
  }

  protected clearFilters(): void {
    this.searchQuery.set('');
    this.filterPriority.set(null);
    this.filterLabelId.set(null);
    this.filterAssigneeId.set(null);
    this.filterDueState.set('all');
  }

  protected applySavedView(view: SavedBoardViewDto): void {
    if (
      view.viewMode === 'list' ||
      view.viewMode === 'calendar' ||
      view.viewMode === 'analytics' ||
      view.viewMode === 'board'
    ) {
      this.viewMode.set(view.viewMode);
    }
    try {
      const preset = JSON.parse(view.filterJson) as BoardFilterPreset;
      this.searchQuery.set(preset.searchQuery ?? '');
      this.filterPriority.set(preset.priority ?? null);
      this.filterLabelId.set(preset.labelId ?? null);
      this.filterAssigneeId.set(preset.assigneeId ?? null);
      this.filterDueState.set(preset.dueState ?? 'all');
      if (preset.groupBy) {
        this.groupBy.set(preset.groupBy);
      }
    } catch {
      this.clearFilters();
    }
  }

  protected saveCurrentView(): void {
    const current = this.board();
    const name = this.newSavedViewName().trim();
    if (!current || !name || this.savedViewBusy()) {
      return;
    }

    const preset: BoardFilterPreset = {
      searchQuery: this.searchQuery().trim() || undefined,
      priority: this.filterPriority(),
      labelId: this.filterLabelId(),
      assigneeId: this.filterAssigneeId(),
      dueState: this.filterDueState(),
      groupBy: this.groupBy(),
    };

    this.savedViewBusy.set(true);
    this.savedViewService
      .createView(current.id, {
        name,
        viewMode: this.viewMode(),
        filterJson: JSON.stringify(preset),
        isShared: this.canEdit() && this.newSavedViewShared(),
      })
      .subscribe({
        next: () => {
          this.savedViewBusy.set(false);
          this.newSavedViewName.set('');
          this.newSavedViewShared.set(false);
          this.showSaveViewComposer.set(false);
          this.loadBoard(current.id, this.loadedCardKey, true);
          this.snackBar.open(`Saved view "${name}"`, 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.savedViewBusy.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to save view.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected deleteSavedView(view: SavedBoardViewDto): void {
    const current = this.board();
    if (!current || this.savedViewBusy()) {
      return;
    }

    this.savedViewBusy.set(true);
    this.savedViewService.deleteView(current.id, view.id).subscribe({
      next: () => {
        this.savedViewBusy.set(false);
        this.loadBoard(current.id, this.loadedCardKey, true);
      },
      error: (err) => {
        this.savedViewBusy.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to delete saved view.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected toggleSelectionMode(): void {
    const next = !this.selectionMode();
    this.selectionMode.set(next);
    if (!next) {
      this.selectedCardIds.set(new Set());
    }
  }

  protected clearSelection(): void {
    this.selectedCardIds.set(new Set());
    this.selectionMode.set(false);
  }

  protected toggleCardSelection(cardId: string, shiftKey = false): void {
    if (shiftKey && !this.selectionMode()) {
      this.selectionMode.set(true);
    }
    this.selectedCardIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(cardId)) {
        next.delete(cardId);
      } else {
        next.add(cardId);
      }
      return next;
    });
  }

  protected onCardClick(event: MouseEvent, card: CardSummaryDto): void {
    if (event.shiftKey || this.selectionMode()) {
      event.preventDefault();
      event.stopPropagation();
      this.toggleCardSelection(card.id, event.shiftKey);
    }
  }

  protected runBulkMove(targetColumnId: string): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.MoveToColumn,
      targetColumnId,
    });
  }

  protected runBulkPriority(priority: CardPriority): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.SetPriority,
      priority,
    });
  }

  protected runBulkAddLabel(labelId: string): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.AddLabel,
      labelId,
    });
  }

  protected runBulkAddAssignee(assigneeUserId: string): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.AddAssignee,
      assigneeUserId,
    });
  }

  protected runBulkArchive(): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.Archive,
    });
  }

  protected runBulkDelete(): void {
    const count = this.selectedCardIds().size;
    if (count === 0 || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${count} card(s)?`,
        message: 'Permanently delete the selected cards? This cannot be undone.',
        confirmText: 'Delete Cards',
        isDestructive: true,
      },
    });

    ref.afterClosed().subscribe((confirmed) => {
      if (confirmed) {
        this.executeBulkAction({
          cardIds: Array.from(this.selectedCardIds()),
          action: BulkCardActionTypes.Delete,
        });
      }
    });
  }

  protected onInlineCardUpdate(event: {
    card: CardSummaryDto;
    patch: { priority?: CardPriority; dueDate?: string | null; storyPoints?: number | null };
  }): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService
      .getCard(current.id, event.card.id)
      .pipe(
        switchMap((detail) =>
          this.cardService.updateCard(current.id, event.card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: event.patch.priority !== undefined ? event.patch.priority : detail.priority,
            startDate: detail.startDate,
            dueDate: event.patch.dueDate !== undefined ? event.patch.dueDate : detail.dueDate,
            storyPoints:
              event.patch.storyPoints !== undefined ? event.patch.storyPoints : detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: detail.assignees.map((a) => a.userId),
          }),
        ),
      )
      .subscribe({
        next: () => this.loadBoard(current.id, this.loadedCardKey, true),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to update card.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected onCalendarReschedule(event: {
    card: CardSummaryDto;
    startDate: string | null;
    dueDate: string;
  }): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService
      .getCard(current.id, event.card.id)
      .pipe(
        switchMap((detail) =>
          this.cardService.updateCard(current.id, event.card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: detail.priority,
            startDate: event.startDate,
            dueDate: event.dueDate,
            storyPoints: detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: detail.assignees.map((a) => a.userId),
          }),
        ),
      )
      .subscribe({
        next: () => {
          this.loadBoard(current.id, this.loadedCardKey, true);
          this.snackBar.open(`Rescheduled ${event.card.cardKey}`, 'Close', { duration: 2500 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to reschedule card.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected visibleFaceCustomFields(
    card: CardSummaryDto,
  ): readonly { name: string; value: string }[] {
    const fields = this.board()?.customFields ?? [];
    const badges: { name: string; value: string }[] = [];

    for (const field of fields) {
      if (!field.showOnCardFace) {
        continue;
      }
      const val = card.customFieldValues.find((v) => v.customFieldId === field.id);
      if (!val) {
        continue;
      }
      let display: string | null;
      switch (field.fieldType) {
        case CustomFieldTypes.Number:
          display = val.numberValue !== null ? String(val.numberValue) : null;
          break;
        case CustomFieldTypes.Date:
          display = val.dateValue ? val.dateValue.slice(0, 10) : null;
          break;
        case CustomFieldTypes.Checkbox:
          display = val.boolValue !== null ? (val.boolValue ? 'Yes' : 'No') : null;
          break;
        default:
          display = val.textValue ?? null;
          break;
      }
      if (display) {
        badges.push({ name: field.name, value: display });
      }
    }

    return badges;
  }

  protected formatDuration(seconds: number): string {
    return formatDurationSeconds(seconds);
  }

  private executeBulkAction(request: BulkCardActionRequest): void {
    const current = this.board();
    if (!current || !this.canEdit() || request.cardIds.length === 0 || this.bulkBusy()) {
      return;
    }

    this.bulkBusy.set(true);
    this.cardService.bulkAction(current.id, request).subscribe({
      next: (res) => {
        this.bulkBusy.set(false);
        this.clearSelection();
        this.loadBoard(current.id, this.loadedCardKey, true);
        this.snackBar.open(`Updated ${res.affectedCount} card(s)`, 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.bulkBusy.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to apply bulk action.'), 'Close', {
          duration: 4000,
        });
      },
    });
  }

  private handleBoardShortcut(event: KeyboardEvent): void {
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (this.activeCard() !== null || (this.dialog.openDialogs?.length ?? 0) > 0) {
      return;
    }

    const target = event.target as HTMLElement | null;
    if (
      target &&
      (target.tagName === 'INPUT' ||
        target.tagName === 'TEXTAREA' ||
        target.tagName === 'SELECT' ||
        target.isContentEditable)
    ) {
      return;
    }

    if (event.key === '1') {
      this.viewMode.set('board');
    } else if (event.key === '2') {
      this.viewMode.set('list');
    } else if (event.key === '3') {
      this.viewMode.set('calendar');
    } else if (event.key === '4') {
      this.viewMode.set('analytics');
    } else if (event.key === 'n' && this.canEdit()) {
      const firstCol = this.orderedColumns()[0];
      if (firstCol) {
        event.preventDefault();
        this.viewMode.set('board');
        this.openQuickAdd(firstCol.id);
      }
    } else if (event.key === '/') {
      event.preventDefault();
      const input = document.querySelector(
        '[data-testid="card-filter-input"]',
      ) as HTMLInputElement | null;
      input?.focus();
    } else if (event.key === '?') {
      event.preventDefault();
      this.openShortcutsHelp();
    } else if (event.key === 'Escape') {
      if (this.selectionMode() || this.selectedCount() > 0) {
        this.clearSelection();
      } else if (this.showArchivePanel()) {
        this.showArchivePanel.set(false);
      }
    }
  }

  protected toggleArchivePanel(): void {
    const next = !this.showArchivePanel();
    this.showArchivePanel.set(next);
    const current = this.board();
    if (next && current) {
      this.cardService.listArchivedCards(current.id).subscribe({
        next: (items) => this.archivedCards.set(items),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to load archived cards.'), 'Close', {
            duration: 3500,
          }),
      });
    }
  }

  protected quickAddKey(columnId: string, swimlaneId: string | null = null): string {
    return `${columnId}:${swimlaneId ?? 'none'}`;
  }

  protected openQuickAdd(columnId: string, swimlaneId: string | null = null): void {
    if (!this.canEdit()) {
      return;
    }
    this.quickAddTargetKey.set(this.quickAddKey(columnId, swimlaneId));
    this.quickAddTitle.set('');
  }

  protected cancelQuickAdd(): void {
    this.quickAddTargetKey.set(null);
    this.quickAddTitle.set('');
  }

  protected submitQuickAdd(columnId: string, row?: SwimlaneRowView): void {
    const current = this.board();
    const title = this.quickAddTitle().trim();
    if (!current || !title || this.quickAddBusy()) {
      return;
    }

    const mode = this.groupBy();
    const swimlaneId = mode === 'custom' ? (row?.swimlaneId ?? null) : null;
    const priority =
      mode === 'priority' && typeof row?.dynamicValue === 'number'
        ? (row.dynamicValue as CardPriority)
        : CardPriorities.None;
    const assigneeIds =
      mode === 'assignee' && typeof row?.dynamicValue === 'string' ? [row.dynamicValue] : undefined;
    const labelIds =
      mode === 'label' && typeof row?.dynamicValue === 'string' ? [row.dynamicValue] : undefined;

    this.quickAddBusy.set(true);
    this.cardService
      .createCard(current.id, {
        columnId,
        swimlaneId,
        title,
        priority,
        assigneeIds,
        labelIds,
      })
      .subscribe({
        next: () => {
          this.quickAddBusy.set(false);
          this.cancelQuickAdd();
          this.loadBoard(current.id);
        },
        error: (err) => {
          this.quickAddBusy.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to create card.'), 'Close', {
            duration: 4000,
          });
        },
      });
  }

  protected dropTarget(
    columnId: string,
    swimlaneId: string | null = null,
    dynamicValue?: string | number | null,
  ): DropTargetData {
    return { columnId, swimlaneId, dynamicValue };
  }

  protected onCardDrop(event: CdkDragDrop<DropTargetData>): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const card = event.item.data as CardSummaryDto;
    const target = event.container.data;
    const mode = this.groupBy();
    const targetRow =
      mode === 'none'
        ? undefined
        : this.swimlaneRows().find(
            (r) => r.swimlaneId === target.swimlaneId && r.dynamicValue === target.dynamicValue,
          );
    const targetCards = this.getColumnCards(target.columnId, targetRow).filter(
      (c) => c.id !== card.id,
    );

    const beforeCardId =
      event.currentIndex > 0 ? (targetCards[event.currentIndex - 1]?.id ?? null) : null;
    const afterCardId =
      event.currentIndex < targetCards.length
        ? (targetCards[event.currentIndex]?.id ?? null)
        : null;

    const prevColId = card.columnId;
    const prevLaneId = card.swimlaneId;
    const prevSiblings = current.cards
      .filter((c) => c.columnId === prevColId && c.swimlaneId === prevLaneId && c.id !== card.id)
      .sort((a, b) => a.position.localeCompare(b.position));
    const prevIdx = prevSiblings.findIndex((c) => c.position.localeCompare(card.position) > 0);
    const undoBeforeId =
      prevIdx === -1
        ? (prevSiblings.at(-1)?.id ?? null)
        : prevIdx > 0
          ? (prevSiblings[prevIdx - 1]?.id ?? null)
          : null;
    const undoAfterId = prevIdx >= 0 ? (prevSiblings[prevIdx]?.id ?? null) : null;

    const move$ = this.cardService.moveCard(current.id, card.id, {
      targetColumnId: target.columnId,
      targetSwimlaneId: mode === 'custom' ? target.swimlaneId : card.swimlaneId,
      beforeCardId,
      afterCardId,
    });

    const needsDynamicUpdate =
      (mode === 'priority' &&
        typeof target.dynamicValue === 'number' &&
        card.priority !== target.dynamicValue) ||
      (mode === 'assignee' &&
        ((typeof target.dynamicValue === 'string' &&
          !card.assignees.some((a) => a.userId === target.dynamicValue)) ||
          (target.dynamicValue === null && card.assignees.length > 0))) ||
      (mode === 'label' &&
        ((typeof target.dynamicValue === 'string' &&
          !card.labelIds.includes(target.dynamicValue)) ||
          (target.dynamicValue === null && card.labelIds.length > 0)));

    const operation$ = needsDynamicUpdate
      ? this.cardService.getCard(current.id, card.id).pipe(
          switchMap((detail) =>
            this.cardService.updateCard(current.id, card.id, {
              title: detail.title,
              descriptionMarkdown: detail.descriptionMarkdown,
              priority:
                mode === 'priority' && typeof target.dynamicValue === 'number'
                  ? (target.dynamicValue as CardPriority)
                  : detail.priority,
              startDate: detail.startDate,
              dueDate: detail.dueDate,
              storyPoints: detail.storyPoints,
              coverColor: detail.coverColor,
              labelIds:
                mode === 'label'
                  ? typeof target.dynamicValue === 'string'
                    ? [target.dynamicValue]
                    : []
                  : detail.labelIds,
              assigneeIds:
                mode === 'assignee'
                  ? typeof target.dynamicValue === 'string'
                    ? [target.dynamicValue]
                    : []
                  : detail.assignees.map((a) => a.userId),
            }),
          ),
          switchMap(() => move$),
        )
      : move$;

    operation$.subscribe({
      next: () => {
        this.loadBoard(current.id);
        if (prevColId !== target.columnId) {
          const targetColTitle =
            current.columns.find((c) => c.id === target.columnId)?.title ?? 'column';
          const ref = this.snackBar.open(`Moved ${card.cardKey} to ${targetColTitle}`, 'Undo', {
            duration: 5000,
          });
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(current.id, card.id, {
                targetColumnId: prevColId,
                targetSwimlaneId: prevLaneId,
                beforeCardId: undoBeforeId,
                afterCardId: undoAfterId,
              })
              .subscribe(() => this.loadBoard(current.id));
          });
        }
      },
      error: (err) => {
        this.loadBoard(current.id);
        this.snackBar.open(apiErrorMessage(err, 'Unable to move card.'), 'Close', {
          duration: 4500,
        });
      },
    });
  }

  protected moveCardToColumn(card: CardSummaryDto, targetColumnId: string): void {
    const current = this.board();
    if (!current || !this.canEdit() || card.columnId === targetColumnId) {
      return;
    }

    const prevColId = card.columnId;
    const prevLaneId = card.swimlaneId;
    this.cardService
      .moveCard(current.id, card.id, {
        targetColumnId,
        targetSwimlaneId: prevLaneId,
      })
      .subscribe({
        next: () => {
          this.loadBoard(current.id);
          const colTitle = current.columns.find((c) => c.id === targetColumnId)?.title ?? 'column';
          const ref = this.snackBar.open(`Moved ${card.cardKey} to ${colTitle}`, 'Undo', {
            duration: 5000,
          });
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(current.id, card.id, {
                targetColumnId: prevColId,
                targetSwimlaneId: prevLaneId,
              })
              .subscribe(() => this.loadBoard(current.id));
          });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move card.'), 'Close', {
            duration: 4500,
          }),
      });
  }

  protected archiveCardFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService.archiveCard(current.id, card.id).subscribe({
      next: () => {
        this.loadBoard(current.id);
        const ref = this.snackBar.open(`Archived ${card.cardKey}`, 'Undo', { duration: 5000 });
        ref.onAction().subscribe(() => {
          this.cardService
            .restoreCard(current.id, card.id)
            .subscribe(() => this.loadBoard(current.id));
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive card.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected restoreArchivedCard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService.restoreCard(current.id, card.id).subscribe({
      next: () => {
        this.archivedCards.update((items) => items.filter((c) => c.id !== card.id));
        this.loadBoard(current.id);
        this.snackBar.open(`Restored ${card.cardKey}`, 'Close', { duration: 2500 });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to restore card.'), 'Close', {
          duration: 4000,
        }),
    });
  }

  protected deleteCardFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${card.cardKey}?`,
        message: `Permanently delete "${card.title}"? This cannot be undone.`,
        confirmText: 'Delete Permanently',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.cardService.deleteCardPermanently(current.id, card.id).subscribe({
        next: () => {
          this.archivedCards.update((items) => items.filter((c) => c.id !== card.id));
          this.loadBoard(current.id);
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete card.'), 'Close', {
            duration: 3500,
          }),
      });
    });
  }

  protected closeCardDrawer(): void {
    const current = this.board();
    this.activeCard.set(null);
    if (current) {
      void this.router.navigate(['/boards', current.id]);
      this.loadBoard(current.id, null, true);
    }
  }

  protected onDrawerCardUpdated(updated: CardDetailDto): void {
    this.activeCard.set(updated);
    const current = this.board();
    if (current) {
      this.loadBoard(current.id, updated.cardKey);
    }
  }

  protected onDrawerCardArchived(archived: CardSummaryDto): void {
    this.closeCardDrawer();
    const current = this.board();
    if (current) {
      this.loadBoard(current.id);
      const ref = this.snackBar.open(`Archived ${archived.cardKey}`, 'Undo', { duration: 5000 });
      ref.onAction().subscribe(() => {
        this.cardService
          .restoreCard(current.id, archived.id)
          .subscribe(() => this.loadBoard(current.id));
      });
    }
  }

  protected onDrawerCardDeleted(_cardId: string): void {
    this.closeCardDrawer();
    const current = this.board();
    if (current) {
      this.loadBoard(current.id);
    }
  }

  protected onDrawerCardMoved(_moved: CardSummaryDto): void {
    const current = this.board();
    if (current) {
      this.loadBoard(current.id, this.loadedCardKey);
    }
  }

  private loadCoverThumbnails(detail: BoardDetailDto): void {
    const existing = this.coverThumbUrls();
    for (const card of detail.cards) {
      if (card.coverAttachmentId) {
        const cacheKey = `${card.id}:${card.coverAttachmentId}`;
        if (!existing[cacheKey]) {
          this.cardCollaborationService
            .getThumbnailObjectUrl(detail.id, card.id, card.coverAttachmentId)
            .subscribe({
              next: (url) => {
                this.coverThumbUrls.update((prev) => ({ ...prev, [cacheKey]: url }));
              },
              error: () => {
                // Non-fatal thumbnail error
              },
            });
        }
      }
    }
  }

  private loadCardByKey(boardId: string, cardKey: string): void {
    this.cardService.getCardByKey(boardId, cardKey).subscribe({
      next: (detail) => this.activeCard.set(detail),
      error: (err) => {
        this.snackBar.open(apiErrorMessage(err, `Unable to open card ${cardKey}.`), 'Close', {
          duration: 3500,
        });
        void this.router.navigate(['/boards', boardId]);
      },
    });
  }
}
