import { CardPriorities } from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import {
  boardSortChipLabel,
  boardSortDirectionLabel,
  compareCardsByBoardSort,
  defaultBoardSortDirection,
  normalizeBoardSortDirection,
  normalizeBoardSortField,
  readStoredBoardSort,
  resolveBoardDefaultSort,
  writeStoredBoardSort,
} from './board-sort';

function makeCard(overrides: Partial<CardSummaryDto>): CardSummaryDto {
  return {
    id: 'card-1',
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'SLD-1',
    title: 'Sample',
    position: 'V',
    priority: CardPriorities.None,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: null,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    labelIds: [],
    assignees: [],
    checklistItemCount: 0,
    completedChecklistItemCount: 0,
    commentCount: 0,
    attachmentCount: 0,
    linkCount: 0,
    isBlocked: false,
    activeBlockerCount: 0,
    createdAt: '2026-06-01T12:00:00Z',
    modifiedAt: '2026-06-01T12:00:00Z',
    columnEnteredAt: '2026-06-01T12:00:00Z',
    customFieldValues: [],
    totalTrackedSeconds: 0,
    ...overrides,
  };
}

describe('board-sort utilities', () => {
  beforeEach(() => {
    localStorage.removeItem('slide.board.sort.b-1');
  });

  it('normalizes sort fields and default directions', () => {
    expect(normalizeBoardSortField(null)).toBe('manual');
    expect(normalizeBoardSortField('invalid')).toBe('manual');
    expect(normalizeBoardSortField('CREATEDAT')).toBe('createdAt');
    expect(normalizeBoardSortField('dueDate')).toBe('dueDate');

    expect(defaultBoardSortDirection('createdAt')).toBe('desc');
    expect(defaultBoardSortDirection('priority')).toBe('desc');
    expect(defaultBoardSortDirection('inColumn')).toBe('desc');
    expect(defaultBoardSortDirection('dueDate')).toBe('asc');
    expect(defaultBoardSortDirection('title')).toBe('asc');

    expect(normalizeBoardSortDirection('manual', 'desc')).toBe('asc');
    expect(normalizeBoardSortDirection('dueDate', null)).toBe('asc');
    expect(normalizeBoardSortDirection('createdAt', 'ASC')).toBe('asc');

    expect(boardSortChipLabel('manual')).toBe('Sort');
    expect(boardSortChipLabel('dueDate')).toBe('Due date');
    expect(boardSortDirectionLabel('inColumn', 'desc')).toBe('Longest first');
    expect(boardSortDirectionLabel('inColumn', 'asc')).toBe('Shortest first');
  });

  it('sorts cards across all fields while keeping missing dueDate/priority/storyPoints last', () => {
    const cards: CardSummaryDto[] = [
      makeCard({
        id: 'c3',
        cardNumber: 3,
        position: 'V',
        title: 'zebra',
        priority: CardPriorities.None,
        dueDate: null,
        storyPoints: null,
        createdAt: '2026-06-01T09:00:00Z',
        modifiedAt: '2026-06-05T12:00:00Z',
        columnEnteredAt: '2026-06-01T10:00:00Z',
      }),
      makeCard({
        id: 'c1',
        cardNumber: 1,
        position: 'Z',
        title: 'Alpha',
        priority: CardPriorities.Urgent,
        dueDate: '2026-06-03T12:00:00Z',
        storyPoints: 8,
        createdAt: '2026-06-03T09:00:00Z',
        modifiedAt: '2026-06-02T12:00:00Z',
        columnEnteredAt: '2026-06-04T10:00:00Z',
      }),
      makeCard({
        id: 'c2',
        cardNumber: 2,
        position: 'A',
        title: 'beta',
        priority: CardPriorities.Low,
        dueDate: '2026-06-08T12:00:00Z',
        storyPoints: 2,
        createdAt: '2026-06-02T09:00:00Z',
        modifiedAt: '2026-06-04T12:00:00Z',
        columnEnteredAt: '2026-06-02T10:00:00Z',
      }),
    ];

    const sortNumbers = (
      field: Parameters<typeof compareCardsByBoardSort>[2],
      dir: Parameters<typeof compareCardsByBoardSort>[3],
    ) =>
      [...cards].sort((a, b) => compareCardsByBoardSort(a, b, field, dir)).map((c) => c.cardNumber);

    expect(sortNumbers('manual', 'asc')).toEqual([2, 3, 1]);
    expect(sortNumbers('createdAt', 'desc')).toEqual([1, 2, 3]);
    expect(sortNumbers('createdAt', 'asc')).toEqual([3, 2, 1]);
    expect(sortNumbers('modifiedAt', 'desc')).toEqual([3, 2, 1]);
    expect(sortNumbers('dueDate', 'asc')).toEqual([1, 2, 3]);
    expect(sortNumbers('dueDate', 'desc')).toEqual([2, 1, 3]);
    expect(sortNumbers('priority', 'desc')).toEqual([1, 2, 3]);
    expect(sortNumbers('priority', 'asc')).toEqual([2, 1, 3]);
    expect(sortNumbers('title', 'asc')).toEqual([1, 2, 3]);
    expect(sortNumbers('title', 'desc')).toEqual([3, 2, 1]);
    expect(sortNumbers('cardKey', 'asc')).toEqual([1, 2, 3]);
    expect(sortNumbers('cardKey', 'desc')).toEqual([3, 2, 1]);
    expect(sortNumbers('inColumn', 'desc')).toEqual([3, 2, 1]);
    expect(sortNumbers('inColumn', 'asc')).toEqual([1, 2, 3]);
    expect(sortNumbers('storyPoints', 'desc')).toEqual([1, 2, 3]);
    expect(sortNumbers('storyPoints', 'asc')).toEqual([2, 1, 3]);
  });

  it('persists and resolves board sort preferences and defaults', () => {
    expect(readStoredBoardSort('b-1')).toBeNull();
    writeStoredBoardSort('b-1', { field: 'dueDate', direction: 'asc' });
    expect(readStoredBoardSort('b-1')).toEqual({ field: 'dueDate', direction: 'asc' });
    writeStoredBoardSort('b-1', null);
    expect(readStoredBoardSort('b-1')).toBeNull();

    expect(resolveBoardDefaultSort(null)).toEqual({ field: 'manual', direction: 'asc' });
    expect(
      resolveBoardDefaultSort({
        featureSettings: {
          priority: true,
          storyPoints: true,
          dates: true,
          coverBanner: true,
          labels: true,
          assignees: true,
          workItemTypes: true,
          hierarchy: true,
          checklists: true,
          timeTracking: true,
          attachments: true,
          links: true,
          comments: true,
          activity: true,
          columnAge: true,
          recurrence: false,
          treeView: true,
          calendarView: true,
          analyticsView: true,
          defaultCardSortField: 'createdAt',
          defaultCardSortDirection: 'desc',
        },
      }),
    ).toEqual({ field: 'createdAt', direction: 'desc' });
  });
});
