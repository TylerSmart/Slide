import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  model,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { Subscription } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import type { BoardFlowAnalyticsDto } from '../../../core/models/analytics.models';
import { ColumnStages } from '../../../core/models/board.models';
import { AnalyticsService } from '../../../core/services/analytics/analytics.service';

export type AnalyticsWeightMode = 'cards' | 'points';

interface ThroughputBarView {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
  readonly value: number;
  readonly label: string;
}

@Component({
  selector: 'app-board-analytics-view',
  imports: [
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSelectModule,
  ],
  templateUrl: './board-analytics-view.component.html',
  styleUrl: './board-analytics-view.component.scss',
})
export class BoardAnalyticsViewComponent {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly destroyRef = inject(DestroyRef);

  readonly boardId = input.required<string>();

  readonly windowDays = model<number>(30);
  readonly weightMode = model<AnalyticsWeightMode>('cards');
  protected readonly loading = signal<boolean>(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly analytics = signal<BoardFlowAnalyticsDto | null>(null);

  protected readonly columnStages = ColumnStages;

  private activeSub: Subscription | null = null;

  constructor() {
    effect(() => {
      const id = this.boardId();
      const days = this.windowDays();
      if (id) {
        this.load(id, days);
      }
    });

    this.destroyRef.onDestroy(() => {
      this.activeSub?.unsubscribe();
    });
  }

  protected readonly cfdPaths = computed(() => {
    const data = this.analytics();
    const pts = data?.cumulativeFlow ?? [];
    if (pts.length === 0) {
      return null;
    }

    const usePoints = this.weightMode() === 'points';
    const left = 24;
    const right = 616;
    const top = 16;
    const bottom = 180;
    const chartWidth = right - left;
    const chartHeight = bottom - top;

    const totals = pts.map((p) =>
      usePoints
        ? p.backlogPoints + p.activePoints + p.donePoints
        : p.backlogCards + p.activeCards + p.doneCards,
    );
    const maxTotal = Math.max(1, ...totals);

    const doneTop: string[] = [];
    const doneBottom: string[] = [];
    const activeTop: string[] = [];
    const activeBottom: string[] = [];
    const backlogTop: string[] = [];
    const backlogBottom: string[] = [];

    const xAt = (idx: number): number =>
      pts.length === 1 ? left + chartWidth : left + (idx / (pts.length - 1)) * chartWidth;
    const yAt = (val: number): number => bottom - (val / maxTotal) * chartHeight;

    for (let i = 0; i < pts.length; i++) {
      const p = pts[i];
      const dVal = usePoints ? p.donePoints : p.doneCards;
      const aVal = usePoints ? p.activePoints : p.activeCards;
      const bVal = usePoints ? p.backlogPoints : p.backlogCards;

      const x = pts.length === 1 && i === 0 ? left : xAt(i);
      const y0 = bottom;
      const yDone = yAt(dVal);
      const yActive = yAt(dVal + aVal);
      const yBacklog = yAt(dVal + aVal + bVal);

      doneTop.push(`${x.toFixed(1)},${yDone.toFixed(1)}`);
      doneBottom.unshift(`${x.toFixed(1)},${y0.toFixed(1)}`);
      activeTop.push(`${x.toFixed(1)},${yActive.toFixed(1)}`);
      activeBottom.unshift(`${x.toFixed(1)},${yDone.toFixed(1)}`);
      backlogTop.push(`${x.toFixed(1)},${yBacklog.toFixed(1)}`);
      backlogBottom.unshift(`${x.toFixed(1)},${yActive.toFixed(1)}`);

      if (pts.length === 1) {
        const xEnd = right;
        doneTop.push(`${xEnd.toFixed(1)},${yDone.toFixed(1)}`);
        doneBottom.unshift(`${xEnd.toFixed(1)},${y0.toFixed(1)}`);
        activeTop.push(`${xEnd.toFixed(1)},${yActive.toFixed(1)}`);
        activeBottom.unshift(`${xEnd.toFixed(1)},${yDone.toFixed(1)}`);
        backlogTop.push(`${xEnd.toFixed(1)},${yBacklog.toFixed(1)}`);
        backlogBottom.unshift(`${xEnd.toFixed(1)},${yActive.toFixed(1)}`);
      }
    }

    return {
      donePolygon: [...doneTop, ...doneBottom].join(' '),
      activePolygon: [...activeTop, ...activeBottom].join(' '),
      backlogPolygon: [...backlogTop, ...backlogBottom].join(' '),
      startLabel: pts[0].dateIso,
      endLabel: pts[pts.length - 1].dateIso,
      maxTotal,
    };
  });

  protected readonly throughputBars = computed<readonly ThroughputBarView[]>(() => {
    const weeks = this.analytics()?.weeklyThroughput ?? [];
    if (weeks.length === 0) {
      return [];
    }

    const usePoints = this.weightMode() === 'points';
    const values = weeks.map((w) => (usePoints ? w.completedStoryPoints : w.completedCards));
    const maxVal = Math.max(1, ...values);

    const left = 24;
    const right = 616;
    const top = 20;
    const bottom = 174;
    const slotWidth = (right - left) / weeks.length;
    const barWidth = Math.min(48, Math.max(10, slotWidth * 0.62));

    return weeks.map((w, idx) => {
      const value = values[idx];
      const barHeight = value > 0 ? Math.max(6, (value / maxVal) * (bottom - top)) : 0;
      const x = left + idx * slotWidth + (slotWidth - barWidth) / 2;
      const y = bottom - barHeight;
      return {
        x,
        y,
        width: barWidth,
        height: barHeight,
        value,
        label: w.weekStartIso.slice(5),
      };
    });
  });

  protected readonly maxColumnMetric = computed(() => {
    const cols = this.analytics()?.columnDistribution ?? [];
    const usePoints = this.weightMode() === 'points';
    return Math.max(1, ...cols.map((c) => (usePoints ? c.storyPoints : c.cardCount)));
  });

  protected columnPercentage(cardCount: number, storyPoints: number): number {
    const metric = this.weightMode() === 'points' ? storyPoints : cardCount;
    return Math.min(100, Math.round((metric / this.maxColumnMetric()) * 100));
  }

  protected formatHours(hours: number | null): string {
    if (hours === null) {
      return '--';
    }
    if (hours >= 48) {
      return `${(hours / 24).toFixed(1)}d`;
    }
    return `${hours.toFixed(1)}h`;
  }

  private load(boardId: string, days: number): void {
    this.activeSub?.unsubscribe();
    this.loading.set(true);
    this.errorMessage.set(null);

    this.activeSub = this.analyticsService.getBoardAnalytics(boardId, days).subscribe({
      next: (dto) => {
        this.analytics.set(dto);
        this.loading.set(false);
      },
      error: (err) => {
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load flow analytics.'));
        this.loading.set(false);
      },
    });
  }
}
