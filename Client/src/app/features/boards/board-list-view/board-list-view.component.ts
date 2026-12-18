import { DatePipe } from '@angular/common';
import { Component, computed, input, model, output } from '@angular/core';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  BoardCustomFieldDto,
  BoardDetailDto,
  CardPriorities,
  CardPriority,
  CustomFieldTypes,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { formatDurationSeconds } from '../../../core/services/time-tracking/time-tracking.service';
import { compareOrdinal } from '../../../core/utils/ordinal';

export type ListSortField =
  'cardKey' | 'title' | 'column' | 'priority' | 'dueDate' | 'storyPoints' | 'tracked';

export function defaultListSortAscending(field: ListSortField): boolean {
  return field !== 'priority' && field !== 'tracked';
}

@Component({
  selector: 'app-board-list-view',
  imports: [
    DatePipe,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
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

  readonly openCard = output<string>();
  readonly toggleCardSelection = output<{ cardId: string; shiftKey: boolean }>();
  readonly inlineMoveColumn = output<{ card: CardSummaryDto; columnId: string }>();
  readonly inlineUpdateCard = output<{
    card: CardSummaryDto;
    patch: { priority?: CardPriority; dueDate?: string | null; storyPoints?: number | null };
  }>();

  readonly sortField = model<ListSortField>('column');
  readonly sortAscending = model<boolean>(true);

  protected readonly priorityOptions: readonly { value: CardPriority; label: string }[] = [
    { value: CardPriorities.None, label: 'None' },
    { value: CardPriorities.Low, label: 'Low' },
    { value: CardPriorities.Medium, label: 'Medium' },
    { value: CardPriorities.High, label: 'High' },
    { value: CardPriorities.Urgent, label: 'Urgent' },
  ];

  protected readonly orderedColumns = computed(() =>
    [...this.board().columns].sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly columnOrderMap = computed(() => {
    const map = new Map<string, { title: string; index: number }>();
    this.orderedColumns().forEach((col, idx) => map.set(col.id, { title: col.title, index: idx }));
    return map;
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

  protected setSort(field: ListSortField): void {
    if (this.sortField() === field) {
      this.sortAscending.update((v) => !v);
    } else {
      this.sortField.set(field);
      this.sortAscending.set(defaultListSortAscending(field));
    }
  }

  protected columnTitle(columnId: string): string {
    return this.columnOrderMap().get(columnId)?.title ?? 'Unknown';
  }

  protected formatDuration(seconds: number): string {
    return seconds > 0 ? formatDurationSeconds(seconds) : '—';
  }

  protected toDateInputValue(iso: string | null): string {
    return iso ? iso.slice(0, 10) : '';
  }

  protected onColumnSelect(card: CardSummaryDto, columnId: string): void {
    if (!this.canEdit() || columnId === card.columnId) {
      return;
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

  protected onDueDateChange(card: CardSummaryDto, rawDate: string): void {
    if (!this.canEdit()) {
      return;
    }
    const trimmed = rawDate.trim();
    const nextIso = trimmed ? `${trimmed}T12:00:00.000Z` : null;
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
