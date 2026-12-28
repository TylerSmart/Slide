import { Component, ElementRef, computed, input, output, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { BoardDetailDto } from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { compareOrdinal } from '../../../core/utils/ordinal';

export type TimelineZoomMode = 'week' | 'month' | 'quarter';

export interface TimelineCardDatesEvent {
  readonly card: CardSummaryDto;
  readonly startDate: string | null;
  readonly dueDate: string | null;
}

export interface TimelineDayColumn {
  readonly dayMs: number;
  readonly isoDate: string;
  readonly label: string;
  readonly groupLabel: string | null;
  readonly isToday: boolean;
  readonly isWeekend: boolean;
}

export interface TimelineRowView {
  readonly card: CardSummaryDto;
  readonly depth: number;
  readonly hasChildren: boolean;
  readonly isExpanded: boolean;
  readonly isRolledUp: boolean;
  readonly startMs: number;
  readonly endMs: number;
  readonly leftPx: number;
  readonly widthPx: number;
  readonly color: string;
  readonly tooltip: string;
}

export interface TimelineDependencyArrowView {
  readonly linkId: string;
  readonly sourceCardKey: string;
  readonly targetCardKey: string;
  readonly pathData: string;
  readonly isConflict: boolean;
  readonly tooltip: string;
}

interface DragState {
  readonly card: CardSummaryDto;
  readonly mode: 'move' | 'resize-start' | 'resize-end';
  readonly originClientX: number;
  readonly origStartMs: number;
  readonly origEndMs: number;
  readonly hadExplicitStart: boolean;
  readonly hadExplicitEnd: boolean;
  readonly movedPx: number;
  readonly deltaDays: number;
}

const MS_PER_DAY = 86_400_000;
const ROW_HEIGHT = 42;
const DAY_WIDTH_BY_ZOOM: Record<TimelineZoomMode, number> = {
  week: 44,
  month: 24,
  quarter: 11,
};

function parseIsoDayMs(iso: string | null | undefined): number | null {
  if (!iso) {
    return null;
  }
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) {
    return null;
  }
  return Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate());
}

function todayUtcDayMs(): number {
  const now = new Date();
  return Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
}

function dayMsToMiddayIso(dayMs: number): string {
  const d = new Date(dayMs);
  return new Date(
    Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate(), 12, 0, 0),
  ).toISOString();
}

function formatMonthDayShort(dayMs: number): string {
  const d = new Date(dayMs);
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
}

@Component({
  selector: 'app-board-timeline-view',
  imports: [MatButtonModule, MatButtonToggleModule, MatIconModule, MatTooltipModule],
  templateUrl: './board-timeline-view.component.html',
  styleUrl: './board-timeline-view.component.scss',
  host: {
    '(window:pointermove)': 'onWindowPointerMove($event)',
    '(window:pointerup)': 'onWindowPointerUp($event)',
    '(window:pointercancel)': 'onWindowPointerCancel()',
  },
})
export class BoardTimelineViewComponent {
  readonly board = input.required<BoardDetailDto>();
  readonly cards = input.required<readonly CardSummaryDto[]>();
  readonly allCards = input<readonly CardSummaryDto[] | null>(null);
  readonly canEdit = input<boolean>(false);

  readonly openCard = output<string>();
  readonly cardDatesChanged = output<TimelineCardDatesEvent>();

  private readonly scrollHost = viewChild<ElementRef<HTMLElement>>('timelineScrollHost');

  protected readonly rowHeight = ROW_HEIGHT;
  protected readonly zoom = signal<TimelineZoomMode>('month');
  protected readonly collapsedIds = signal<ReadonlySet<string>>(new Set());
  protected readonly dragState = signal<DragState | null>(null);
  protected readonly todayMs = todayUtcDayMs();

  protected readonly dayWidthPx = computed(() => DAY_WIDTH_BY_ZOOM[this.zoom()]);

  private readonly columnLookup = computed(() => {
    const map = new Map<string, string>();
    for (const col of this.board().columns) {
      map.set(col.id, col.color || '#2563eb');
    }
    return map;
  });

