import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { Component, computed, input, model, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  BoardDetailDto,
  CardPriorities,
  CardPriority,
  ColumnStages,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';

export type CalendarMode = 'month' | 'week';

export interface CalendarDayCell {
  readonly date: Date;
  readonly isoDate: string;
  readonly dayNumber: number;
  readonly inCurrentMonth: boolean;
  readonly isToday: boolean;
  readonly cards: readonly CardSummaryDto[];
}

export interface CalendarWeekSpanBar {
  readonly card: CardSummaryDto;
  readonly colStart: number;
  readonly colSpan: number;
  readonly lane: number;
  readonly startsInWeek: boolean;
  readonly endsInWeek: boolean;
  readonly anchorDayIso: string;
}

export interface CalendarWeekRow {
  readonly weekStartIso: string;
  readonly days: readonly CalendarDayCell[];
  readonly spans: readonly CalendarWeekSpanBar[];
  readonly laneCount: number;
}

interface CalendarDragPayload {
  readonly card: CardSummaryDto;
  readonly originIso?: string;
}

function unwrapCalendarDrag(raw: CardSummaryDto | CalendarDragPayload): CalendarDragPayload {
  if ('card' in raw && typeof raw.card === 'object' && raw.card !== null) {
    return raw;
  }
  return { card: raw as CardSummaryDto };
}

const UNSCHEDULED_COLLAPSED_STORAGE_KEY = 'slide.calendar.unscheduledCollapsed';

function readStoredUnscheduledCollapsed(): boolean {
  try {
    return (
      typeof localStorage !== 'undefined' &&
      localStorage.getItem(UNSCHEDULED_COLLAPSED_STORAGE_KEY) === '1'
    );
  } catch {
    return false;
  }
}

function writeStoredUnscheduledCollapsed(collapsed: boolean): void {
  try {
    if (typeof localStorage !== 'undefined') {
      localStorage.setItem(UNSCHEDULED_COLLAPSED_STORAGE_KEY, collapsed ? '1' : '0');
    }
  } catch {
    // Ignore storage access errors in restricted browser contexts.
  }
}

const WEEKDAY_HEADERS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'] as const;

function toLocalIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function parseLocalIsoDate(iso: string): Date | null {
  const trimmed = iso.trim();
  if (!/^\d{4}-\d{2}-\d{2}$/.test(trimmed)) {
    return null;
  }
  const [y, m, d] = trimmed.split('-').map((n) => Number(n));
  const dt = new Date(y, m - 1, d);
  if (dt.getFullYear() !== y || dt.getMonth() !== m - 1 || dt.getDate() !== d) {
    return null;
  }
  return dt;
}

function isSameCalendarWeek(a: Date, b: Date): boolean {
  const startA = new Date(a.getFullYear(), a.getMonth(), a.getDate() - a.getDay());
  const startB = new Date(b.getFullYear(), b.getMonth(), b.getDate() - b.getDay());
  return (
    startA.getFullYear() === startB.getFullYear() &&
    startA.getMonth() === startB.getMonth() &&
    startA.getDate() === startB.getDate()
  );
}

function parseIsoDayMiddayUtc(isoDay: string): Date {
  const [y, m, d] = isoDay.split('-').map((n) => Number(n));
  return new Date(Date.UTC(y, m - 1, d, 12, 0, 0));
}

function addDaysToIso(isoDay: string, deltaDays: number): string {
  const dt = parseIsoDayMiddayUtc(isoDay);
  dt.setUTCDate(dt.getUTCDate() + deltaDays);
  return dt.toISOString().slice(0, 10);
}

function diffIsoDays(fromIso: string, toIso: string): number {
  const msPerDay = 86_400_000;
  return Math.round(
    (parseIsoDayMiddayUtc(toIso).getTime() - parseIsoDayMiddayUtc(fromIso).getTime()) / msPerDay,
  );
}

function compareCalendarCards(
  a: CardSummaryDto,
  b: CardSummaryDto,
  doneIds: ReadonlySet<string>,
): number {
  const doneDiff = Number(doneIds.has(a.columnId)) - Number(doneIds.has(b.columnId));
  if (doneDiff !== 0) {
    return doneDiff;
  }
  return b.priority - a.priority || a.cardNumber - b.cardNumber;
}

@Component({
  selector: 'app-board-calendar-view',
  imports: [
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    MatButtonModule,
    MatButtonToggleModule,
    MatIconModule,
    MatTooltipModule,
  ],
  templateUrl: './board-calendar-view.component.html',
  styleUrl: './board-calendar-view.component.scss',
})
export class BoardCalendarViewComponent {
  readonly board = input.required<BoardDetailDto>();
  readonly cards = input.required<readonly CardSummaryDto[]>();
  readonly canEdit = input<boolean>(false);

  readonly openCard = output<string>();
  readonly createCardForDate = output<string>();
  readonly rescheduleCard = output<{
    card: CardSummaryDto;
    startDate: string | null;
    dueDate: string | null;
  }>();

  readonly mode = model<CalendarMode>('month');
  readonly dateIso = model<string>('');
  readonly showCompleted = model<boolean>(false);

  protected readonly unscheduledCollapsed = signal<boolean>(readStoredUnscheduledCollapsed());
  protected readonly cursorDate = computed<Date>(
    () => parseLocalIsoDate(this.dateIso()) ?? new Date(),
  );
  protected readonly weekdays = WEEKDAY_HEADERS;

  private readonly todayIso = toLocalIsoDate(new Date());

  protected readonly doneColumnIds = computed(
    () =>
      new Set(
        this.board()
          .columns.filter((c) => c.stage === ColumnStages.Done)
          .map((c) => c.id),
      ),
  );

  protected readonly completedCount = computed(() => {
    const doneIds = this.doneColumnIds();
    return this.cards().filter((c) => doneIds.has(c.columnId)).length;
  });

  protected readonly hiddenCompletedUnscheduledCount = computed(() => {
    if (this.showCompleted()) {
      return 0;
    }
    const doneIds = this.doneColumnIds();
    return this.cards().filter((c) => !c.dueDate && !c.startDate && doneIds.has(c.columnId)).length;
  });

  protected readonly visibleCards = computed(() => {
    const allCards = this.cards();
    if (this.showCompleted()) {
      return allCards;
    }
    const doneIds = this.doneColumnIds();
    return allCards.filter((c) => !doneIds.has(c.columnId));
  });

  protected readonly completedToggleLabel = computed(() => {
    const count = this.completedCount();
    return count > 0 ? `Show completed (${count})` : 'Show completed';
  });

  protected readonly completedToggleTooltip = computed(() => {
    const count = this.completedCount();
    if (this.showCompleted()) {
      return 'Hide completed items from calendar';
    }
    return count > 0
      ? `Show ${count} hidden completed ${count === 1 ? 'item' : 'items'}`
      : 'Show completed items on calendar';
  });

  protected readonly periodLabel = computed(() => {
    const cur = this.cursorDate();
    if (this.mode() === 'month') {
      return cur.toLocaleDateString(undefined, { month: 'long', year: 'numeric' });
    }
    const start = new Date(cur.getFullYear(), cur.getMonth(), cur.getDate() - cur.getDay());
    const end = new Date(start.getFullYear(), start.getMonth(), start.getDate() + 6);
    return `${start.toLocaleDateString(undefined, { month: 'short', day: 'numeric' })} - ${end.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' })}`;
  });

  protected readonly days = computed<CalendarDayCell[]>(() => {
    const cur = this.cursorDate();
    const doneIds = this.doneColumnIds();
    const cards = this.visibleCards().filter((c) => c.dueDate || c.startDate);
    const cells: CalendarDayCell[] = [];

    let startDate: Date;
    let totalDays: number;
    if (this.mode() === 'week') {
      startDate = new Date(cur.getFullYear(), cur.getMonth(), cur.getDate() - cur.getDay());
      totalDays = 7;
    } else {
      const monthFirst = new Date(cur.getFullYear(), cur.getMonth(), 1);
      startDate = new Date(
        monthFirst.getFullYear(),
        monthFirst.getMonth(),
        1 - monthFirst.getDay(),
      );
      totalDays = 42;
    }

    for (let i = 0; i < totalDays; i++) {
      const d = new Date(startDate.getFullYear(), startDate.getMonth(), startDate.getDate() + i);
      const iso = toLocalIsoDate(d);
      const dayCards = cards
        .filter((card) => {
          const spanStart = (card.startDate ?? card.dueDate)!.slice(0, 10);
          const spanEnd = (card.dueDate ?? card.startDate)!.slice(0, 10);
          const lower = spanStart <= spanEnd ? spanStart : spanEnd;
          const upper = spanStart <= spanEnd ? spanEnd : spanStart;
          if (lower < upper) {
            return false;
          }
          return iso === lower;
        })
        .sort((a, b) => compareCalendarCards(a, b, doneIds));

      cells.push({
        date: d,
        isoDate: iso,
        dayNumber: d.getDate(),
        inCurrentMonth: d.getMonth() === cur.getMonth(),
        isToday: iso === this.todayIso,
        cards: dayCards,
      });
    }

    return cells;
  });

  protected readonly weeks = computed<CalendarWeekRow[]>(() => {
    const allDays = this.days();
    const doneIds = this.doneColumnIds();
    const multiDayCards = this.visibleCards()
      .filter((card) => {
        if (!card.startDate && !card.dueDate) {
          return false;
        }
        const rawStart = (card.startDate ?? card.dueDate)!.slice(0, 10);
        const rawEnd = (card.dueDate ?? card.startDate)!.slice(0, 10);
        const lower = rawStart <= rawEnd ? rawStart : rawEnd;
        const upper = rawStart <= rawEnd ? rawEnd : rawStart;
        return lower < upper;
      })
      .sort((a, b) => compareCalendarCards(a, b, doneIds));

    const result: CalendarWeekRow[] = [];
    for (let i = 0; i < allDays.length; i += 7) {
      const weekDays = allDays.slice(i, i + 7);
      if (weekDays.length === 0) {
        continue;
      }
      const weekStartIso = weekDays[0].isoDate;
      const weekEndIso = weekDays[weekDays.length - 1].isoDate;

      const overlapping = multiDayCards
        .map((card) => {
          const rawStart = (card.startDate ?? card.dueDate)!.slice(0, 10);
          const rawEnd = (card.dueDate ?? card.startDate)!.slice(0, 10);
          const lower = rawStart <= rawEnd ? rawStart : rawEnd;
          const upper = rawStart <= rawEnd ? rawEnd : rawStart;
          if (upper < weekStartIso || lower > weekEndIso) {
            return null;
          }
          const clampedStart = lower < weekStartIso ? weekStartIso : lower;
          const clampedEnd = upper > weekEndIso ? weekEndIso : upper;
          const colStart = diffIsoDays(weekStartIso, clampedStart) + 1;
          const colSpan = diffIsoDays(clampedStart, clampedEnd) + 1;
          return {
            card,
            colStart,
            colSpan,
            startsInWeek: lower >= weekStartIso,
            endsInWeek: upper <= weekEndIso,
            anchorDayIso: clampedStart,
          };
        })
        .filter((s): s is Omit<CalendarWeekSpanBar, 'lane'> => s !== null)
        .sort((a, b) => a.colStart - b.colStart || b.colSpan - a.colSpan);

      const laneEnds: number[] = [];
      const spans: CalendarWeekSpanBar[] = [];
      for (const item of overlapping) {
        const endCol = item.colStart + item.colSpan - 1;
        let laneIndex = laneEnds.findIndex((occupiedEnd) => occupiedEnd < item.colStart);
        if (laneIndex === -1) {
          laneIndex = laneEnds.length;
          laneEnds.push(endCol);
        } else {
          laneEnds[laneIndex] = endCol;
        }
        spans.push({ ...item, lane: laneIndex });
      }

      result.push({
        weekStartIso,
        days: weekDays,
        spans,
        laneCount: Math.max(1, laneEnds.length),
      });
    }
    return result;
  });

  protected readonly unscheduledCards = computed(() => {
    const doneIds = this.doneColumnIds();
    return this.visibleCards()
      .filter((c) => !c.dueDate && !c.startDate)
      .sort((a, b) => compareCalendarCards(a, b, doneIds));
  });

  protected toggleShowCompleted(): void {
    this.showCompleted.update((v) => !v);
  }

  protected setMode(mode: CalendarMode): void {
    this.mode.set(mode);
  }

  protected navigate(direction: -1 | 1): void {
    const cur = this.cursorDate();
    const now = new Date();
    if (this.mode() === 'month') {
      const next = new Date(cur.getFullYear(), cur.getMonth() + direction, 1);
      const isCurrentMonth =
        next.getFullYear() === now.getFullYear() && next.getMonth() === now.getMonth();
      this.dateIso.set(isCurrentMonth ? '' : toLocalIsoDate(next));
    } else {
      const next = new Date(cur.getFullYear(), cur.getMonth(), cur.getDate() + direction * 7);
      this.dateIso.set(isSameCalendarWeek(next, now) ? '' : toLocalIsoDate(next));
    }
  }

  protected goToToday(): void {
    this.dateIso.set('');
  }

  protected toggleUnscheduled(): void {
    const next = !this.unscheduledCollapsed();
    this.unscheduledCollapsed.set(next);
    writeStoredUnscheduledCollapsed(next);
  }

  protected onCreateForDay(isoDate: string, event: Event): void {
    event.stopPropagation();
    if (!this.canEdit()) {
      return;
    }
    this.createCardForDate.emit(isoDate);
  }

  protected onDropOnDay(event: CdkDragDrop<string>): void {
    if (!this.canEdit()) {
      return;
    }

    const payload = unwrapCalendarDrag(event.item.data as CardSummaryDto | CalendarDragPayload);
    const card = payload.card;
    const payloadOrigin = payload.originIso ?? '';
    const targetIso = event.container.data;
    if (!targetIso) {
      return;
    }

    if (!card.dueDate && !card.startDate) {
      this.rescheduleCard.emit({
        card,
        startDate: null,
        dueDate: `${targetIso}T12:00:00.000Z`,
      });
      return;
    }

    const sourceIso = (event.previousContainer.data ?? '').trim();
    const dragOriginIso = /^\d{4}-\d{2}-\d{2}$/.test(sourceIso)
      ? sourceIso
      : /^\d{4}-\d{2}-\d{2}$/.test(payloadOrigin)
        ? payloadOrigin
        : (card.startDate ?? card.dueDate)!.slice(0, 10);
    const deltaDays = diffIsoDays(dragOriginIso, targetIso);
    if (deltaDays === 0) {
      return;
    }

    const nextStartIso = card.startDate
      ? `${addDaysToIso(card.startDate.slice(0, 10), deltaDays)}T12:00:00.000Z`
      : null;
    const nextDueIso = card.dueDate
      ? `${addDaysToIso(card.dueDate.slice(0, 10), deltaDays)}T12:00:00.000Z`
      : null;

    this.rescheduleCard.emit({
      card,
      startDate: nextStartIso,
      dueDate: nextDueIso,
    });
  }

  protected onDropToUnscheduled(event: CdkDragDrop<string>): void {
    if (!this.canEdit()) {
      return;
    }

    const { card } = unwrapCalendarDrag(event.item.data as CardSummaryDto | CalendarDragPayload);
    if (!card.dueDate && !card.startDate) {
      return;
    }

    this.rescheduleCard.emit({
      card,
      startDate: null,
      dueDate: null,
    });
  }

  protected isCompleted(card: CardSummaryDto): boolean {
    return this.doneColumnIds().has(card.columnId);
  }

  protected isOverdue(card: CardSummaryDto): boolean {
    if (!card.dueDate || this.isCompleted(card)) {
      return false;
    }
    return card.dueDate.slice(0, 10) < this.todayIso;
  }

  protected isUrgentOrHigh(priority: CardPriority): boolean {
    return priority >= CardPriorities.High;
  }

  protected cardChipAriaLabel(card: CardSummaryDto): string {
    return this.isCompleted(card)
      ? `Completed: ${card.cardKey} ${card.title}`
      : `${card.cardKey} ${card.title}`;
  }

  protected cardChipTooltip(card: CardSummaryDto): string {
    if (this.isCompleted(card)) {
      const status = card.resolution?.trim()
        ? `Completed (${card.resolution.trim()})`
        : 'Completed';
      return `${status} · ${card.cardKey}: ${card.title}`;
    }
    return `${card.cardKey}: ${card.title}`;
  }
}
