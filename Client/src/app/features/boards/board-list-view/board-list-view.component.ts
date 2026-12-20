import { DatePipe } from '@angular/common';
import {
  Component,
  ElementRef,
  computed,
  effect,
  input,
  model,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox, MatCheckboxModule } from '@angular/material/checkbox';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelect, MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { fromIsoDateString, toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardColumnDto,
  BoardCustomFieldDto,
  BoardDetailDto,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  ColumnStage,
  ColumnStages,
  CustomFieldTypes,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { formatDurationSeconds } from '../../../core/services/time-tracking/time-tracking.service';
import {
  formatRecurrenceCadence,
  formatRequeueCountdown,
  resolutionTone,
  resolveBoardFeatures,
} from '../../../core/utils/board-features';
import {
  ColumnAgeSeverity,
  formatColumnAgeShort,
  formatColumnAgeTooltip,
  getColumnAgeMs,
  getColumnAgeSeverity,
  hasColumnAge,
} from '../../../core/utils/column-age';
import { compareOrdinal } from '../../../core/utils/ordinal';

export type ListSortField =
  'cardKey' | 'title' | 'column' | 'inColumn' | 'priority' | 'dueDate' | 'storyPoints' | 'tracked';

const VALID_SORT_FIELDS = new Set<ListSortField>([
  'cardKey',
  'title',
  'column',
  'inColumn',
  'priority',
  'dueDate',
  'storyPoints',
  'tracked',
]);

const PRIORITY_META: Record<CardPriority, { label: string; color: string; icon: string }> = {
  0: { label: 'None', color: '#94a3b8', icon: 'remove' },
  1: { label: 'Low', color: '#0ea5e9', icon: 'keyboard_arrow_down' },
  2: { label: 'Medium', color: '#d97706', icon: 'drag_handle' },
  3: { label: 'High', color: '#ea580c', icon: 'keyboard_arrow_up' },
  4: { label: 'Urgent', color: '#dc2626', icon: 'keyboard_double_arrow_up' },
};

export function defaultListSortAscending(field: ListSortField): boolean {
  return field !== 'priority' && field !== 'tracked' && field !== 'inColumn';
}

@Component({
  selector: 'app-board-list-view',
  providers: [provideNativeDateAdapter()],
  imports: [
    DatePipe,
    MatButtonModule,
    MatCheckboxModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    MatTooltipModule,
  ],
  templateUrl: './board-list-view.component.html',
  styleUrl: './board-list-view.component.scss',
})
export class BoardListViewComponent {
  readonly board = input.required<BoardDetailDto>();
  readonly cards = input.required<readonly CardSummaryDto[]>();
  readonly canEdit = input<boolean>(false);
  readonly selectionMode = input<boolean>(false);
  readonly selectedCardIds = input<ReadonlySet<string>>(new Set());
  readonly pageSize = input<number>(20);

  readonly openCard = output<string>();
  readonly toggleCardSelection = output<{ cardId: string; shiftKey: boolean }>();
  readonly selectCards = output<ReadonlySet<string>>();
  readonly inlineMoveColumn = output<{ card: CardSummaryDto; columnId: string }>();
  readonly inlineUpdateCard = output<{
    card: CardSummaryDto;
    patch: { priority?: CardPriority; dueDate?: string | null; storyPoints?: number | null };
  }>();

  readonly sortField = model<ListSortField>('column');
  readonly sortAscending = model<boolean>(true);

  protected readonly visibleLimit = signal<number>(20);

  private readonly scrollContainer = viewChild<ElementRef<HTMLElement>>('listScrollContainer');
  private readonly loadMoreSentinel = viewChild<ElementRef<HTMLElement>>('loadMoreSentinel');
  private lastResetKey = '';
  private selectionAnchorCardId: string | null = null;
  private anchorSelected = true;
  private lastRangeCardIds = new Set<string>();
  private pendingCheckboxShiftKey = false;

  protected readonly priorityOptions: readonly { value: CardPriority; label: string }[] = [
    { value: CardPriorities.None, label: 'None' },
    { value: CardPriorities.Low, label: 'Low' },
    { value: CardPriorities.Medium, label: 'Medium' },
    { value: CardPriorities.High, label: 'High' },
    { value: CardPriorities.Urgent, label: 'Urgent' },
  ];

  protected readonly orderedColumns = computed<readonly BoardColumnDto[]>(() =>
    [...this.board().columns]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly workItemTypeLookup = computed(() => {
    const map = new Map<string, WorkItemTypeDto>();
    for (const wit of this.board().workItemTypes ?? []) {
      map.set(wit.id, wit);
    }
    return map;
  });

  protected readonly columnOrderMap = computed(() => {
    const map = new Map<string, { title: string; stage: ColumnStage; index: number }>();
    this.orderedColumns().forEach((col, idx) =>
      map.set(col.id, { title: col.title, stage: col.stage, index: idx }),
    );
    return map;
  });

  protected readonly features = computed(() => resolveBoardFeatures(this.board()));

  protected readonly displayedColumns = computed<string[]>(() => {
    const f = this.features();
    const cols = ['select', 'cardKey', 'title', 'column'];
    if (f.columnAge) {
      cols.push('inColumn');
    }
    if (f.recurrence) {
      cols.push('recurrence');
    }
    if (f.priority) {
      cols.push('priority');
    }
    if (f.dates || (f.recurrence && this.cards().some((c) => Boolean(c.dueDate)))) {
      cols.push('dueDate');
    }
    if (f.storyPoints) {
      cols.push('storyPoints');
    }
    if (f.assignees) {
      cols.push('assignees');
    }
    if (f.timeTracking) {
      cols.push('tracked');
    }
    for (const field of this.board().customFields) {
      cols.push(`cf_${field.id}`);
    }
    return cols;
  });

  protected readonly sortedCards = computed(() => {
    const field = this.sortField();
    const asc = this.sortAscending() ? 1 : -1;
    const colMap = this.columnOrderMap();

    return [...this.cards()].sort((a, b) => {
      switch (field) {
        case 'cardKey':
          return asc * (a.cardNumber - b.cardNumber);
        case 'title':
          return asc * a.title.localeCompare(b.title);
        case 'column': {
          const idxA = colMap.get(a.columnId)?.index ?? 999;
          const idxB = colMap.get(b.columnId)?.index ?? 999;
          if (idxA !== idxB) {
            return asc * (idxA - idxB);
          }
          return compareOrdinal(a.position, b.position);
        }
        case 'inColumn':
          return asc * (getColumnAgeMs(a) - getColumnAgeMs(b));
        case 'priority':
          return asc * (a.priority - b.priority);
        case 'dueDate': {
          const timeA = a.dueDate ? new Date(a.dueDate).getTime() : Number.MAX_SAFE_INTEGER;
          const timeB = b.dueDate ? new Date(b.dueDate).getTime() : Number.MAX_SAFE_INTEGER;
          return asc * (timeA - timeB);
        }
        case 'storyPoints':
          return asc * ((a.storyPoints ?? -1) - (b.storyPoints ?? -1));
        case 'tracked':
          return asc * (a.totalTrackedSeconds - b.totalTrackedSeconds);
        default:
          return 0;
      }
    });
  });

  protected readonly visibleCards = computed(() =>
    this.sortedCards().slice(0, this.visibleLimit()),
  );

  protected readonly hasMoreCards = computed(
    () => this.visibleCards().length < this.sortedCards().length,
  );

  protected readonly remainingCount = computed(() =>
    Math.max(0, this.sortedCards().length - this.visibleCards().length),
  );

  protected readonly nextBatchCount = computed(() =>
    Math.min(Math.max(1, this.pageSize()), this.remainingCount()),
  );

  protected readonly allVisibleSelected = computed(() => {
    const visible = this.visibleCards();
    const selected = this.selectedCardIds();
    return visible.length > 0 && visible.every((c) => selected.has(c.id));
  });

  protected readonly someVisibleSelected = computed(() => {
    const visible = this.visibleCards();
    const selected = this.selectedCardIds();
    const count = visible.filter((c) => selected.has(c.id)).length;
    return count > 0 && count < visible.length;
  });

  constructor() {
    effect(() => {
      const limit = Math.max(1, this.pageSize());
      const resetKey = `${this.board().id}|${this.sortField()}|${this.sortAscending()}|${limit}`;
      if (resetKey !== this.lastResetKey) {
        this.lastResetKey = resetKey;
        untracked(() => this.visibleLimit.set(limit));
      }
    });

    effect((onCleanup) => {
      const sentinel = this.loadMoreSentinel()?.nativeElement;
      const root = this.scrollContainer()?.nativeElement ?? null;
      if (!sentinel || typeof IntersectionObserver === 'undefined') {
        return;
      }
      const observer = new IntersectionObserver(
        (entries) => {
          if (entries.some((entry) => entry.isIntersecting) && this.hasMoreCards()) {
            this.loadMore();
          }
        },
        { root, rootMargin: '140px 0px' },
      );
      observer.observe(sentinel);
      onCleanup(() => observer.disconnect());
    });

    effect((onCleanup) => {
      const container = this.scrollContainer()?.nativeElement;
      if (!container) {
        return;
      }
      const onCaptureClick = (event: MouseEvent): void => {
        const target = event.target as HTMLElement | null;
        if (target?.closest('[data-testid="list-row-checkbox"]')) {
          this.pendingCheckboxShiftKey = event.shiftKey;
          if (event.shiftKey && typeof window !== 'undefined') {
            window.getSelection()?.removeAllRanges();
          }
        }
      };
      container.addEventListener('click', onCaptureClick, true);
      onCleanup(() => container.removeEventListener('click', onCaptureClick, true));
    });

    effect(() => {
      if (this.selectedCardIds().size === 0) {
        this.selectionAnchorCardId = null;
        this.anchorSelected = true;
        this.lastRangeCardIds.clear();
      }
    });
  }

  protected readonly trackByCardId = (_index: number, card: CardSummaryDto): string => card.id;

  protected onMatSortChange(sort: Sort): void {
    const active = sort.active as ListSortField;
    if (!VALID_SORT_FIELDS.has(active)) {
      return;
    }
    if (!sort.direction) {
      this.sortAscending.set(defaultListSortAscending(active));
      return;
    }
    this.sortField.set(active);
    this.sortAscending.set(sort.direction === 'asc');
  }

  protected loadMore(): void {
    if (!this.hasMoreCards()) {
      return;
    }
    const increment = Math.max(1, this.pageSize());
    this.visibleLimit.update((current) => current + increment);
  }

  protected toggleSelectAllVisible(): void {
    const visible = this.visibleCards();
    if (visible.length === 0) {
      return;
    }
    this.selectionAnchorCardId = null;
    this.anchorSelected = true;
    this.lastRangeCardIds.clear();
    const selected = this.selectedCardIds();
    if (this.allVisibleSelected()) {
      for (const card of visible) {
        if (selected.has(card.id)) {
          this.toggleCardSelection.emit({ cardId: card.id, shiftKey: false });
        }
      }
      return;
    }
    for (const card of visible) {
      if (!selected.has(card.id)) {
        this.toggleCardSelection.emit({ cardId: card.id, shiftKey: false });
      }
    }
  }

  protected onRowCheckboxClick(event: MouseEvent): void {
    event.stopPropagation();
  }

  protected onRowCheckboxChange(card: CardSummaryDto, checkbox?: MatCheckbox): void {
    const shiftKey = this.pendingCheckboxShiftKey;
    this.pendingCheckboxShiftKey = false;
    this.applyRowSelection(card, shiftKey, checkbox);
  }

  protected onRowClick(event: MouseEvent, card: CardSummaryDto): void {
    if (!event.shiftKey) {
      return;
    }
    const target = event.target as HTMLElement | null;
    if (target?.closest('mat-checkbox, mat-form-field, button, a, input, select, textarea')) {
      return;
    }
    event.preventDefault();
    if (typeof window !== 'undefined') {
      window.getSelection()?.removeAllRanges();
    }
    this.applyRowSelection(card, true);
  }

  private applyRowSelection(card: CardSummaryDto, shiftKey: boolean, checkbox?: MatCheckbox): void {
    const visible = this.visibleCards();
    const current = this.selectedCardIds();

    if (!shiftKey) {
      const willBeSelected = !current.has(card.id);
      this.selectionAnchorCardId = card.id;
      this.anchorSelected = willBeSelected;
      this.lastRangeCardIds = willBeSelected ? new Set([card.id]) : new Set();
      this.toggleCardSelection.emit({ cardId: card.id, shiftKey: false });
      return;
    }

    const targetIdx = visible.findIndex((c) => c.id === card.id);
    if (targetIdx === -1) {
      return;
    }

    let anchorIdx = this.selectionAnchorCardId
      ? visible.findIndex((c) => c.id === this.selectionAnchorCardId)
      : -1;
    if (anchorIdx === -1) {
      anchorIdx = visible.findIndex((c) => current.has(c.id));
      if (anchorIdx === -1) {
        this.selectionAnchorCardId = card.id;
        this.anchorSelected = true;
        this.lastRangeCardIds = new Set([card.id]);
        const next = new Set(current);
        next.add(card.id);
        this.selectCards.emit(next);
        if (checkbox) {
          checkbox.checked = true;
        }
        return;
      }
      this.selectionAnchorCardId = visible[anchorIdx].id;
      this.anchorSelected = true;
      this.lastRangeCardIds = new Set([visible[anchorIdx].id]);
    }

    const start = Math.min(anchorIdx, targetIdx);
    const end = Math.max(anchorIdx, targetIdx);
    const rangeIds = visible.slice(start, end + 1).map((c) => c.id);
    const next = new Set(current);

    if (this.anchorSelected) {
      for (const prevId of this.lastRangeCardIds) {
        next.delete(prevId);
      }
      for (const id of rangeIds) {
        next.add(id);
      }
      this.lastRangeCardIds = new Set(rangeIds);
    } else {
      for (const id of rangeIds) {
        next.delete(id);
      }
      this.lastRangeCardIds = new Set();
    }

    this.selectCards.emit(next);
    if (checkbox) {
      checkbox.checked = next.has(card.id);
    }
  }

  protected columnTitle(columnId: string): string {
    return this.board().columns.find((c) => c.id === columnId)?.title ?? 'Unknown';
  }

  protected allowedColumnsForCard(card: CardSummaryDto): readonly BoardColumnDto[] {
    const cols = this.orderedColumns();
    const wit = card.workItemTypeId ? this.workItemTypeLookup().get(card.workItemTypeId) : null;
    if (!wit || wit.allowedStatusIds.length === 0) {
      return cols;
    }
    const allowedSet = new Set(wit.allowedStatusIds);
    const filtered = cols.filter((c) => allowedSet.has(c.id) || c.id === card.columnId);
    return filtered.length > 0 ? filtered : cols;
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_META[priority]?.color ?? '#94a3b8';
  }

  protected priorityIcon(priority: CardPriority): string {
    return PRIORITY_META[priority]?.icon ?? 'remove';
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_META[priority]?.label ?? 'None';
  }

  protected formatDuration(seconds: number): string {
    return seconds > 0 ? formatDurationSeconds(seconds) : '—';
  }

  protected cardHasColumnAge(card: CardSummaryDto): boolean {
    return hasColumnAge(card);
  }

  protected cardColumnAgeShort(card: CardSummaryDto): string {
    return formatColumnAgeShort(card);
  }

  protected cardColumnAgeTooltip(card: CardSummaryDto): string {
    const col = this.columnOrderMap().get(card.columnId);
    return formatColumnAgeTooltip(card, col?.title ?? null);
  }

  protected cardColumnAgeSeverity(card: CardSummaryDto): ColumnAgeSeverity {
    const col = this.columnOrderMap().get(card.columnId);
    return getColumnAgeSeverity(card, col?.stage);
  }

  protected cardRecurrenceLabel(card: CardSummaryDto): string {
    const freq = card.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
    if (freq === CardRecurrenceFrequencies.None) {
      return '';
    }
    const cadence = formatRecurrenceCadence(
      freq,
      card.recurrenceIntervalDays,
      card.recurrenceIntervalUnit,
      card.recurrenceIntervalValue,
      card.recurrenceDaysOfWeek,
      card.recurrenceDayOfMonth,
    );
    const countdown = formatRequeueCountdown(card.nextRequeueAt);
    return countdown ? `${cadence} · ${countdown}` : cadence;
  }

  protected toDateValue(iso: string | null): Date | null {
    return fromIsoDateString(iso);
  }

  protected cardResolutionTone(resolution?: string | null): 'done' | 'warn' | 'muted' {
    return resolutionTone(resolution);
  }

  protected onColumnSelect(card: CardSummaryDto, columnId: string, selectRef?: MatSelect): void {
    if (!this.canEdit() || columnId === card.columnId) {
      return;
    }
    if (this.features().promptForResolutionOnDone) {
      const cols = this.board().columns;
      const sourceStage = cols.find((c) => c.id === card.columnId)?.stage;
      const targetStage = cols.find((c) => c.id === columnId)?.stage;
      if (sourceStage !== ColumnStages.Done && targetStage === ColumnStages.Done && selectRef) {
        selectRef.value = card.columnId;
      }
    }
    this.inlineMoveColumn.emit({ card, columnId });
  }

  protected onPrioritySelect(card: CardSummaryDto, nextPriority: CardPriority): void {
    if (!this.canEdit()) {
      return;
    }
    if (nextPriority !== card.priority) {
      this.inlineUpdateCard.emit({ card, patch: { priority: nextPriority } });
    }
  }

  protected onDueDateChange(card: CardSummaryDto, nextDate: Date | null): void {
    if (!this.canEdit()) {
      return;
    }
    const nextIso = toMiddayUtcIso(nextDate);
    const prevDay = card.dueDate ? card.dueDate.slice(0, 10) : null;
    const nextDay = nextIso ? nextIso.slice(0, 10) : null;
    if (prevDay === nextDay) {
      return;
    }
    this.inlineUpdateCard.emit({ card, patch: { dueDate: nextIso } });
  }

  protected onStoryPointsChange(card: CardSummaryDto, rawValue: string): void {
    if (!this.canEdit()) {
      return;
    }
    const trimmed = rawValue.trim();
    const parsed = trimmed === '' ? null : Number(trimmed);
    if (parsed !== null && Number.isNaN(parsed)) {
      return;
    }
    if (parsed !== card.storyPoints) {
      this.inlineUpdateCard.emit({ card, patch: { storyPoints: parsed } });
    }
  }

  protected formatCustomFieldValue(card: CardSummaryDto, field: BoardCustomFieldDto): string {
    const val = card.customFieldValues.find((v) => v.customFieldId === field.id);
    if (!val) {
      return '—';
    }
    switch (field.fieldType) {
      case CustomFieldTypes.Number:
        return val.numberValue !== null ? String(val.numberValue) : '—';
      case CustomFieldTypes.Date:
        return val.dateValue ? val.dateValue.slice(0, 10) : '—';
      case CustomFieldTypes.Checkbox:
        return val.boolValue === null ? '—' : val.boolValue ? 'Yes' : 'No';
      default:
        return val.textValue ?? '—';
    }
  }
}