  private readonly structuredHierarchy = computed(() => {
    const activePool = (this.allCards() ?? this.cards()).filter((c) => !c.isArchived);
    const visibleCards = this.cards().filter((c) => !c.isArchived);
    const visibleIds = new Set(visibleCards.map((c) => c.id));
    const byId = new Map<string, CardSummaryDto>();
    for (const c of activePool) {
      byId.set(c.id, c);
    }

    const effectiveParent = new Map<string, string | null>();
    for (const c of activePool) {
      const candidate = c.parentCardId ?? null;
      if (!candidate || candidate === c.id || !byId.has(candidate)) {
        effectiveParent.set(c.id, null);
        continue;
      }
      const visited = new Set<string>([c.id]);
      let cur: string | null = candidate;
      let cycle = false;
      while (cur) {
        if (visited.has(cur)) {
          cycle = true;
          break;
        }
        visited.add(cur);
        const nextParent: string | null = byId.get(cur)?.parentCardId ?? null;
        cur = nextParent && byId.has(nextParent) ? nextParent : null;
      }
      effectiveParent.set(c.id, cycle ? null : candidate);
    }

    const childrenByParent = new Map<string, CardSummaryDto[]>();
    const roots: CardSummaryDto[] = [];
    for (const c of activePool) {
      const pid = effectiveParent.get(c.id) ?? null;
      if (pid && visibleIds.has(pid)) {
        const list = childrenByParent.get(pid) ?? [];
        list.push(c);
        childrenByParent.set(pid, list);
      } else if (visibleIds.has(c.id)) {
        roots.push(c);
      }
    }

    const sortSiblings = (list: CardSummaryDto[]) =>
      list.sort((a, b) => compareOrdinal(a.position, b.position));
    sortSiblings(roots);
    for (const list of childrenByParent.values()) {
      sortSiblings(list);
    }

    return { roots, childrenByParent, visibleIds };
  });

  private readonly cardSpans = computed(() => {
    const { roots, childrenByParent, visibleIds } = this.structuredHierarchy();
    const spanById = new Map<
      string,
      { startMs: number; endMs: number; isRolledUp: boolean; hasChildren: boolean }
    >();

    const computeSpan = (card: CardSummaryDto): { startMs: number; endMs: number } | null => {
      const children = (childrenByParent.get(card.id) ?? []).filter((ch) => visibleIds.has(ch.id));
      const directStart = parseIsoDayMs(card.startDate);
      const directEnd = parseIsoDayMs(card.dueDate);

      let minChildStart: number | null = null;
      let maxChildEnd: number | null = null;
      for (const child of children) {
        const childSpan = computeSpan(child);
        if (childSpan) {
          minChildStart =
            minChildStart === null ? childSpan.startMs : Math.min(minChildStart, childSpan.startMs);
          maxChildEnd =
            maxChildEnd === null ? childSpan.endMs : Math.max(maxChildEnd, childSpan.endMs);
        }
      }

      if (directStart !== null || directEnd !== null) {
        const startMs = directStart ?? directEnd!;
        const endMs = Math.max(startMs, directEnd ?? directStart!);
        spanById.set(card.id, {
          startMs,
          endMs,
          isRolledUp: false,
          hasChildren: children.length > 0,
        });
        return { startMs, endMs };
      }

      if (minChildStart !== null && maxChildEnd !== null) {
        spanById.set(card.id, {
          startMs: minChildStart,
          endMs: maxChildEnd,
          isRolledUp: true,
          hasChildren: children.length > 0,
        });
        return { startMs: minChildStart, endMs: maxChildEnd };
      }

      spanById.set(card.id, {
        startMs: -1,
        endMs: -1,
        isRolledUp: false,
        hasChildren: children.length > 0,
      });
      return null;
    };

    for (const root of roots) {
      computeSpan(root);
    }

    return spanById;
  });

  protected readonly timelineRange = computed(() => {
    const spans = this.cardSpans();
    let minMs = this.todayMs - 10 * MS_PER_DAY;
    let maxMs = this.todayMs + 28 * MS_PER_DAY;

    for (const entry of spans.values()) {
      if (entry.startMs > 0) {
        minMs = Math.min(minMs, entry.startMs - 5 * MS_PER_DAY);
        maxMs = Math.max(maxMs, entry.endMs + 7 * MS_PER_DAY);
      }
    }

    const totalDays = Math.max(21, Math.round((maxMs - minMs) / MS_PER_DAY) + 1);
    return { startMs: minMs, totalDays };
  });

  protected readonly dayColumns = computed<readonly TimelineDayColumn[]>(() => {
    const { startMs, totalDays } = this.timelineRange();
    const zoom = this.zoom();
    const cols: TimelineDayColumn[] = [];
    for (let i = 0; i < totalDays; i++) {
      const dayMs = startMs + i * MS_PER_DAY;
      const d = new Date(dayMs);
      const dayNum = d.getUTCDate();
      const dow = d.getUTCDay();
      const isoDate = `${d.getUTCFullYear()}-${String(d.getUTCMonth() + 1).padStart(2, '0')}-${String(dayNum).padStart(2, '0')}`;
      const label =
        zoom === 'week'
          ? `${d.toLocaleDateString('en-US', { weekday: 'short', timeZone: 'UTC' })} ${dayNum}`
          : zoom === 'month'
            ? String(dayNum)
            : dow === 1 || dayNum === 1
              ? String(dayNum)
              : '';
      const groupLabel =
        dayNum === 1 || i === 0
          ? d.toLocaleDateString('en-US', { month: 'short', year: 'numeric', timeZone: 'UTC' })
          : null;
      cols.push({
        dayMs,
        isoDate,
        label,
        groupLabel,
        isToday: dayMs === this.todayMs,
        isWeekend: dow === 0 || dow === 6,
      });
    }
    return cols;
  });

