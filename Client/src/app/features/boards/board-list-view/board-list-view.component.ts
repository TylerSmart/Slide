import { DatePipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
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
import { MatMenuModule } from '@angular/material/menu';
import { MatSelect, MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { fromIsoDateString, toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardColumnDto,
  BoardCustomFieldDto,
  BoardDetailDto,
  BoardLabelDto,
  BoardSwimlaneDto,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  ColumnStage,
  ColumnStages,
  CustomFieldTypes,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { getAvatarColors, getAvatarInitials } from '../../../core/utils/avatar';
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
import {
  LIST_COLUMN_GROUP_LABELS,
  LIST_SORT_FIELDS,
  ListColumnDefinition,
  ListColumnGroup,
  ListSortField,
  defaultListSortAscending,
  getAvailableListColumns,
  resolveDisplayedListColumns,
} from '../../../core/utils/list-columns';
import { compareOrdinal } from '../../../core/utils/ordinal';

export type { ListSortField };
export { LIST_SORT_FIELDS, defaultListSortAscending };

const VALID_SORT_FIELDS = new Set<ListSortField>(LIST_SORT_FIELDS);
const COLUMN_GROUPS_ORDER: readonly ListColumnGroup[] = ['core', 'schedule', 'activity', 'custom'];

const PRIORITY_META: Record<CardPriority, { label: string; color: string; icon: string }> = {
  0: { label: 'None', color: '#94a3b8', icon: 'remove' },
  1: { label: 'Low', color: '#0ea5e9', icon: 'keyboard_arrow_down' },
  2: { label: 'Medium', color: '#d97706', icon: 'drag_handle' },
  3: { label: 'High', color: '#ea580c', icon: 'keyboard_arrow_up' },
  4: { label: 'Urgent', color: '#dc2626', icon: 'keyboard_double_arrow_up' },
};

function compareNullableTime(
  aIso: string | null | undefined,
  bIso: string | null | undefined,
  asc: number,
): number {
  const aMs = aIso ? Date.parse(aIso) : Number.NaN;
  const bMs = bIso ? Date.parse(bIso) : Number.NaN;
  const aMissing = Number.isNaN(aMs);
  const bMissing = Number.isNaN(bMs);
  if (aMissing && bMissing) {
    return 0;
  }
  if (aMissing) {
    return 1;
  }
  if (bMissing) {
    return -1;
  }
  return asc * (aMs - bMs);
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
    MatMenuModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    MatTooltipModule,
  ],
  templateUrl: './board-list-view.component.html',
  styleUrl: './board-list-view.component.scss',
})
export class BoardListViewComponent {
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly board = input.required<BoardDetailDto>();
  readonly cards = input.required<readonly CardSummaryDto[]>();
  readonly canEdit = input<boolean>(false);
  readonly selectionMode = input<boolean>(false);
  readonly selectedCardIds = input<ReadonlySet<string>>(new Set());
  readonly pageSize = input<number>(20);

  readonly openCard = output<string>();
  readonly toggleFlag = output<CardSummaryDto>();
  readonly toggleCardSelection = output<{ cardId: string; shiftKey: boolean }>();
  readonly selectCards = output<ReadonlySet<string>>();
  readonly inlineMoveColumn = output<{ card: CardSummaryDto; columnId: string }>();
  readonly inlineUpdateCard = output<{
    card: CardSummaryDto;
    patch: { priority?: CardPriority; dueDate?: string | null; storyPoints?: number | null };
  }>();

  readonly sortField = model<ListSortField>('column');
  readonly sortAscending = model<boolean>(true);
  readonly visibleColumns = model<readonly string[] | null>(null);

  protected readonly activeTimer = this.timeTrackingService.activeTimer;
  protected readonly avatarInitials = getAvatarInitials;
  protected readonly avatarColors = getAvatarColors;
  protected readonly visibleLimit = signal<number>(20);
  protected readonly editingCell = signal<{ cardId: string; field: 'column' | 'priority' } | null>(
    null,
  );

  private readonly scrollContainer = viewChild<ElementRef<HTMLElement>>('listScrollContainer');
  private readonly loadMoreSentinel = viewChild<ElementRef<HTMLElement>>('loadMoreSentinel');
  private readonly activeInlineSelect = viewChild<MatSelect>('activeInlineSelect');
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

  protected readonly labelLookup = computed(() => {
    const map = new Map<string, BoardLabelDto>();
    for (const lbl of this.board().labels) {
      map.set(lbl.id, lbl);
    }
    return map;
  });

  protected readonly swimlaneLookup = computed(() => {
    const map = new Map<string, BoardSwimlaneDto>();
    for (const lane of this.board().swimlanes) {
      map.set(lane.id, lane);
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

  protected readonly availableColumns = computed<readonly ListColumnDefinition[]>(() =>
    getAvailableListColumns(this.board(), this.cards()),
  );

  protected readonly groupedAvailableColumns = computed<
    readonly {
      readonly group: ListColumnGroup;
      readonly label: string;
      readonly columns: readonly ListColumnDefinition[];
    }[]
  >(() => {
    const avail = this.availableColumns();
    return COLUMN_GROUPS_ORDER.map((group) => ({
      group,
      label: LIST_COLUMN_GROUP_LABELS[group],
      columns: avail.filter((c) => c.group === group),
    })).filter((section) => section.columns.length > 0);
  });

  protected readonly displayedColumns = computed<string[]>(() =>
    resolveDisplayedListColumns(this.availableColumns(), this.visibleColumns()),
  );

  protected readonly displayedColumnSet = computed<ReadonlySet<string>>(
    () => new Set(this.displayedColumns()),
  );

  protected readonly visibleToggleableCount = computed<number>(() => {
    const active = this.displayedColumnSet();
    return this.availableColumns().filter((c) => active.has(c.id)).length;
  });

  protected readonly hasCustomColumnSelection = computed<boolean>(
    () => this.visibleColumns() !== null,
  );

  protected readonly sortedCards = computed(() => {
    const field = this.sortField();
    const asc = this.sortAscending() ? 1 : -1;
    const colMap = this.columnOrderMap();
    const laneMap = this.swimlaneLookup();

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
        case 'stage': {
          const stageA = colMap.get(a.columnId)?.stage ?? 99;
          const stageB = colMap.get(b.columnId)?.stage ?? 99;
          if (stageA !== stageB) {
            return asc * (stageA - stageB);
          }
          return a.cardNumber - b.cardNumber;
        }
        case 'workType':
          return asc * (a.workItemTypeName ?? '').localeCompare(b.workItemTypeName ?? '');
        case 'resolution':
          return asc * (a.resolution ?? '').localeCompare(b.resolution ?? '');
        case 'blocked': {
          const blockedDiff = (a.isBlocked ? 1 : 0) - (b.isBlocked ? 1 : 0);
          if (blockedDiff !== 0) {
            return asc * blockedDiff;
          }
          return asc * (a.activeBlockerCount - b.activeBlockerCount);
        }
        case 'flagged': {
          const flaggedDiff = (a.isFlagged ? 1 : 0) - (b.isFlagged ? 1 : 0);
          if (flaggedDiff !== 0) {
            return asc * flaggedDiff;
          }
          return compareNullableTime(a.flaggedAt, b.flaggedAt, asc);
        }
        case 'parent':
          return asc * (a.parentCardKey ?? '').localeCompare(b.parentCardKey ?? '');
        case 'swimlane': {
          const nameA = a.swimlaneId ? (laneMap.get(a.swimlaneId)?.title ?? '') : '';
          const nameB = b.swimlaneId ? (laneMap.get(b.swimlaneId)?.title ?? '') : '';
          return asc * nameA.localeCompare(nameB);
        }
        case 'inColumn':
          return asc * (getColumnAgeMs(a) - getColumnAgeMs(b));
        case 'recurrence': {
          const freqA = a.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
          const freqB = b.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
          if (freqA !== freqB) {
            return asc * (freqA - freqB);
          }
          return compareNullableTime(a.nextRequeueAt, b.nextRequeueAt, asc);
        }
        case 'priority':
          return asc * (a.priority - b.priority);
        case 'startDate':
          return compareNullableTime(a.startDate, b.startDate, asc);
        case 'dueDate':
          return compareNullableTime(a.dueDate, b.dueDate, asc);
        case 'completedAt':
          return compareNullableTime(a.completedAt, b.completedAt, asc);
        case 'storyPoints':
          return asc * ((a.storyPoints ?? -1) - (b.storyPoints ?? -1));
        case 'assignees': {
          const firstA = a.assignees[0]?.username ?? '';
          const firstB = b.assignees[0]?.username ?? '';
          return asc * firstA.localeCompare(firstB);
        }
        case 'checklist': {
          const ratioA =
            a.checklistItemCount > 0 ? a.completedChecklistItemCount / a.checklistItemCount : -1;
          const ratioB =
            b.checklistItemCount > 0 ? b.completedChecklistItemCount / b.checklistItemCount : -1;
          if (ratioA !== ratioB) {
            return asc * (ratioA - ratioB);
          }
          return asc * (a.checklistItemCount - b.checklistItemCount);
        }
        case 'comments':
          return asc * (a.commentCount - b.commentCount);
        case 'attachments':
          return asc * (a.attachmentCount - b.attachmentCount);
        case 'links':
          return asc * (a.linkCount - b.linkCount);
        case 'tracked':
          return asc * (a.totalTrackedSeconds - b.totalTrackedSeconds);
        case 'createdAt':
          return compareNullableTime(a.createdAt, b.createdAt, asc);
        case 'modifiedAt':
          return compareNullableTime(a.modifiedAt, b.modifiedAt, asc);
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

  protected isColumnVisible(columnId: string): boolean {
    return this.displayedColumnSet().has(columnId);
  }

  protected toggleColumn(columnId: string, checked: boolean): void {
    const avail = this.availableColumns();
    const target = avail.find((c) => c.id === columnId);
    if (!target || target.required) {
      return;
    }

    const currentActive = this.displayedColumnSet();
    const next = new Set<string>();
    for (const col of avail) {
      if (col.required || currentActive.has(col.id)) {
        next.add(col.id);
      }
    }
    if (checked) {
      next.add(columnId);
    } else {
      next.delete(columnId);
    }
    const ordered = avail.filter((c) => next.has(c.id)).map((c) => c.id);
    this.visibleColumns.set(ordered);
  }

  protected showAllColumns(): void {
    this.visibleColumns.set(this.availableColumns().map((c) => c.id));
  }

  protected resetColumns(): void {
    this.visibleColumns.set(null);
  }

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

  protected cardStage(card: CardSummaryDto): ColumnStage | null {
    return this.columnOrderMap().get(card.columnId)?.stage ?? null;
  }

  protected stageLabel(stage: ColumnStage | null): string {
    switch (stage) {
      case ColumnStages.Backlog:
        return 'Backlog';
      case ColumnStages.Active:
        return 'Active';
      case ColumnStages.Done:
        return 'Done';
      default:
        return '—';
    }
  }

  protected stageClass(stage: ColumnStage | null): string {
    switch (stage) {
      case ColumnStages.Backlog:
        return 'stage-backlog';
      case ColumnStages.Active:
        return 'stage-active';
      case ColumnStages.Done:
        return 'stage-done';
      default:
        return '';
    }
  }

  protected cardLabels(card: CardSummaryDto): readonly BoardLabelDto[] {
    const map = this.labelLookup();
    const labels: BoardLabelDto[] = [];
    for (const id of card.labelIds) {
      const lbl = map.get(id);
      if (lbl) {
        labels.push(lbl);
      }
    }
    return labels;
  }

  protected swimlaneName(swimlaneId: string | null): string | null {
    if (!swimlaneId) {
      return null;
    }
    return this.swimlaneLookup().get(swimlaneId)?.title ?? null;
  }

  protected swimlaneColor(swimlaneId: string | null): string | null {
    if (!swimlaneId) {
      return null;
    }
    return this.swimlaneLookup().get(swimlaneId)?.color ?? null;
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
      card.recurrenceMonthlyPattern,
      card.recurrenceMonthlyOrdinal,
      card.recurrenceMonthlyDayType,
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

  protected isEditingCell(cardId: string, field: 'column' | 'priority'): boolean {
    const active = this.editingCell();
    return active !== null && active.cardId === cardId && active.field === field;
  }

  protected activateInlineSelect(cardId: string, field: 'column' | 'priority'): void {
    if (!this.canEdit()) {
      return;
    }
    this.editingCell.set({ cardId, field });
    this.cdr.detectChanges();
    this.activeInlineSelect()?.open();
  }

  protected closeInlineSelect(): void {
    this.editingCell.set(null);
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
    this.editingCell.set(null);
    this.inlineMoveColumn.emit({ card, columnId });
  }

  protected onPrioritySelect(card: CardSummaryDto, nextPriority: CardPriority): void {
    if (!this.canEdit()) {
      return;
    }
    this.editingCell.set(null);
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
