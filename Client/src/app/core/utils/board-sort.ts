import {
  BoardCardSortDirection,
  BoardCardSortField,
  BoardDetailDto,
  BoardSummaryDto,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import { compareOrdinal } from './ordinal';

export type { BoardCardSortDirection, BoardCardSortField };

export interface BoardCardSortState {
  readonly field: BoardCardSortField;
  readonly direction: BoardCardSortDirection;
}

export interface BoardCardSortOption {
  readonly field: BoardCardSortField;
  readonly label: string;
  readonly shortLabel: string;
  readonly icon: string;
  readonly ascLabel: string;
  readonly descLabel: string;
  readonly featureFlag?: 'dates' | 'priority' | 'columnAge' | 'storyPoints';
}

export const BOARD_CARD_SORT_FIELDS: readonly BoardCardSortField[] = [
  'manual',
  'createdAt',
  'dueDate',
  'modifiedAt',
  'priority',
  'title',
  'cardKey',
  'inColumn',
  'storyPoints',
];

export const BOARD_CARD_SORT_OPTIONS: readonly BoardCardSortOption[] = [
  {
    field: 'manual',
    label: 'Manual (drag & drop)',
    shortLabel: 'Manual',
    icon: 'drag_indicator',
    ascLabel: 'Custom order',
    descLabel: 'Custom order',
  },
  {
    field: 'createdAt',
    label: 'Date created',
    shortLabel: 'Created',
    icon: 'schedule',
    ascLabel: 'Oldest first',
    descLabel: 'Newest first',
  },
  {
    field: 'dueDate',
    label: 'Due date',
    shortLabel: 'Due date',
    icon: 'event',
    ascLabel: 'Soonest first',
    descLabel: 'Latest first',
    featureFlag: 'dates',
  },
  {
    field: 'modifiedAt',
    label: 'Last updated',
    shortLabel: 'Updated',
    icon: 'update',
    ascLabel: 'Least recently updated',
    descLabel: 'Recently updated',
  },
  {
    field: 'priority',
    label: 'Priority',
    shortLabel: 'Priority',
    icon: 'flag',
    ascLabel: 'Low to urgent',
    descLabel: 'Urgent to low',
    featureFlag: 'priority',
  },
  {
    field: 'title',
    label: 'Title',
    shortLabel: 'Title',
    icon: 'sort_by_alpha',
    ascLabel: 'A to Z',
    descLabel: 'Z to A',
  },
  {
    field: 'cardKey',
    label: 'Card number',
    shortLabel: 'Card #',
    icon: 'tag',
    ascLabel: 'Lowest first',
    descLabel: 'Highest first',
  },
  {
    field: 'inColumn',
    label: 'Time in column',
    shortLabel: 'In column',
    icon: 'hourglass_bottom',
    ascLabel: 'Shortest first',
    descLabel: 'Longest first',
    featureFlag: 'columnAge',
  },
  {
    field: 'storyPoints',
    label: 'Story points',
    shortLabel: 'Points',
    icon: 'toll',
    ascLabel: 'Lowest first',
    descLabel: 'Highest first',
    featureFlag: 'storyPoints',
  },
];

const BOARD_SORT_STORAGE_PREFIX = 'slide.board.sort.';

export function defaultBoardSortDirection(field: BoardCardSortField): BoardCardSortDirection {
  switch (field) {
    case 'createdAt':
    case 'modifiedAt':
    case 'priority':
    case 'inColumn':
    case 'storyPoints':
      return 'desc';
    default:
      return 'asc';
  }
}

export function normalizeBoardSortField(value: string | null | undefined): BoardCardSortField {
  if (!value) {
    return 'manual';
  }
  const trimmed = value.trim().toLowerCase();
  const match = BOARD_CARD_SORT_FIELDS.find((f) => f.toLowerCase() === trimmed);
  return match ?? 'manual';
}

export function normalizeBoardSortDirection(
  field: BoardCardSortField,
  direction: string | null | undefined,
): BoardCardSortDirection {
  if (field === 'manual') {
    return 'asc';
  }
  const trimmed = direction?.trim().toLowerCase();
  if (trimmed === 'asc' || trimmed === 'desc') {
    return trimmed;
  }
  return defaultBoardSortDirection(field);
}

export function getBoardSortOption(field: BoardCardSortField): BoardCardSortOption {
  return BOARD_CARD_SORT_OPTIONS.find((opt) => opt.field === field) ?? BOARD_CARD_SORT_OPTIONS[0];
}

export function boardSortDirectionLabel(
  field: BoardCardSortField,
  direction: BoardCardSortDirection,
): string {
  const opt = getBoardSortOption(field);
  return direction === 'desc' ? opt.descLabel : opt.ascLabel;
}

export function boardSortChipLabel(field: BoardCardSortField): string {
  return field === 'manual' ? 'Sort' : getBoardSortOption(field).shortLabel;
}

function compareTimestamp(aIso: string, bIso: string, dirSign: number): number {
  const aMs = Date.parse(aIso);
  const bMs = Date.parse(bIso);
  if (Number.isNaN(aMs) && Number.isNaN(bMs)) {
    return 0;
  }
  if (Number.isNaN(aMs)) {
    return 1;
  }
  if (Number.isNaN(bMs)) {
    return -1;
  }
  return dirSign * (aMs - bMs);
}

function compareNullableTimestamp(
  aIso: string | null | undefined,
  bIso: string | null | undefined,
  dirSign: number,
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
  return dirSign * (aMs - bMs);
}

function compareNullableNumber(
  aVal: number | null | undefined,
  bVal: number | null | undefined,
  dirSign: number,
): number {
  const aMissing = aVal === null || aVal === undefined || Number.isNaN(aVal);
  const bMissing = bVal === null || bVal === undefined || Number.isNaN(bVal);
  if (aMissing && bMissing) {
    return 0;
  }
  if (aMissing) {
    return 1;
  }
  if (bMissing) {
    return -1;
  }
  return dirSign * (aVal - bVal);
}

export function compareCardsByBoardSort(
  a: CardSummaryDto,
  b: CardSummaryDto,
  field: BoardCardSortField,
  direction: BoardCardSortDirection,
): number {
  const normField = normalizeBoardSortField(field);
  const normDir = normalizeBoardSortDirection(normField, direction);
  const dirSign = normDir === 'desc' ? -1 : 1;

  let primary = 0;
  switch (normField) {
    case 'manual':
      primary = compareOrdinal(a.position, b.position);
      break;
    case 'createdAt':
      primary = compareTimestamp(a.createdAt, b.createdAt, dirSign);
      break;
    case 'modifiedAt':
      primary = compareTimestamp(a.modifiedAt, b.modifiedAt, dirSign);
      break;
    case 'dueDate':
      primary = compareNullableTimestamp(a.dueDate, b.dueDate, dirSign);
      break;
    case 'priority': {
      const aNone = a.priority === 0;
      const bNone = b.priority === 0;
      if (aNone && bNone) {
        primary = 0;
      } else if (aNone) {
        primary = 1;
      } else if (bNone) {
        primary = -1;
      } else {
        primary = dirSign * (a.priority - b.priority);
      }
      break;
    }
    case 'title':
      primary = dirSign * a.title.localeCompare(b.title, undefined, { sensitivity: 'base' });
      break;
    case 'cardKey':
      primary = dirSign * (a.cardNumber - b.cardNumber);
      break;
    case 'inColumn': {
      const aEntered = a.columnEnteredAt || a.createdAt;
      const bEntered = b.columnEnteredAt || b.createdAt;
      primary = compareTimestamp(aEntered, bEntered, normDir === 'desc' ? 1 : -1);
      break;
    }
    case 'storyPoints':
      primary = compareNullableNumber(a.storyPoints, b.storyPoints, dirSign);
      break;
  }

  if (primary !== 0) {
    return primary;
  }

  const posCmp = compareOrdinal(a.position, b.position);
  if (posCmp !== 0) {
    return posCmp;
  }

  const numCmp = a.cardNumber - b.cardNumber;
  if (numCmp !== 0) {
    return numCmp;
  }

  return a.id < b.id ? -1 : a.id > b.id ? 1 : 0;
}

export function resolveBoardDefaultSort(
  board?: Pick<BoardDetailDto | BoardSummaryDto, 'featureSettings'> | null,
): BoardCardSortState {
  const rawField = board?.featureSettings?.defaultCardSortField;
  const field = normalizeBoardSortField(rawField);
  if (field === 'manual') {
    return { field: 'manual', direction: 'asc' };
  }
  return {
    field,
    direction: normalizeBoardSortDirection(field, board?.featureSettings?.defaultCardSortDirection),
  };
}

export function readStoredBoardSort(boardId: string | null | undefined): BoardCardSortState | null {
  if (!boardId || typeof localStorage === 'undefined') {
    return null;
  }
  try {
    const raw = localStorage.getItem(`${BOARD_SORT_STORAGE_PREFIX}${boardId}`);
    if (!raw) {
      return null;
    }
    const parsed = JSON.parse(raw) as { field?: string; direction?: string };
    const field = normalizeBoardSortField(parsed.field);
    return {
      field,
      direction: normalizeBoardSortDirection(field, parsed.direction),
    };
  } catch {
    return null;
  }
}

export function writeStoredBoardSort(
  boardId: string | null | undefined,
  state: BoardCardSortState | null,
): void {
  if (!boardId || typeof localStorage === 'undefined') {
    return;
  }
  try {
    const key = `${BOARD_SORT_STORAGE_PREFIX}${boardId}`;
    if (!state) {
      localStorage.removeItem(key);
      return;
    }
    const field = normalizeBoardSortField(state.field);
    const direction = normalizeBoardSortDirection(field, state.direction);
    localStorage.setItem(key, JSON.stringify({ field, direction }));
  } catch {
    // Ignore storage quota / privacy mode errors
  }
}