  protected readonly timelineWidthPx = computed(() => this.dayColumns().length * this.dayWidthPx());

  protected readonly todayLineLeftPx = computed(() => {
    const { startMs } = this.timelineRange();
    return ((this.todayMs - startMs) / MS_PER_DAY) * this.dayWidthPx();
  });

  protected readonly scheduledRows = computed<readonly TimelineRowView[]>(() => {
    const { roots, childrenByParent, visibleIds } = this.structuredHierarchy();
    const spans = this.cardSpans();
    const collapsed = this.collapsedIds();
    const { startMs: rangeStartMs } = this.timelineRange();
    const dayWidth = this.dayWidthPx();
    const colColors = this.columnLookup();
    const drag = this.dragState();

    const rows: TimelineRowView[] = [];
    const visit = (card: CardSummaryDto, depth: number) => {
      const span = spans.get(card.id);
      const children = (childrenByParent.get(card.id) ?? []).filter((c) => visibleIds.has(c.id));
      const isExpanded = !collapsed.has(card.id);

      if (span && span.startMs > 0) {
        let effectiveStartMs = span.startMs;
        let effectiveEndMs = span.endMs;
        if (drag && drag.card.id === card.id) {
          if (drag.mode === 'move') {
            effectiveStartMs += drag.deltaDays * MS_PER_DAY;
            effectiveEndMs += drag.deltaDays * MS_PER_DAY;
          } else if (drag.mode === 'resize-start') {
            effectiveStartMs = Math.min(
              drag.origEndMs,
              drag.origStartMs + drag.deltaDays * MS_PER_DAY,
            );
          } else if (drag.mode === 'resize-end') {
            effectiveEndMs = Math.max(
              drag.origStartMs,
              drag.origEndMs + drag.deltaDays * MS_PER_DAY,
            );
          }
        }

        const startOffsetDays = (effectiveStartMs - rangeStartMs) / MS_PER_DAY;
        const durationDays = Math.max(
          1,
          Math.round((effectiveEndMs - effectiveStartMs) / MS_PER_DAY) + 1,
        );
        const color = card.workItemTypeColor || colColors.get(card.columnId) || '#2563eb';
        const tooltip = `${card.cardKey} · ${card.title} (${formatMonthDayShort(effectiveStartMs)} - ${formatMonthDayShort(effectiveEndMs)})`;

        rows.push({
          card,
          depth,
          hasChildren: children.length > 0,
          isExpanded,
          isRolledUp: span.isRolledUp,
          startMs: effectiveStartMs,
          endMs: effectiveEndMs,
          leftPx: startOffsetDays * dayWidth,
          widthPx: Math.max(dayWidth, durationDays * dayWidth - 4),
          color,
          tooltip,
        });
      }

      if (children.length > 0 && isExpanded) {
        for (const child of children) {
          visit(child, depth + 1);
        }
      }
    };

    for (const root of roots) {
      visit(root, 0);
    }

    return rows;
  });

  protected readonly unscheduledCards = computed<readonly CardSummaryDto[]>(() => {
    const spans = this.cardSpans();
    const { visibleIds } = this.structuredHierarchy();
    return this.cards()
      .filter((c) => !c.isArchived && visibleIds.has(c.id))
      .filter((c) => {
        const span = spans.get(c.id);
        return !span || span.startMs <= 0;
      })
      .sort((a, b) => compareOrdinal(a.position, b.position));
  });

  protected readonly bodyHeightPx = computed(() =>
    Math.max(ROW_HEIGHT, this.scheduledRows().length * ROW_HEIGHT),
  );

  protected readonly dependencyArrows = computed<readonly TimelineDependencyArrowView[]>(() => {
    const edges = this.board().dependencyEdges ?? [];
    if (edges.length === 0) {
      return [];
    }

    const rowById = new Map<string, { row: TimelineRowView; index: number }>();
    this.scheduledRows().forEach((row, index) => {
      rowById.set(row.card.id, { row, index });
    });

    const arrows: TimelineDependencyArrowView[] = [];
    for (const edge of edges) {
      const src = rowById.get(edge.sourceCardId);
      const dst = rowById.get(edge.targetCardId);
      if (!src || !dst) {
        continue;
      }

      const x1 = src.row.leftPx + src.row.widthPx;
      const y1 = src.index * ROW_HEIGHT + ROW_HEIGHT / 2;
      const x2 = dst.row.leftPx;
      const y2 = dst.index * ROW_HEIGHT + ROW_HEIGHT / 2;
      const dx = Math.max(24, Math.abs(x2 - x1) * 0.45);
      const pathData = `M ${x1} ${y1} C ${x1 + dx} ${y1}, ${x2 - dx} ${y2}, ${x2} ${y2}`;
      const isConflict = src.row.endMs > dst.row.startMs;

      arrows.push({
        linkId: edge.linkId,
        sourceCardKey: src.row.card.cardKey,
        targetCardKey: dst.row.card.cardKey,
        pathData,
        isConflict,
        tooltip: isConflict
          ? `Schedule conflict: ${src.row.card.cardKey} ends after ${dst.row.card.cardKey} starts`
          : `${src.row.card.cardKey} blocks ${dst.row.card.cardKey}`,
      });
    }

    return arrows;
  });

