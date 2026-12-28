import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
  CustomFieldTypes,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { MINIMAL_CHORES_FEATURES } from '../../../core/utils/board-features';
import { BoardListViewComponent } from './board-list-view.component';

describe('BoardListViewComponent', () => {
  let fixture: ComponentFixture<BoardListViewComponent>;

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Roadmap',
    description: null,
    keyPrefix: 'RD',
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
        boardId: 'b-1',
        title: 'To Do',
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
        id: 'c-2',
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
    swimlanes: [],
    labels: [],
    cards: [],
    customFields: [
      {
        id: 'cf-1',
        boardId: 'b-1',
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

  function makeCard(num: number): CardSummaryDto {
    return {
      id: `card-${num}`,
      boardId: 'b-1',
      columnId: 'c-1',
      swimlaneId: null,
      cardNumber: num,
      cardKey: `RD-${num}`,
      title: `List Item Task ${num}`,
      position: `V${String(num).padStart(4, '0')}`,
      priority: CardPriorities.Medium,
      startDate: null,
      dueDate: null,
      completedAt: null,
      storyPoints: 5,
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
      customFieldValues: [
        {
          customFieldId: 'cf-1',
          textValue: 'API',
          numberValue: null,
          dateValue: null,
          boolValue: null,
        },
      ],
      totalTrackedSeconds: 125,
    };
  }

  const mockCard = makeCard(1);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardListViewComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardListViewComponent);
    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('cards', [mockCard]);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();
  });

  it('renders Material mat-table with dynamic custom fields and aligns cells with headers', () => {
    const table = fixture.nativeElement.querySelector('table[mat-table]') as HTMLTableElement;
    expect(table).toBeTruthy();

    const headers = fixture.nativeElement.querySelectorAll('th.mat-mdc-header-cell');
    const row = fixture.nativeElement.querySelector('[data-testid="list-view-row"]') as HTMLElement;
    const cells = row.querySelectorAll('td.mat-mdc-cell');
    expect(headers.length).toBe(9);
    expect(cells.length).toBe(headers.length);

    const titleTd = row.querySelector('td.col-title') as HTMLElement;
    expect(titleTd.querySelector('.title-cell-inner')).toBeTruthy();
    expect(getComputedStyle(titleTd).display).toBe('table-cell');
    expect(row.textContent).toContain('API');
  });

  it('renders rows and emits inline priority changes', () => {
    expect(fixture.nativeElement.textContent).toContain('RD-1');
    expect(fixture.nativeElement.textContent).toContain('2m 05s');

    const spy = vi.fn();
    fixture.componentInstance.inlineUpdateCard.subscribe(spy);

    const prioSelect = fixture.nativeElement.querySelector(
      '[data-testid="list-priority-select"]',
    ) as HTMLElement;
    prioSelect.click();
    fixture.detectChanges();

    const urgentOpt = Array.from(document.querySelectorAll('mat-option')).find((opt) =>
      opt.textContent?.includes('Urgent'),
    ) as HTMLElement;
    urgentOpt.click();
    fixture.detectChanges();

    expect(spy).toHaveBeenCalledWith({
      card: mockCard,
      patch: { priority: CardPriorities.Urgent },
    });
  });

  it('updates sortField and sortAscending when mat-sort-header is clicked', () => {
    const priorityHeaderBtn = fixture.nativeElement.querySelector(
      'th.col-priority .mat-sort-header-container',
    ) as HTMLElement;
    priorityHeaderBtn.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.sortField()).toBe('priority');
    expect(fixture.componentInstance.sortAscending()).toBe(false);

    const keyHeaderBtn = fixture.nativeElement.querySelector(
      'th.col-key .mat-sort-header-container',
    ) as HTMLElement;
    keyHeaderBtn.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.sortField()).toBe('cardKey');
    expect(fixture.componentInstance.sortAscending()).toBe(true);
  });

  it('supports progressive infinite loading with Load more button', () => {
    const manyCards = Array.from({ length: 35 }, (_, idx) => makeCard(idx + 1));
    fixture.componentRef.setInput('cards', manyCards);
    fixture.componentRef.setInput('pageSize', 20);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('[data-testid="list-view-row"]').length).toBe(20);
    expect(
      fixture.nativeElement.querySelector('[data-testid="list-count-summary"]')?.textContent,
    ).toContain('Showing 20 of 35 work items');

    const loadMoreBtn = fixture.nativeElement.querySelector(
      '[data-testid="list-load-more-btn"]',
    ) as HTMLButtonElement;
    expect(loadMoreBtn.textContent).toContain('Load 15 more');

    loadMoreBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelectorAll('[data-testid="list-view-row"]').length).toBe(35);
    expect(fixture.nativeElement.querySelector('[data-testid="list-load-more-btn"]')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="list-count-summary"]')?.textContent,
    ).toContain('Showing 35 of 35 work items');
  });

  it('emits toggleCardSelection for visible rows when select-all header checkbox is toggled', () => {
    const cards = [makeCard(1), makeCard(2), makeCard(3)];
    fixture.componentRef.setInput('cards', cards);
    fixture.detectChanges();

    const spy = vi.fn();
    fixture.componentInstance.toggleCardSelection.subscribe(spy);

    const selectAllInput = fixture.nativeElement.querySelector(
      '[data-testid="list-select-all-checkbox"] input',
    ) as HTMLInputElement;
    selectAllInput.click();
    fixture.detectChanges();

    expect(spy).toHaveBeenCalledTimes(3);
  });

  it('filters inline Status dropdown options to allowed workflow statuses for the card work item type', async () => {
    fixture.componentRef.setInput('board', {
      ...mockBoard,
      columns: [
        ...mockBoard.columns,
        {
          id: 'c-3',
          boardId: 'b-1',
          title: 'Review',
          position: 'G',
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
      workItemTypes: [
        {
          id: 'wit-task',
          boardId: 'b-1',
          name: 'Task',
          icon: 'check_box',
          color: '#2563eb',
          description: null,
          hierarchyLevel: 0,
          isDefault: true,
          position: 'V',
          allowedStatusIds: ['c-1', 'c-2'],
        },
      ],
    });
    fixture.componentRef.setInput('cards', [{ ...mockCard, workItemTypeId: 'wit-task' }]);
    fixture.detectChanges();

    const colSelect = fixture.nativeElement.querySelector(
      '[data-testid="list-col-select"]',
    ) as HTMLElement;
    colSelect.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const optionTexts = Array.from(document.querySelectorAll('mat-option')).map((opt) =>
      opt.textContent?.trim(),
    );
    expect(optionTexts).toEqual(['To Do', 'Done']);
    expect(optionTexts).not.toContain('Review');
  });

  it('uses Material datepicker for inline dueDate without native date inputs and emits date patches', async () => {
    expect(fixture.nativeElement.querySelectorAll('input[type="date"]').length).toBe(0);
    const dueTd = fixture.nativeElement.querySelector('td.col-due') as HTMLElement;
    expect(getComputedStyle(dueTd).display).toBe('table-cell');

    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="list-due-toggle"] button',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();

    const spy = vi.fn();
    fixture.componentInstance.inlineUpdateCard.subscribe(spy);

    toggleBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const dayCellBtn = document.querySelector(
      'button.mat-calendar-body-cell:not(.mat-calendar-body-disabled)',
    ) as HTMLButtonElement;
    expect(dayCellBtn).toBeTruthy();
    dayCellBtn.click();
    fixture.detectChanges();

    expect(spy).toHaveBeenCalledWith({
      card: mockCard,
      patch: {
        dueDate: expect.stringMatching(/^\d{4}-\d{2}-\d{2}T12:00:00\.000Z$/),
      },
    });
  });

  it('displays formatted days in column and sorts longest-in-column first by default', () => {
    const now = Date.now();
    const newerCard: CardSummaryDto = {
      ...makeCard(1),
      columnEnteredAt: new Date(now - 2 * 86_400_000).toISOString(),
    };
    const olderCard: CardSummaryDto = {
      ...makeCard(2),
      columnEnteredAt: new Date(now - 9 * 86_400_000).toISOString(),
    };
    fixture.componentRef.setInput('visibleColumns', ['cardKey', 'title', 'inColumn']);
    fixture.componentRef.setInput('cards', [newerCard, olderCard]);
    fixture.detectChanges();

    const ageHeaderBtn = fixture.nativeElement.querySelector(
      'th.col-age .mat-sort-header-container',
    ) as HTMLElement;
    expect(ageHeaderBtn).toBeTruthy();
    ageHeaderBtn.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.sortField()).toBe('inColumn');
    expect(fixture.componentInstance.sortAscending()).toBe(false);

    const renderedKeys = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="list-view-row"]'),
    ).map((el) => (el as HTMLElement).getAttribute('data-card-key'));
    expect(renderedKeys).toEqual(['RD-2', 'RD-1']);

    const renderedAges = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="list-column-age"]'),
    ).map((el) => (el as HTMLElement).textContent?.trim());
    expect(renderedAges[0]).toContain('9d');
    expect(renderedAges[1]).toContain('2d');
  });

  it('hides disabled columns on minimal chore boards and renders Repeat column', () => {
    const choresBoard: BoardDetailDto = {
      ...mockBoard,
      customFields: [],
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const choreCard: CardSummaryDto = {
      ...makeCard(1),
      customFieldValues: [],
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceIntervalDays: 7,
      recurrenceMode: CardRecurrenceModes.AfterCompletion,
      nextRequeueAt: new Date(Date.now() + 7 * 86_400_000).toISOString(),
    };
    fixture.componentRef.setInput('board', choresBoard);
    fixture.componentRef.setInput('cards', [choreCard]);
    fixture.detectChanges();

    const headers = fixture.nativeElement.querySelectorAll('th.mat-mdc-header-cell');
    const row = fixture.nativeElement.querySelector('[data-testid="list-view-row"]') as HTMLElement;
    const cells = row.querySelectorAll('td.mat-mdc-cell');
    expect(headers.length).toBe(7);
    expect(cells.length).toBe(7);
    expect(fixture.nativeElement.querySelector('th.col-priority')).toBeNull();
    expect(fixture.nativeElement.querySelector('th.col-due')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.col-age')).toBeNull();
    expect(fixture.nativeElement.querySelector('th.col-assignees')).toBeTruthy();
    const repeatBadge = row.querySelector('[data-testid="list-recurrence-badge"]') as HTMLElement;
    expect(repeatBadge).toBeTruthy();
    expect(repeatBadge.textContent).toContain('Weekly');

    // Legacy Chores board (dates=false) shows Due column only when at least one card has a dueDate
    fixture.componentRef.setInput('board', {
      ...choresBoard,
      featureSettings: { ...MINIMAL_CHORES_FEATURES, dates: false },
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelectorAll('th.mat-mdc-header-cell').length).toBe(6);
    expect(fixture.nativeElement.querySelector('th.col-due')).toBeNull();

    fixture.componentRef.setInput('cards', [{ ...choreCard, dueDate: '2026-12-18T12:00:00.000Z' }]);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelectorAll('th.mat-mdc-header-cell').length).toBe(7);
    expect(fixture.nativeElement.querySelector('th.col-due')).toBeTruthy();
  });

  it('supports file-system style Shift-click range selection, shrinking, disjoint ranges, and row Shift-click', () => {
    const cards = [1, 2, 3, 4, 5, 6].map((n) => makeCard(n));
    fixture.componentRef.setInput('cards', cards);
    fixture.componentRef.setInput('selectedCardIds', new Set<string>());
    fixture.detectChanges();

    let currentSelection = new Set<string>();
    fixture.componentInstance.toggleCardSelection.subscribe(({ cardId }) => {
      const next = new Set(currentSelection);
      if (next.has(cardId)) {
        next.delete(cardId);
      } else {
        next.add(cardId);
      }
      currentSelection = next;
      fixture.componentRef.setInput('selectedCardIds', next);
      fixture.detectChanges();
    });
    fixture.componentInstance.selectCards.subscribe((ids) => {
      currentSelection = new Set(ids);
      fixture.componentRef.setInput('selectedCardIds', currentSelection);
      fixture.detectChanges();
    });

    const getCheckboxes = () =>
      Array.from(
        fixture.nativeElement.querySelectorAll(
          '[data-testid="list-row-checkbox"] input',
        ) as NodeListOf<HTMLInputElement>,
      );

    // Click row 1 normally -> selects card-1 as anchor
    getCheckboxes()[0].click();
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1']);

    // Shift-click row 4 -> selects range 1..4
    getCheckboxes()[3].dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2', 'card-3', 'card-4']);

    // Shift-click row 2 -> shrinks range around anchor (1) to 1..2
    getCheckboxes()[1].dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2']);

    // Normal click row 5 -> adds card-5 and moves anchor to card-5
    getCheckboxes()[4].click();
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2', 'card-5']);

    // Shift-click row 6 -> adds disjoint range 5..6 while keeping 1..2
    getCheckboxes()[5].dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2', 'card-5', 'card-6']);

    // Normal click row 5 to deselect it (anchor becomes deselected), then Shift-click row 6 -> deselects 5..6
    getCheckboxes()[4].click();
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2', 'card-6']);
    getCheckboxes()[5].dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2']);

    // Reset selection, anchor on row 1, then Shift-click row 3 outside interactive controls -> selects 1..3
    currentSelection = new Set();
    fixture.componentRef.setInput('selectedCardIds', currentSelection);
    fixture.detectChanges();
    getCheckboxes()[0].click();
    fixture.detectChanges();
    const rows = fixture.nativeElement.querySelectorAll(
      '[data-testid="list-view-row"]',
    ) as NodeListOf<HTMLElement>;
    const nonInteractiveCell = rows[2].querySelector('td.col-tracked') as HTMLElement;
    nonInteractiveCell.dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    fixture.detectChanges();
    expect(Array.from(currentSelection).sort()).toEqual(['card-1', 'card-2', 'card-3']);
  });

  it('toggles additional columns via column chooser, supports show all/reset, and sorts new columns', async () => {
    const richBoard: BoardDetailDto = {
      ...mockBoard,
      labels: [{ id: 'lbl-1', boardId: 'b-1', name: 'Backend', color: '#2563eb' }],
    };
    const c1: CardSummaryDto = {
      ...makeCard(1),
      columnId: 'c-1',
      labelIds: ['lbl-1'],
      isBlocked: false,
      commentCount: 1,
      checklistItemCount: 2,
      completedChecklistItemCount: 1,
      createdAt: '2026-12-10T10:00:00.000Z',
    };
    const c2: CardSummaryDto = {
      ...makeCard(2),
      columnId: 'c-2',
      isBlocked: true,
      activeBlockerCount: 2,
      resolution: 'Completed',
      commentCount: 5,
      checklistItemCount: 2,
      completedChecklistItemCount: 2,
      createdAt: '2026-12-15T10:00:00.000Z',
    };
    fixture.componentRef.setInput('board', richBoard);
    fixture.componentRef.setInput('cards', [c1, c2]);
    fixture.detectChanges();

    const colBtn = fixture.nativeElement.querySelector(
      '[data-testid="list-columns-btn"]',
    ) as HTMLButtonElement;
    expect(colBtn).toBeTruthy();
    colBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    for (const id of ['stage', 'labels', 'blocked', 'resolution', 'comments', 'createdAt']) {
      const cbInput = document.querySelector(
        `[data-testid="list-col-toggle-${id}"] input`,
      ) as HTMLInputElement;
      expect(cbInput).toBeTruthy();
      cbInput.click();
      fixture.detectChanges();
    }

    expect(fixture.nativeElement.querySelector('th.col-stage')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.col-labels')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.col-blocked')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.col-resolution')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.mat-column-comments')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('th.mat-column-createdAt')).toBeTruthy();
    // Resolution badge is hidden from Status cell when Resolution column is visible
    expect(fixture.nativeElement.querySelector('[data-testid="list-resolution-badge"]')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="list-resolution-col-badge"]')?.textContent,
    ).toContain('Completed');
    expect(fixture.nativeElement.textContent).toContain('Backend');
    expect(fixture.nativeElement.textContent).toContain('Blocked (2)');

    // Sorting by Blocked puts blocked card first (desc)
    (
      fixture.nativeElement.querySelector(
        'th.col-blocked .mat-sort-header-container',
      ) as HTMLElement
    ).click();
    fixture.detectChanges();
    const blockedOrder = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="list-view-row"]'),
    ).map((el) => (el as HTMLElement).getAttribute('data-card-key'));
    expect(blockedOrder).toEqual(['RD-2', 'RD-1']);

    // Show all & Reset
    (
      document.querySelector('[data-testid="list-columns-show-all-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('th.col-work-type')).toBeTruthy();
    expect(fixture.componentInstance.visibleColumns()?.length).toBeGreaterThan(15);

    (document.querySelector('[data-testid="list-columns-reset-btn"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.visibleColumns()).toBeNull();
    expect(fixture.nativeElement.querySelector('th.col-stage')).toBeNull();
  });

  it('applies minimum width and single-line nowrap styles to the Repeat column', () => {
    fixture.componentRef.setInput('board', {
      ...mockBoard,
      featureSettings: MINIMAL_CHORES_FEATURES,
      customFields: [],
    });
    fixture.componentRef.setInput('cards', [
      {
        ...makeCard(1),
        recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
        recurrenceIntervalDays: 7,
      },
    ]);
    fixture.detectChanges();

    const repeatCell = fixture.nativeElement.querySelector('td.col-recurrence') as HTMLElement;
    const style = getComputedStyle(repeatCell);
    expect(style.minWidth).toBe('196px');
    expect(style.whiteSpace).toBe('nowrap');
  });

  it('auto-shows Flagged column when a card is flagged, sorts flagged first, and emits toggleFlag', () => {
    const toggled: CardSummaryDto[] = [];
    fixture.componentInstance.toggleFlag.subscribe((c) => toggled.push(c));

    const c1 = makeCard(1);
    const c2: CardSummaryDto = {
      ...makeCard(2),
      isFlagged: true,
      flagNote: 'Blocked on vendor',
      flaggedAt: '2026-12-20T12:00:00.000Z',
    };

    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('cards', [c1, c2]);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('th.col-flagged')).toBeTruthy();
    const flagBtn = fixture.nativeElement.querySelector(
      '[data-testid="list-flagged-badge"]',
    ) as HTMLButtonElement;
    expect(flagBtn).toBeTruthy();
    expect(flagBtn.textContent).toContain('Blocked on vendor');

    flagBtn.click();
    expect(toggled.map((c) => c.cardKey)).toEqual(['RD-2']);

    (
      fixture.nativeElement.querySelector(
        'th.col-flagged .mat-sort-header-container',
      ) as HTMLElement
    ).click();
    fixture.detectChanges();
    const flaggedOrder = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="list-view-row"]'),
    ).map((el) => (el as HTMLElement).getAttribute('data-card-key'));
    expect(flaggedOrder).toEqual(['RD-2', 'RD-1']);
  });
});
