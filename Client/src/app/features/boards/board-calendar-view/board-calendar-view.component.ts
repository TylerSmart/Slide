import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { Component, computed, input, model, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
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
  readonly rescheduleCard = output<{
    card: CardSummaryDto;
    startDate: string | null;
    dueDate: string;
  }>();

  readonly mode = model<CalendarMode>('month');
  readonly dateIso = model<string>('');
  readonly showCompleted = model<boolean>(false);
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
          return iso >= lower && iso <= upper;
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

  protected onDropOnDay(event: CdkDragDrop<string>): void {
    if (!this.canEdit()) {
      return;
    }

    const card = event.item.data as CardSummaryDto;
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

    const anchorIso = (card.dueDate ?? card.startDate)!.slice(0, 10);
    const deltaDays = diffIsoDays(anchorIso, targetIso);
    if (deltaDays === 0) {
      return;
    }

    const nextDueIso = addDaysToIso(anchorIso, deltaDays);
    const nextStartIso = card.startDate
      ? `${addDaysToIso(card.startDate.slice(0, 10), deltaDays)}T12:00:00.000Z`
      : null;

    this.rescheduleCard.emit({
      card,
      startDate: nextStartIso,
      dueDate: `${nextDueIso}T12:00:00.000Z`,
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
