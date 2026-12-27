import type { BoardFilterGroup } from '../utils/board-filter';
import type {
  BoardCardSortDirection,
  BoardCardSortField,
  CardPriority,
  ColumnStage,
} from './board.models';
import type { ActiveTimerDto } from './card.models';

export interface SearchBoardHitDto {
  readonly id: string;
  readonly title: string;
  readonly keyPrefix: string;
  readonly icon: string;
  readonly accentColor: string;
  readonly description: string | null;
}

export interface SearchCardHitDto {
  readonly cardId: string;
  readonly boardId: string;
  readonly boardTitle: string;
  readonly boardAccentColor: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnTitle: string;
  readonly priority: CardPriority;
  readonly dueDate: string | null;
  readonly matchReason: string;
  readonly matchSnippet: string | null;
}

export interface GlobalSearchResultDto {
  readonly boards: readonly SearchBoardHitDto[];
  readonly cards: readonly SearchCardHitDto[];
}

export interface FocusCardItemDto {
  readonly cardId: string;
  readonly boardId: string;
  readonly boardTitle: string;
  readonly boardAccentColor: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnId: string;
  readonly columnTitle: string;
  readonly columnStage: ColumnStage;
  readonly doneColumnId: string | null;
  readonly priority: CardPriority;
  readonly startDate: string | null;
  readonly dueDate: string | null;
  readonly storyPoints: number | null;
  readonly isBlocked: boolean;
  readonly totalTrackedSeconds: number;
  readonly hasRunningTimer: boolean;
  readonly timeTrackingEnabled: boolean;
}

export interface MyFocusResponseDto {
  readonly overdue: readonly FocusCardItemDto[];
  readonly dueToday: readonly FocusCardItemDto[];
  readonly upcoming: readonly FocusCardItemDto[];
  readonly inProgressAndOther: readonly FocusCardItemDto[];
  readonly activeTimer: ActiveTimerDto | null;
}

export interface BoardFilterPreset {
  readonly searchQuery?: string;
  readonly priority?: CardPriority | null;
  readonly labelId?: string | null;
  readonly assigneeId?: string | null;
  readonly workTypeId?: string | null;
  readonly parentCardId?: string | null;
  readonly dueState?: 'all' | 'overdue' | 'dueToday' | 'dueSoon' | 'unscheduled';
  readonly groupBy?:
    'none' | 'custom' | 'epic' | 'workType' | 'priority' | 'assignee' | 'label' | 'flagged';
  readonly boardSortField?: BoardCardSortField;
  readonly boardSortDirection?: BoardCardSortDirection;
  readonly filterGroup?: BoardFilterGroup | null;
  readonly listColumns?: readonly string[] | null;
  readonly calendarShowCompleted?: boolean;
}
