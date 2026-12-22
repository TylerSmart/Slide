import { APP_STORAGE_PREFIX } from '../../app.branding';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
  CustomFieldTypes,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import { MINIMAL_CHORES_FEATURES } from './board-features';
import {
  LIST_SORT_FIELDS,
  defaultListSortAscending,
  getAvailableListColumns,
  readStoredListColumns,
  resolveDisplayedListColumns,
  writeStoredListColumns,
} from './list-columns';

describe('list-columns', () => {
  const baseBoard: BoardDetailDto = {
    id: 'b-cols',
    title: 'Product',
    description: null,
    keyPrefix: 'PR',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '',
    modifiedAt: '',
    members: [],
    columns: [
      {
        id: 'c-1',
        boardId: 'b-cols',
        title: 'To Do',
        position: 'V',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    swimlanes: [],
    labels: [],
    cards: [],
    customFields: [
      {
        id: 'cf-1',
        boardId: 'b-cols',
        name: 'Component',
        fieldType: CustomFieldTypes.Text,
        options: [],
        showOnCardFace: true,
        position: 'V',
        createdAt: '',
        modifiedAt: '',
      },
    ],
    savedViews: [],
  };

  const sampleCard: CardSummaryDto = {
    id: 'card-1',
    boardId: 'b-cols',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'PR-1',
    title: 'Task',
    position: 'V',
    priority: CardPriorities.Medium,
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
    createdAt: '',
    modifiedAt: '',
    customFieldValues: [],
    totalTrackedSeconds: 0,
  };

  beforeEach(() => {
    localStorage.clear();
  });

  it('keeps default displayed columns identical to legacy counts for standard and minimal chore boards', () => {
    const standardAvailable = getAvailableListColumns(baseBoard, [sampleCard]);
    const standardDisplayed = resolveDisplayedListColumns(standardAvailable, null);
    expect(standardDisplayed).toEqual([
      'select',
      'cardKey',
      'title',
      'column',
      'inColumn',
      'priority',
      'dueDate',
      'storyPoints',
      'assignees',
      'tracked',
      'cf_cf-1',
    ]);
    expect(standardDisplayed.length).toBe(11);

    const choresBoard: BoardDetailDto = {
      ...baseBoard,
      customFields: [],
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const choresAvailable = getAvailableListColumns(choresBoard, [sampleCard]);
    expect(resolveDisplayedListColumns(choresAvailable, null)).toEqual([
      'select',
      'cardKey',
      'title',
      'column',
      'recurrence',
      'dueDate',
      'assignees',
    ]);

    const legacyChoresBoard: BoardDetailDto = {
      ...choresBoard,
      featureSettings: { ...MINIMAL_CHORES_FEATURES, dates: false },
    };
    expect(
      resolveDisplayedListColumns(getAvailableListColumns(legacyChoresBoard, [sampleCard]), null)
        .length,
    ).toBe(6);
    expect(
      resolveDisplayedListColumns(
        getAvailableListColumns(legacyChoresBoard, [
          { ...sampleCard, dueDate: '2026-12-20T12:00:00.000Z' },
        ]),
        null,
      ).length,
    ).toBe(7);
  });

  it('always retains select and required title column in canonical order when customizing', () => {
    const available = getAvailableListColumns(baseBoard, [sampleCard]);
    const resolved = resolveDisplayedListColumns(available, ['createdAt', 'stage', 'unknown']);
    expect(resolved).toEqual(['select', 'title', 'stage', 'createdAt']);
  });

  it('exposes swimlane column only when swimlanes exist or cards reference a swimlane', () => {
    expect(getAvailableListColumns(baseBoard, [sampleCard]).some((c) => c.id === 'swimlane')).toBe(
      false,
    );
    expect(
      getAvailableListColumns(baseBoard, [{ ...sampleCard, swimlaneId: 'sw-1' }]).some(
        (c) => c.id === 'swimlane',
      ),
    ).toBe(true);
  });

  it('persists and clears custom column selections in localStorage', () => {
    expect(readStoredListColumns('b-cols')).toBeNull();
    writeStoredListColumns('b-cols', ['cardKey', 'title', 'stage', 'stage']);
    expect(localStorage.getItem(`${APP_STORAGE_PREFIX}.board.listColumns.b-cols`)).toBe(
      JSON.stringify(['cardKey', 'title', 'stage']),
    );
    expect(readStoredListColumns('b-cols')).toEqual(['cardKey', 'title', 'stage']);

    writeStoredListColumns('b-cols', null);
    expect(readStoredListColumns('b-cols')).toBeNull();
  });

  it('shows flagged column automatically only when any card is flagged', () => {
    expect(
      resolveDisplayedListColumns(getAvailableListColumns(baseBoard, [sampleCard]), null),
    ).not.toContain('flagged');
    expect(
      resolveDisplayedListColumns(
        getAvailableListColumns(baseBoard, [{ ...sampleCard, isFlagged: true }]),
        null,
      ),
    ).toContain('flagged');
  });

  it('defines default sort directions for all 25 sort fields', () => {
    expect(LIST_SORT_FIELDS.length).toBe(25);
    expect(defaultListSortAscending('priority')).toBe(false);
    expect(defaultListSortAscending('tracked')).toBe(false);
    expect(defaultListSortAscending('inColumn')).toBe(false);
    expect(defaultListSortAscending('blocked')).toBe(false);
    expect(defaultListSortAscending('flagged')).toBe(false);
    expect(defaultListSortAscending('comments')).toBe(false);
    expect(defaultListSortAscending('createdAt')).toBe(false);
    expect(defaultListSortAscending('cardKey')).toBe(true);
    expect(defaultListSortAscending('title')).toBe(true);
    expect(defaultListSortAscending('dueDate')).toBe(true);
    expect(defaultListSortAscending('recurrence')).toBe(true);
  });
});
