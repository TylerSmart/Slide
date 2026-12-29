import {
  CdkDrag,
  CdkDragDrop,
  CdkDragHandle,
  CdkDropList,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, OnInit, computed, effect, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardDetailDto,
  BoardRoles,
  CardPriorities,
  CardPriority,
} from '../../../core/models/board.models';
import { CardDetailDto } from '../../../core/models/card.models';
import { FocusCardItemDto, MyFocusResponseDto } from '../../../core/models/workspace.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { CardDetailDrawerComponent } from '../../boards/card-detail-drawer/card-detail-drawer.component';

interface FocusBucketView {
  readonly id: string;
  readonly testId: string;
  readonly title: string;
  readonly icon: string;
  readonly items: readonly FocusCardItemDto[];
}

export type FocusSnoozePreset = 'today' | 'tomorrow' | 'nextMonday' | 'nextWeek' | 'clear';

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

@Component({
  selector: 'app-my-focus',
  imports: [
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    CardDetailDrawerComponent,
  ],
  templateUrl: './my-focus.component.html',
  styleUrl: './my-focus.component.scss',
})
export class MyFocusComponent implements OnInit {
  private readonly workspaceQueryService = inject(WorkspaceQueryService);
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly boardService = inject(BoardService);
  private readonly cardService = inject(CardService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly focusData = signal<MyFocusResponseDto | null>(null);
  protected readonly nowTickMs = signal(Date.now());
  protected readonly busyCardId = signal<string | null>(null);
  protected readonly drawerLoading = signal(false);
  protected readonly drawerContext = signal<{
    board: BoardDetailDto;
    card: CardDetailDto;
    canEdit: boolean;
  } | null>(null);
  protected readonly activeTimer = this.timeTrackingService.activeTimer;

  protected readonly activeElapsedFormatted = computed(() => {
    const timer = this.activeTimer();
    if (!timer) {
      return '';
    }
    const elapsedSec = Math.max(
      0,
      Math.floor((this.nowTickMs() - new Date(timer.startedAt).getTime()) / 1000),
    );
    return formatDurationSeconds(elapsedSec);
  });

  protected readonly todayPlan = computed<readonly FocusCardItemDto[]>(
    () => this.focusData()?.todayPlan ?? [],
  );

  protected readonly buckets = computed<FocusBucketView[]>(() => {
    const data = this.focusData();
    if (!data) {
      return [];
    }

    const result: FocusBucketView[] = [
      {
        id: 'overdue',
        testId: 'focus-bucket-overdue',
        title: 'Overdue',
        icon: 'warning_amber',
        items: data.overdue,
      },
      {
        id: 'today',
        testId: 'focus-bucket-today',
        title: 'Due Today',
        icon: 'today',
        items: data.dueToday,
      },
      {
        id: 'upcoming',
        testId: 'focus-bucket-upcoming',
        title: 'Upcoming (7 Days)',
        icon: 'date_range',
        items: data.upcoming,
      },
    ];

    if (data.inProgress !== undefined || data.backlog !== undefined) {
      result.push(
        {
          id: 'in-progress',
          testId: 'focus-bucket-in-progress',
          title: 'In Progress',
          icon: 'play_circle',
          items: data.inProgress ?? [],
        },
        {
          id: 'backlog',
          testId: 'focus-bucket-backlog',
          title: 'Backlog',
          icon: 'inbox',
          items: data.backlog ?? [],
        },
      );
    } else {
      result.push({
        id: 'other',
        testId: 'focus-bucket-other',
        title: 'In Progress & Backlog',
        icon: 'list_alt',
        items: data.inProgressAndOther,
      });
    }

    return result;
  });

  protected readonly totalFocusCount = computed(() => {
    const data = this.focusData();
    if (!data) {
      return 0;
    }
    return (
      data.overdue.length +
      data.dueToday.length +
      data.upcoming.length +
      data.inProgressAndOther.length
    );
  });

  constructor() {
    effect((onCleanup) => {
      if (!this.activeTimer()) {
        return;
      }
      this.nowTickMs.set(Date.now());
      const timerId = setInterval(() => {
        this.nowTickMs.set(Date.now());
      }, 1000);
      onCleanup(() => clearInterval(timerId));
    });
  }

  ngOnInit(): void {
    this.loadFocus();
  }

  protected loadFocus(showSpinner = true): void {
    if (showSpinner) {
      this.loading.set(true);
    }
    this.errorMessage.set(null);

    this.workspaceQueryService.getMyFocus().subscribe({
      next: (data) => {
        this.focusData.set(data);
        this.timeTrackingService.setActiveTimerSnapshot(data.activeTimer);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load My Focus workbench.'));
      },
    });
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority] ?? 'None';
  }

