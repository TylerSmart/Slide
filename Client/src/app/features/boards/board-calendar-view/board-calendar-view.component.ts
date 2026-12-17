import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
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

@Component({
  selector: 'app-board-calendar-view',
  imports: [CdkDropListGroup, CdkDropList, CdkDrag, MatButtonModule, MatIconModule],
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

  protected readonly mode = signal<CalendarMode>('month');
  protected readonly cursorDate = signal<Date>(new Date());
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
    const cards = this.cards().filter((c) => c.dueDate || c.startDate);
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
        .sort((a, b) => b.priority - a.priority || a.cardNumber - b.cardNumber);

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

  protected readonly unscheduledCards = computed(() =>
    this.cards()
      .filter((c) => !c.dueDate && !c.startDate)
      .sort((a, b) => b.priority - a.priority || a.cardNumber - b.cardNumber),
  );

  protected setMode(mode: CalendarMode): void {
    this.mode.set(mode);
  }

  protected navigate(direction: -1 | 1): void {
    const cur = this.cursorDate();
    if (this.mode() === 'month') {
      this.cursorDate.set(new Date(cur.getFullYear(), cur.getMonth() + direction, 1));
    } else {
      this.cursorDate.set(
        new Date(cur.getFullYear(), cur.getMonth(), cur.getDate() + direction * 7),
      );
    }
  }

  protected goToToday(): void {
    this.cursorDate.set(new Date());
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

  protected isOverdue(card: CardSummaryDto): boolean {
    if (!card.dueDate || this.doneColumnIds().has(card.columnId)) {
      return false;
    }
    return card.dueDate.slice(0, 10) < this.todayIso;
  }

  protected isUrgentOrHigh(priority: CardPriority): boolean {
    return priority >= CardPriorities.High;
  }
}
