import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  model,
  output,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Subscription } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import { fromIsoDateString } from '../../../core/api/iso-date';
import type {
  BoardAnalyticsQuery,
  BoardFlowAnalyticsDto,
} from '../../../core/models/analytics.models';
import { BoardDetailDto, ColumnStages } from '../../../core/models/board.models';
import { AnalyticsService } from '../../../core/services/analytics/analytics.service';
import {
  AnalyticsChartComponent,
  AnalyticsChartDataset,
} from '../../../shared/components/analytics-chart/analytics-chart.component';

export type AnalyticsWeightMode = 'cards' | 'points';

function formatShortDate(iso: string): string {
  const parsed = fromIsoDateString(iso);
  if (!parsed) {
    return iso.slice(5);
  }
  return parsed.toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
}

@Component({
  selector: 'app-board-analytics-view',
  imports: [
    MatButtonModule,
    MatButtonToggleModule,
    MatCardModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTooltipModule,
    AnalyticsChartComponent,
  ],
  templateUrl: './board-analytics-view.component.html',
  styleUrl: './board-analytics-view.component.scss',
})
export class BoardAnalyticsViewComponent {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly destroyRef = inject(DestroyRef);

  readonly boardId = input.required<string>();
  readonly board = input<BoardDetailDto | null>(null);
  readonly openCard = output<string>();

  readonly windowDays = model<number>(30);
  readonly weightMode = model<AnalyticsWeightMode>('cards');
  protected readonly projectBoardFilter = signal<string | null>(null);
  protected readonly workItemTypeFilter = signal<string | null>(null);
  protected readonly assigneeFilter = signal<string | null>(null);
  protected readonly labelFilter = signal<string | null>(null);
  protected readonly excludeWeekends = signal<boolean>(false);
  protected readonly windowRelativeCfd = signal<boolean>(false);

  protected readonly loading = signal<boolean>(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly analytics = signal<BoardFlowAnalyticsDto | null>(null);

  protected readonly columnStages = ColumnStages;

  private activeSub: Subscription | null = null;
  private lastLoadedBoardId: string | null = null;

  constructor() {
    effect(() => {
      const id = this.boardId();
      if (this.lastLoadedBoardId !== null && this.lastLoadedBoardId !== id) {
        this.projectBoardFilter.set(null);
        this.workItemTypeFilter.set(null);
        this.assigneeFilter.set(null);
        this.labelFilter.set(null);
      }
      this.lastLoadedBoardId = id;

      const days = this.windowDays();
      const projectBoardId = this.projectBoardFilter();
      const workItemTypeId = this.workItemTypeFilter();
      const assigneeId = this.assigneeFilter();
      const labelId = this.labelFilter();
      const excludeWeekends = this.excludeWeekends();
      const windowRelativeCfd = this.windowRelativeCfd();

      if (id) {
        const hasQueryFlags = Boolean(
          projectBoardId ||
          workItemTypeId ||
          assigneeId ||
          labelId ||
          excludeWeekends ||
          windowRelativeCfd,
        );
        this.load(
          id,
          hasQueryFlags
            ? {
                windowDays: days,
                projectBoardId,
                workItemTypeId,
                assigneeId,
                labelId,
                excludeWeekends,
                windowRelativeCfd,
              }
            : days,
        );
      }
    });

    this.destroyRef.onDestroy(() => {
      this.activeSub?.unsubscribe();
    });
  }

  protected readonly metricAxisUnit = computed(() =>
    this.weightMode() === 'points' ? ' pts' : '',
  );

  protected readonly hasActiveFilters = computed(() =>
    Boolean(
      this.projectBoardFilter() ||
      this.workItemTypeFilter() ||
      this.assigneeFilter() ||
      this.labelFilter(),
    ),
  );

  protected readonly cfdLabels = computed<readonly string[]>(() =>
    (this.analytics()?.cumulativeFlow ?? []).map((p) => formatShortDate(p.dateIso)),
  );

  protected readonly cfdDatasets = computed<readonly AnalyticsChartDataset[]>(() => {
    const pts = this.analytics()?.cumulativeFlow ?? [];
    if (pts.length === 0) {
      return [];
    }

    const usePoints = this.weightMode() === 'points';
    const unit = usePoints ? ' pts' : ' cards';

    return [
      {
        label: 'Done',
        data: pts.map((p) => (usePoints ? p.donePoints : p.doneCards)),
        colorRole: 'success',
        fill: true,
        fillAlpha: 0.28,
        unit,
      },
      {
        label: 'Active',
        data: pts.map((p) => (usePoints ? p.activePoints : p.activeCards)),
        colorRole: 'warning',
        fill: true,
        fillAlpha: 0.28,
        unit,
      },
      {
        label: 'Backlog',
        data: pts.map((p) => (usePoints ? p.backlogPoints : p.backlogCards)),
        colorRole: 'primary',
        fill: true,
        fillAlpha: 0.22,
        unit,
      },
    ];
  });

  protected readonly throughputLabels = computed<readonly string[]>(() =>
    (this.analytics()?.weeklyThroughput ?? []).map((w) => formatShortDate(w.weekStartIso)),
  );

  protected readonly throughputDatasets = computed<readonly AnalyticsChartDataset[]>(() => {
    const weeks = this.analytics()?.weeklyThroughput ?? [];
    if (weeks.length === 0) {
      return [];
    }

    const usePoints = this.weightMode() === 'points';
    const unit = usePoints ? ' pts' : ' cards';

    return [
      {
        label: usePoints ? 'Story Points' : 'Completed Cards',
        data: weeks.map((w) => (usePoints ? w.completedStoryPoints : w.completedCards)),
        colorRole: 'primary',
        unit,
      },
    ];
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

  protected formatHours(hours: number | null | undefined): string {
    if (hours === null || hours === undefined) {
      return '--';
    }
    if (hours >= 48) {
      return `${(hours / 24).toFixed(1)}d`;
    }
    return `${hours.toFixed(1)}h`;
  }

  protected formatEfficiency(percent: number | null | undefined): string {
    if (percent === null || percent === undefined) {
      return '--';
    }
    return `${percent.toFixed(1)}%`;
  }

  protected clearFilters(): void {
    this.projectBoardFilter.set(null);
    this.workItemTypeFilter.set(null);
    this.assigneeFilter.set(null);
    this.labelFilter.set(null);
  }

  private load(boardId: string, daysOrQuery: number | BoardAnalyticsQuery): void {
    this.activeSub?.unsubscribe();
    this.loading.set(true);
    this.errorMessage.set(null);

    this.activeSub = this.analyticsService.getBoardAnalytics(boardId, daysOrQuery).subscribe({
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