  protected hasPriority(priority: CardPriority): boolean {
    return priority !== CardPriorities.None;
  }

  protected formatDuration(seconds: number): string {
    return formatDurationSeconds(seconds);
  }

  protected formatEstimate(minutes: number | null | undefined): string {
    if (!minutes || minutes <= 0) {
      return '';
    }
    const hours = Math.floor(minutes / 60);
    const rem = minutes % 60;
    if (hours > 0 && rem > 0) {
      return `${hours}h ${rem}m`;
    }
    return hours > 0 ? `${hours}h` : `${rem}m`;
  }

  protected togglePin(item: FocusCardItemDto): void {
    if (this.busyCardId()) {
      return;
    }

    this.busyCardId.set(item.cardId);
    const op$ = item.isPinnedForToday
      ? this.workspaceQueryService.unpinFocusCard(item.cardId)
      : this.workspaceQueryService.pinFocusCard(item.cardId);

    op$.subscribe({
      next: (updated) => {
        this.busyCardId.set(null);
        this.focusData.set(updated);
      },
      error: (err) => {
        this.busyCardId.set(null);
        this.snackBar.open(apiErrorMessage(err, "Unable to update Today's Plan."), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected onTodayPlanDrop(event: CdkDragDrop<readonly FocusCardItemDto[]>): void {
    if (event.previousIndex === event.currentIndex) {
      return;
    }

    const current = [...this.todayPlan()];
    if (current.length === 0) {
      return;
    }

    moveItemInArray(current, event.previousIndex, event.currentIndex);
    this.focusData.update((data) => (data ? { ...data, todayPlan: current } : data));

    this.workspaceQueryService.reorderFocusPins(current.map((c) => c.cardId)).subscribe({
      next: (updated) => {
        this.focusData.set(updated);
      },
      error: (err) => {
        this.snackBar.open(apiErrorMessage(err, "Unable to reorder Today's Plan."), 'Close', {
          duration: 3500,
        });
        this.loadFocus(false);
      },
    });
  }

  protected snoozeCard(item: FocusCardItemDto, preset: FocusSnoozePreset): void {
    if (this.busyCardId()) {
      return;
    }

    const dueDateIso = this.computeSnoozeIso(preset);
    this.busyCardId.set(item.cardId);
    this.cardService
      .bulkEditCards(item.boardId, {
        cardIds: [item.cardId],
        updateDueDate: true,
        dueDate: dueDateIso,
      })
      .subscribe({
        next: () => {
          this.busyCardId.set(null);
          this.loadFocus(false);
          const label =
            preset === 'clear'
              ? `Cleared due date on ${item.cardKey}`
              : `Rescheduled ${item.cardKey}`;
          this.snackBar.open(label, 'Close', { duration: 3000 });
        },
        error: (err) => {
          this.busyCardId.set(null);
          this.snackBar.open(apiErrorMessage(err, 'Unable to reschedule due date.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected startCardTimer(item: FocusCardItemDto): void {
    if (!item.timeTrackingEnabled || this.busyCardId()) {
      return;
    }

    this.busyCardId.set(item.cardId);
    this.timeTrackingService
      .startTimer(item.boardId, item.cardId, undefined, {
        boardTitle: item.boardTitle,
        cardKey: item.cardKey,
        cardTitle: item.title,
      })
      .subscribe({
        next: () => {
          this.busyCardId.set(null);
          this.loadFocus(false);
        },
        error: (err) => {
          this.busyCardId.set(null);
          this.snackBar.open(apiErrorMessage(err, 'Unable to start timer.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected stopActiveTimer(): void {
    const timer = this.activeTimer();
    if (!timer || this.busyCardId()) {
      return;
    }

    this.busyCardId.set(timer.cardId);
    this.timeTrackingService.stopTimer(timer.boardId, timer.cardId, timer.entryId).subscribe({
      next: () => {
        this.busyCardId.set(null);
        this.loadFocus(false);
      },
      error: (err) => {
        this.busyCardId.set(null);
        this.snackBar.open(apiErrorMessage(err, 'Unable to stop timer.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected markDone(item: FocusCardItemDto): void {
    if (!item.doneColumnId || this.busyCardId()) {
      return;
    }

    if (item.isBlocked && (item.warnOnCompleteBlocked ?? true)) {
      const ref = this.dialog.open(ConfirmDialogComponent, {
        width: '400px',
        data: {
          title: 'Complete blocked card?',
          message: `${item.cardKey} is still blocked by open dependencies. Move it to Done anyway?`,
          confirmText: 'Complete anyway',
          cancelText: 'Cancel',
        },
      });
      ref.afterClosed().subscribe((confirmed) => {
        if (confirmed) {
          this.executeMarkDone(item);
        }
      });
      return;
    }

    this.executeMarkDone(item);
  }

  protected openCardDrawer(item: FocusCardItemDto): void {
    if (this.drawerLoading()) {
      return;
    }

    this.drawerLoading.set(true);
    forkJoin({
      board: this.boardService.getBoard(item.boardId),
      card: this.cardService.getCard(item.boardId, item.cardId),
    }).subscribe({
      next: ({ board, card }) => {
        this.drawerLoading.set(false);
        this.drawerContext.set({
          board,
          card,
          canEdit: board.role === BoardRoles.Owner || board.role === BoardRoles.Editor,
        });
      },
      error: (err) => {
        this.drawerLoading.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to open card details.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected closeCardDrawer(): void {
    this.drawerContext.set(null);
  }

  protected onDrawerCardUpdated(updated: CardDetailDto): void {
    this.drawerContext.update((ctx) => (ctx ? { ...ctx, card: updated } : null));
    this.loadFocus(false);
  }

  protected onDrawerCardRemoved(): void {
    this.drawerContext.set(null);
    this.loadFocus(false);
  }

  protected openLinkedCardFromDrawer(linkedCardKey: string): void {
    const ctx = this.drawerContext();
    if (!ctx || !linkedCardKey) {
      return;
    }

    const link = ctx.card.links.find(
      (l) =>
        l.otherCardKey.toUpperCase() === linkedCardKey.toUpperCase() ||
        l.otherCardId === linkedCardKey,
    );
    if (link?.isRestricted) {
      this.snackBar.open('You do not have access to that linked project.', 'Close', {
        duration: 3000,
      });
      return;
    }

    const targetBoardId = link?.otherBoardId ?? ctx.board.id;
    const targetCardKey = link?.otherCardKey ?? linkedCardKey;
    this.drawerLoading.set(true);

    if (targetBoardId === ctx.board.id) {
      this.cardService.getCardByKey(ctx.board.id, targetCardKey).subscribe({
        next: (card) => {
          this.drawerLoading.set(false);
          this.drawerContext.set({ ...ctx, card });
        },
        error: (err) => {
          this.drawerLoading.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to open linked card.'), 'Close', {
            duration: 3500,
          });
        },
      });
      return;
    }

    forkJoin({
      board: this.boardService.getBoard(targetBoardId),
      card: this.cardService.getCardByKey(targetBoardId, targetCardKey),
    }).subscribe({
      next: ({ board, card }) => {
        this.drawerLoading.set(false);
        this.drawerContext.set({
          board,
          card,
          canEdit: board.role === BoardRoles.Owner || board.role === BoardRoles.Editor,
        });
      },
      error: (err) => {
        this.drawerLoading.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to open linked card.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  private executeMarkDone(item: FocusCardItemDto): void {
    if (!item.doneColumnId || this.busyCardId()) {
      return;
    }

    const prevColumnId = item.columnId;
    this.busyCardId.set(item.cardId);
    this.cardService
      .moveCard(item.boardId, item.cardId, { targetColumnId: item.doneColumnId })
      .subscribe({
        next: () => {
          this.busyCardId.set(null);
          this.loadFocus(false);
          const ref = this.snackBar.open(`Completed ${item.cardKey}`, 'Undo', { duration: 5000 });
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(item.boardId, item.cardId, { targetColumnId: prevColumnId })
              .subscribe(() => this.loadFocus(false));
          });
        },
        error: (err) => {
          this.busyCardId.set(null);
          this.snackBar.open(apiErrorMessage(err, 'Unable to mark card done.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  private computeSnoozeIso(preset: FocusSnoozePreset): string | null {
    if (preset === 'clear') {
      return null;
    }

    const now = new Date();
    const target = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    switch (preset) {
      case 'today':
        break;
      case 'tomorrow':
        target.setDate(target.getDate() + 1);
        break;
      case 'nextMonday': {
        const delta = (8 - target.getDay()) % 7 || 7;
        target.setDate(target.getDate() + delta);
        break;
      }
      case 'nextWeek':
        target.setDate(target.getDate() + 7);
        break;
    }

    return new Date(
      Date.UTC(target.getFullYear(), target.getMonth(), target.getDate(), 12, 0, 0),
    ).toISOString();
  }
}
