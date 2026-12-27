import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { apiErrorMessage } from '../../../core/api/api-error';
import { CardPriorities, CardPriority } from '../../../core/models/board.models';
import { FocusCardItemDto, MyFocusResponseDto } from '../../../core/models/workspace.models';
import { CardService } from '../../../core/services/card/card.service';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';

interface FocusBucketView {
  readonly id: string;
  readonly testId: string;
  readonly title: string;
  readonly icon: string;
  readonly items: readonly FocusCardItemDto[];
}

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

@Component({
  selector: 'app-my-focus',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, MatProgressSpinnerModule],
  templateUrl: './my-focus.component.html',
  styleUrl: './my-focus.component.scss',
})
export class MyFocusComponent implements OnInit {
  private readonly workspaceQueryService = inject(WorkspaceQueryService);
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly cardService = inject(CardService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly focusData = signal<MyFocusResponseDto | null>(null);
  protected readonly nowTickMs = signal(Date.now());
  protected readonly busyCardId = signal<string | null>(null);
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

  protected readonly buckets = computed<FocusBucketView[]>(() => {
    const data = this.focusData();
    if (!data) {
      return [];
    }
    return [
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
      {
        id: 'other',
        testId: 'focus-bucket-other',
        title: 'In Progress & Backlog',
        icon: 'list_alt',
        items: data.inProgressAndOther,
      },
    ];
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
    const timerId = setInterval(() => {
      this.nowTickMs.set(Date.now());
    }, 1000);
    this.destroyRef.onDestroy(() => clearInterval(timerId));
  }

  ngOnInit(): void {
    this.loadFocus();
  }

  protected loadFocus(): void {
    this.loading.set(true);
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
          this.loadFocus();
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
        this.loadFocus();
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

    const prevColumnId = item.columnId;
    this.busyCardId.set(item.cardId);
    this.cardService
      .moveCard(item.boardId, item.cardId, { targetColumnId: item.doneColumnId })
      .subscribe({
        next: () => {
          this.busyCardId.set(null);
          this.loadFocus();
          const ref = this.snackBar.open(`Completed ${item.cardKey}`, 'Undo', { duration: 5000 });
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(item.boardId, item.cardId, { targetColumnId: prevColumnId })
              .subscribe(() => this.loadFocus());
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
}
