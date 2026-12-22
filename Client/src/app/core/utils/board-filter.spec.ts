import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  CardRecurrenceFrequencies,
  ColumnStages,
  CustomFieldTypes,
} from '../models/board.models';
import { CardSummaryDto } from '../models/card.models';
import {
  BoardFilterGroup,
  countActiveFilterRules,
  createEmptyFilterGroup,
  createFilterEvaluationContext,
  createFilterRule,
  decodeFilterGroupParam,
  encodeFilterGroupParam,
  evaluateFilterGroup,
  formatFilterGroupSummary,
  getFilterFieldDefinitions,
  hasActiveFilterGroup,
  normalizeSavedFilterGroup,
  pruneFilterGroup,
} from './board-filter';

describe('board-filter', () => {
  const now = new Date('2026-12-21T12:00:00.000Z').getTime();

  const board: BoardDetailDto = {
    id: 'b-1',
    title: 'Engine',
    description: null,
    keyPrefix: 'ENG',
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
    members: [
      {
        userId: 'u-1',
        username: 'alice',
        role: BoardRoles.Owner,
        isFavorite: false,
        folderId: null,
      },
      {
        userId: 'u-2',
        username: 'bob',
        role: BoardRoles.Editor,
        isFavorite: false,
        folderId: null,
      },
    ],
    columns: [
      {
        id: 'c-backlog',
        boardId: 'b-1',
        title: 'Backlog',
        position: '5',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Backlog,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'c-prog',
        boardId: 'b-1',
        title: 'In Progress',
        position: '7',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'c-done',
        boardId: 'b-1',
        title: 'Done',
        position: 'V',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Done,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    swimlanes: [
      {
        id: 'sw-1',
        boardId: 'b-1',
        title: 'Platform',
        position: 'V',
        color: '#0ea5e9',
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    labels: [
      { id: 'lbl-bug', boardId: 'b-1', name: 'Bug', color: '#dc2626' },
      { id: 'lbl-ui', boardId: 'b-1', name: 'UI', color: '#2563eb' },
    ],
    cards: [],
    customFields: [
      {
        id: 'cf-team',
        boardId: 'b-1',
        name: 'Team',
        fieldType: CustomFieldTypes.Dropdown,
        options: ['Core', 'Growth'],
        showOnCardFace: false,
        position: 'V',
        createdAt: '',
        modifiedAt: '',
      },
      {
        id: 'cf-flag',
        boardId: 'b-1',
        name: 'Needs QA',
        fieldType: CustomFieldTypes.Checkbox,
        options: [],
        showOnCardFace: false,
        position: 'W',
        createdAt: '',
        modifiedAt: '',
      },
    ],
    savedViews: [],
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
      recurrence: true,
      treeView: true,
      calendarView: true,
      analyticsView: true,
    },
  };

  function makeCard(
    overrides: Partial<CardSummaryDto> & { id: string; cardKey: string },
  ): CardSummaryDto {
    return {
      boardId: 'b-1',
      columnId: 'c-prog',
      swimlaneId: null,
      cardNumber: 1,
      title: 'Default Title',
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
      createdAt: '2026-12-01T10:00:00.000Z',
      modifiedAt: '2026-12-10T10:00:00.000Z',
      customFieldValues: [],
      totalTrackedSeconds: 0,
      ...overrides,
    };
  }

  const cards = [
    makeCard({
      id: '1',
      cardKey: 'ENG-1',
      title: 'Fix login crash',
      columnId: 'c-prog',
      priority: CardPriorities.Urgent,
      labelIds: ['lbl-bug', 'lbl-ui'],
      assignees: [{ userId: 'u-1', username: 'alice' }],
      dueDate: '2026-12-19T12:00:00.000Z',
      storyPoints: 5,
      isBlocked: true,
      activeBlockerCount: 1,
      checklistItemCount: 3,
      completedChecklistItemCount: 1,
      commentCount: 4,
      totalTrackedSeconds: 3600,
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      customFieldValues: [
        {
          customFieldId: 'cf-team',
          textValue: 'Core',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
        {
          customFieldId: 'cf-flag',
          textValue: null,
          numberValue: null,
          dateValue: null,
          boolValue: true,
        },
      ],
    }),
    makeCard({
      id: '2',
      cardKey: 'ENG-2',
      title: 'Design settings header',
      columnId: 'c-backlog',
      priority: CardPriorities.High,
      labelIds: ['lbl-ui'],
      assignees: [{ userId: 'u-2', username: 'bob' }],
      dueDate: '2026-12-21T12:00:00.000Z',
      storyPoints: 3,
      swimlaneId: 'sw-1',
      checklistItemCount: 2,
      completedChecklistItemCount: 2,
      customFieldValues: [
        {
          customFieldId: 'cf-team',
          textValue: 'Growth',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
        {
          customFieldId: 'cf-flag',
          textValue: null,
          numberValue: null,
          dateValue: null,
          boolValue: false,
        },
      ],
    }),
    makeCard({
      id: '3',
      cardKey: 'ENG-3',
      title: 'Archive legacy docs',
      columnId: 'c-done',
      priority: CardPriorities.Low,
      resolution: 'Completed',
      dueDate: '2026-12-15T12:00:00.000Z',
      completedAt: '2026-12-15T18:00:00.000Z',
      storyPoints: 1,
    }),
  ];

  const ctx = createFilterEvaluationContext(board, now);

  it('ignores empty groups and incomplete draft rules', () => {
    const draftGroup: BoardFilterGroup = {
      kind: 'group',
      id: 'g-1',
      logic: 'and',
      conditions: [createFilterRule('title', 'contains', '')],
    };
    expect(hasActiveFilterGroup(draftGroup)).toBe(false);
    expect(countActiveFilterRules(draftGroup)).toBe(0);
    expect(cards.filter((c) => evaluateFilterGroup(c, draftGroup, ctx)).map((c) => c.id)).toEqual([
      '1',
      '2',
      '3',
    ]);
  });

  it('evaluates root OR and nested AND/OR groups accurately', () => {
    const orGroup: BoardFilterGroup = {
      kind: 'group',
      id: 'g-or',
      logic: 'or',
      conditions: [
        createFilterRule('column', 'is', 'c-done'),
        createFilterRule('priority', 'is', String(CardPriorities.Urgent)),
      ],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, orGroup, ctx)).map((c) => c.id)).toEqual([
      '1',
      '3',
    ]);

    const nestedGroup: BoardFilterGroup = {
      kind: 'group',
      id: 'g-root',
      logic: 'and',
      conditions: [
        createFilterRule('stage', 'is_not', String(ColumnStages.Done)),
        {
          kind: 'group',
          id: 'g-sub',
          logic: 'or',
          conditions: [
            createFilterRule('blocked', 'is_true'),
            createFilterRule('swimlane', 'is', 'sw-1'),
          ],
        },
      ],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, nestedGroup, ctx)).map((c) => c.id)).toEqual([
      '1',
      '2',
    ]);
  });

  it('supports dueState, labels has_all/has_none, recurrence, checklists, numeric, date, and custom fields', () => {
    const overdueOnly: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('dueState', 'is', 'overdue')],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, overdueOnly, ctx)).map((c) => c.id)).toEqual([
      '1',
    ]);

    const dueTodayOnly: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('dueState', 'is', 'dueToday')],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, dueTodayOnly, ctx)).map((c) => c.id)).toEqual(
      ['2'],
    );

    const labelsAll: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('labels', 'has_all', undefined, ['lbl-bug', 'lbl-ui'])],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, labelsAll, ctx)).map((c) => c.id)).toEqual([
      '1',
    ]);

    const repeatingAndPoints: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [
        createFilterRule('recurrence', 'is', 'any'),
        createFilterRule('storyPoints', 'gte', 5),
        createFilterRule('trackedMinutes', 'gte', 60),
        createFilterRule('checklist', 'is', 'has_incomplete'),
        createFilterRule('cf:cf-team', 'is', 'Core'),
        createFilterRule('cf:cf-flag', 'is_true'),
      ],
    };
    expect(
      cards.filter((c) => evaluateFilterGroup(c, repeatingAndPoints, ctx)).map((c) => c.id),
    ).toEqual(['1']);

    const dueBefore: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('dueDate', 'before', '2026-12-20')],
    };
    expect(cards.filter((c) => evaluateFilterGroup(c, dueBefore, ctx)).map((c) => c.id)).toEqual([
      '1',
      '3',
    ]);
  });

  it('encodes/decodes URL query params, normalizes saved views, and formats human-readable summary', () => {
    const group: BoardFilterGroup = {
      kind: 'group',
      id: 'g-1',
      logic: 'and',
      conditions: [
        createFilterRule('column', 'is_not', 'c-done'),
        createFilterRule('title', 'contains', ''),
        {
          kind: 'group',
          id: 'g-2',
          logic: 'or',
          conditions: [
            createFilterRule('priority', 'is', String(CardPriorities.High)),
            createFilterRule('labels', 'has_any', undefined, ['lbl-bug']),
          ],
        },
      ],
    };

    const encoded = encodeFilterGroupParam(group);
    expect(encoded).toBeTruthy();

    const decoded = decodeFilterGroupParam(encoded);
    expect(decoded.logic).toBe('and');
    expect(countActiveFilterRules(decoded)).toBe(3);

    const fields = getFilterFieldDefinitions(board);
    expect(formatFilterGroupSummary(decoded, fields)).toBe(
      'Status is not Done AND (Priority is High OR Labels has any of Bug)',
    );

    expect(decodeFilterGroupParam('not-valid-json').conditions.length).toBe(0);

    const pruned = pruneFilterGroup(group);
    expect(pruned.conditions.length).toBe(2);
    const normalized = normalizeSavedFilterGroup(JSON.parse(JSON.stringify(pruned)));
    expect(countActiveFilterRules(normalized)).toBe(3);
  });

  it('filters cards by flagged boolean field', () => {
    const ctx = createFilterEvaluationContext(board, now);
    const fields = getFilterFieldDefinitions(board);
    const flaggedCard: CardSummaryDto = {
      id: 'f-1',
      boardId: 'b-1',
      columnId: 'c-prog',
      swimlaneId: null,
      cardNumber: 10,
      cardKey: 'ENG-10',
      title: 'Impeded task',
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
      isFlagged: true,
      flagNote: 'Waiting on review',
    };
    const normalCard: CardSummaryDto = {
      ...flaggedCard,
      id: 'f-2',
      cardNumber: 11,
      cardKey: 'ENG-11',
      isFlagged: false,
      flagNote: null,
    };

    const onlyFlagged: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('flagged', 'is_true')],
    };
    expect(
      [flaggedCard, normalCard]
        .filter((c) => evaluateFilterGroup(c, onlyFlagged, ctx))
        .map((c) => c.id),
    ).toEqual(['f-1']);
    expect(formatFilterGroupSummary(onlyFlagged, fields)).toBe('Flagged is yes');

    const notFlagged: BoardFilterGroup = {
      ...createEmptyFilterGroup('and'),
      conditions: [createFilterRule('flagged', 'is_false')],
    };
    expect(
      [flaggedCard, normalCard]
        .filter((c) => evaluateFilterGroup(c, notFlagged, ctx))
        .map((c) => c.id),
    ).toEqual(['f-2']);
  });
});