  protected readonly conflictCount = computed(
    () => this.dependencyArrows().filter((a) => a.isConflict).length,
  );

  protected setZoom(mode: TimelineZoomMode): void {
    this.zoom.set(mode);
  }

  protected scrollToToday(): void {
    const el = this.scrollHost()?.nativeElement;
    if (!el) {
      return;
    }
    const targetLeft = Math.max(0, this.todayLineLeftPx() - el.clientWidth / 2);
    el.scrollTo({ left: targetLeft, behavior: 'smooth' });
  }

  protected toggleExpand(cardId: string, event: Event): void {
    event.stopPropagation();
    this.collapsedIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(cardId)) {
        next.delete(cardId);
      } else {
        next.add(cardId);
      }
      return next;
    });
  }

  protected scheduleCardToday(card: CardSummaryDto): void {
    if (!this.canEdit()) {
      return;
    }
    const startIso = dayMsToMiddayIso(this.todayMs);
    const dueIso = dayMsToMiddayIso(this.todayMs + 2 * MS_PER_DAY);
    this.cardDatesChanged.emit({ card, startDate: startIso, dueDate: dueIso });
  }

  protected onBarPointerDown(
    event: PointerEvent,
    row: TimelineRowView,
    mode: 'move' | 'resize-start' | 'resize-end',
  ): void {
    if (event.button !== 0) {
      return;
    }
    event.stopPropagation();

    if (!this.canEdit() || row.isRolledUp) {
      if (mode === 'move') {
        this.openCard.emit(row.card.cardKey);
      }
      return;
    }

    this.dragState.set({
      card: row.card,
      mode,
      originClientX: event.clientX,
      origStartMs: row.startMs,
      origEndMs: row.endMs,
      hadExplicitStart: !!row.card.startDate,
      hadExplicitEnd: !!row.card.dueDate,
      movedPx: 0,
      deltaDays: 0,
    });
  }

  protected onWindowPointerMove(event: PointerEvent): void {
    const drag = this.dragState();
    if (!drag) {
      return;
    }
    const dx = event.clientX - drag.originClientX;
    const deltaDays = Math.round(dx / this.dayWidthPx());
    this.dragState.set({
      ...drag,
      movedPx: Math.max(drag.movedPx, Math.abs(dx)),
      deltaDays,
    });
  }

  protected onWindowPointerUp(_event: PointerEvent): void {
    const drag = this.dragState();
    if (!drag) {
      return;
    }
    this.dragState.set(null);

    if (drag.mode === 'move' && drag.movedPx < 4) {
      this.openCard.emit(drag.card.cardKey);
      return;
    }

    if (drag.deltaDays === 0) {
      return;
    }

    let nextStartMs = drag.origStartMs;
    let nextEndMs = drag.origEndMs;
    if (drag.mode === 'move') {
      nextStartMs += drag.deltaDays * MS_PER_DAY;
      nextEndMs += drag.deltaDays * MS_PER_DAY;
    } else if (drag.mode === 'resize-start') {
      nextStartMs = Math.min(drag.origEndMs, drag.origStartMs + drag.deltaDays * MS_PER_DAY);
    } else if (drag.mode === 'resize-end') {
      nextEndMs = Math.max(drag.origStartMs, drag.origEndMs + drag.deltaDays * MS_PER_DAY);
    }

    const emitStart =
      drag.mode === 'resize-start' ||
      drag.hadExplicitStart ||
      (drag.mode === 'move' && nextStartMs !== nextEndMs);
    const emitEnd = drag.mode === 'resize-end' || drag.hadExplicitEnd || drag.mode === 'move';

    this.cardDatesChanged.emit({
      card: drag.card,
      startDate: emitStart ? dayMsToMiddayIso(nextStartMs) : null,
      dueDate: emitEnd ? dayMsToMiddayIso(nextEndMs) : null,
    });
  }

  protected onWindowPointerCancel(): void {
    this.dragState.set(null);
  }
}
