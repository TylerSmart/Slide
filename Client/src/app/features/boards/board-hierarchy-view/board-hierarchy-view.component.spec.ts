import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { BoardHierarchyViewComponent } from './board-hierarchy-view.component';

describe('BoardHierarchyViewComponent', () => {
  let fixture: ComponentFixture<BoardHierarchyViewComponent>;

  const workItemTypes: WorkItemTypeDto[] = [
    {
      id: 'wit-epic',
      boardId: 'b-1',
      name: 'Epic',
      icon: 'bolt',
      color: '#9333ea',
      description: 'Top-level initiative',
      hierarchyLevel: 1,
      isDefault: false,
      position: '7',
      allowedStatusIds: [],
    },
    {
      id: 'wit-story',
      boardId: 'b-1',
      name: 'Story',
      icon: 'bookmark',
      color: '#16a34a',
      description: 'User story',
      hierarchyLevel: 0,
      isDefault: true,
      position: 'G',
      allowedStatusIds: ['c-1', 'c-2'],
    },
    {
      id: 'wit-task',
      boardId: 'b-1',
      name: 'Task',
      icon: 'check_box',
      color: '#2563eb',
      description: 'Implementation task',
      hierarchyLevel: 0,
      isDefault: false,
      position: 'V',
      allowedStatusIds: ['c-1', 'c-2'],
    },
  ];

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Core Platform',
    description: null,
    keyPrefix: 'CORE',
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
        color: '#64748b',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Backlog,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'c-2',
        boardId: 'b-1',
        title: 'Done',
        position: 'V',
        color: '#16a34a',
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
    customFields: [],
    savedViews: [],
    workItemTypes,
  };

  function makeCard(num: number, overrides: Partial<CardSummaryDto> = {}): CardSummaryDto {
    return {
      id: `card-${num}`,
      boardId: 'b-1',
      columnId: 'c-1',
      swimlaneId: null,
      cardNumber: num,
      cardKey: `CORE-${num}`,
      title: `Work Item ${num}`,
      position: `V${String(num).padStart(4, '0')}`,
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
      assignees: [{ userId: 'u-1', username: 'maya' }],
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
      workItemTypeId: 'wit-task',
      workItemTypeName: 'Task',
      workItemTypeIcon: 'check_box',
      workItemTypeColor: '#2563eb',
      workItemTypeHierarchyLevel: 0,
      parentCardId: null,
      parentCardKey: null,
      parentCardTitle: null,
      parentCardColor: null,
      ...overrides,
    };
  }

  const epic1 = makeCard(1, {
    id: 'epic-1',
    title: 'Authentication Epic',
    workItemTypeId: 'wit-epic',
    workItemTypeName: 'Epic',
    workItemTypeIcon: 'bolt',
    workItemTypeColor: '#9333ea',
    workItemTypeHierarchyLevel: 1,
    storyPoints: 2,
  });

  const story2 = makeCard(2, {
    id: 'story-2',
    title: 'Login Flow',
    workItemTypeId: 'wit-story',
    workItemTypeName: 'Story',
    workItemTypeIcon: 'bookmark',
    workItemTypeColor: '#16a34a',
    workItemTypeHierarchyLevel: 0,
    parentCardId: 'epic-1',
    parentCardKey: 'CORE-1',
    parentCardTitle: 'Authentication Epic',
    storyPoints: 3,
  });

  const subtask3 = makeCard(3, {
    id: 'task-3',
    title: 'Build JWT Refresh Handler',
    columnId: 'c-2',
    workItemTypeId: 'wit-task',
    workItemTypeName: 'Task',
    workItemTypeIcon: 'check_box',
    workItemTypeColor: '#2563eb',
    workItemTypeHierarchyLevel: 0,
    parentCardId: 'story-2',
    parentCardKey: 'CORE-2',
    parentCardTitle: 'Login Flow',
    storyPoints: 5,
  });

  const rootTask4 = makeCard(4, {
    id: 'task-4',
    title: 'Standalone Task',
  });

  const hierarchyCards = [epic1, story2, subtask3, rootTask4];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardHierarchyViewComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardHierarchyViewComponent);
    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('cards', hierarchyCards);
    fixture.componentRef.setInput('allCards', hierarchyCards);
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();
  });

  it('renders 3-level hierarchy in order with recursive rollup progress and table-cell alignment', () => {
    const table = fixture.nativeElement.querySelector('table[mat-table]') as HTMLTableElement;
    expect(table).toBeTruthy();

    const rows = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]'),
    ) as HTMLElement[];
    expect(rows.map((r) => r.getAttribute('data-card-key'))).toEqual([
      'CORE-1',
      'CORE-2',
      'CORE-3',
      'CORE-4',
    ]);
    expect(rows.map((r) => r.getAttribute('data-depth'))).toEqual(['0', '1', '2', '0']);

    const headers = fixture.nativeElement.querySelectorAll('th.mat-mdc-header-cell');
    expect(rows[0].querySelectorAll('td.mat-mdc-cell').length).toBe(headers.length);
    const workItemTd = rows[0].querySelector('td.col-work-item') as HTMLElement;
    expect(getComputedStyle(workItemTd).display).toBe('table-cell');

    // Epic (CORE-1) has 2 descendants (CORE-2 active, CORE-3 done) -> 1/2 and rolled-up points Σ 10
    expect(rows[0].textContent).toContain('1/2');
    expect(rows[0].textContent).toContain('Σ 10');
    // Story (CORE-2) has 1 descendant (CORE-3 done) -> 1/1 and rolled-up points Σ 8
    expect(rows[1].textContent).toContain('1/1');
    expect(rows[1].textContent).toContain('Σ 8');
  });

  it('collapses and expands nested descendants via toggle button and Collapse/Expand All', () => {
    const epicToggleBtn = fixture.nativeElement.querySelector(
      '[data-card-key="CORE-1"] [data-testid="tree-toggle-btn"]',
    ) as HTMLButtonElement;
    epicToggleBtn.click();
    fixture.detectChanges();

    let keys = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]'),
    ).map((r) => (r as HTMLElement).getAttribute('data-card-key'));
    expect(keys).toEqual(['CORE-1', 'CORE-4']);

    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-expand-all-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    keys = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]')).map(
      (r) => (r as HTMLElement).getAttribute('data-card-key'),
    );
    expect(keys).toEqual(['CORE-1', 'CORE-2', 'CORE-3', 'CORE-4']);

    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-collapse-all-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    keys = Array.from(fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]')).map(
      (r) => (r as HTMLElement).getAttribute('data-card-key'),
    );
    expect(keys).toEqual(['CORE-1', 'CORE-4']);
  });

  it('opens inline child composer with smart default type per level and emits createItem while staying open', async () => {
    const emitted: unknown[] = [];
    fixture.componentInstance.createItem.subscribe((ev) => emitted.push(ev));

    // Add child under Epic -> defaults to Story
    const addUnderEpicBtn = fixture.nativeElement.querySelector(
      '[data-testid="tree-add-child-btn"][data-parent-key="CORE-1"]',
    ) as HTMLButtonElement;
    addUnderEpicBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="tree-inline-composer-row"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="tree-composer-type-select"]')?.textContent,
    ).toContain('Story');

    const input = fixture.nativeElement.querySelector(
      '[data-testid="tree-composer-title-input"]',
    ) as HTMLInputElement;
    input.value = 'New Child Story';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-composer-submit-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(emitted[0]).toEqual({
      title: 'New Child Story',
      columnId: 'c-1',
      workItemTypeId: 'wit-story',
      parentCardId: 'epic-1',
    });
    // Stays open for rapid multi-item creation with cleared input
    expect(
      (
        fixture.nativeElement.querySelector(
          '[data-testid="tree-composer-title-input"]',
        ) as HTMLInputElement
      ).value,
    ).toBe('');

    // Add child under Story -> defaults to Task (3rd level!)
    const addUnderStoryBtn = fixture.nativeElement.querySelector(
      '[data-testid="tree-add-child-btn"][data-parent-key="CORE-2"]',
    ) as HTMLButtonElement;
    addUnderStoryBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="tree-composer-type-select"]')?.textContent,
    ).toContain('Task');

    const level3Input = fixture.nativeElement.querySelector(
      '[data-testid="tree-composer-title-input"]',
    ) as HTMLInputElement;
    level3Input.value = 'Level 3 Subtask';
    level3Input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-composer-submit-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(emitted[1]).toEqual({
      title: 'Level 3 Subtask',
      columnId: 'c-1',
      workItemTypeId: 'wit-task',
      parentCardId: 'story-2',
    });
  });

  it('keeps ancestor context rows visible when filtered to a nested descendant', () => {
    fixture.componentRef.setInput('cards', [subtask3]);
    fixture.componentRef.setInput('allCards', hierarchyCards);
    fixture.componentRef.setInput('isFiltered', true);
    fixture.detectChanges();

    const rows = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]'),
    ) as HTMLElement[];
    expect(rows.map((r) => r.getAttribute('data-card-key'))).toEqual([
      'CORE-1',
      'CORE-2',
      'CORE-3',
    ]);
    expect(rows[0].classList.contains('is-context-ancestor')).toBe(true);
    expect(rows[1].classList.contains('is-context-ancestor')).toBe(true);
    expect(rows[2].classList.contains('is-context-ancestor')).toBe(false);
  });

  it('emits reparentCard for Indent action', async () => {
    const spy = vi.fn();
    fixture.componentInstance.reparentCard.subscribe(spy);

    // Indent CORE-4 under previous root sibling CORE-1
    const menuBtn4 = fixture.nativeElement.querySelector(
      '[data-card-key="CORE-4"] [data-testid="tree-row-menu-btn"]',
    ) as HTMLButtonElement;
    menuBtn4.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const indentBtn = document.querySelector(
      '[data-testid="tree-indent-btn"]',
    ) as HTMLButtonElement;
    expect(indentBtn.disabled).toBe(false);
    indentBtn.click();
    fixture.detectChanges();
    expect(spy).toHaveBeenCalledWith({ card: rootTask4, parentCardId: 'epic-1' });
  });

  it('emits reparentCard for Outdent and Move to root actions', async () => {
    const spy = vi.fn();
    fixture.componentInstance.reparentCard.subscribe(spy);

    // Outdent CORE-3 from CORE-2 up to CORE-1 (grandparent)
    const menuBtn3 = fixture.nativeElement.querySelector(
      '[data-card-key="CORE-3"] [data-testid="tree-row-menu-btn"]',
    ) as HTMLButtonElement;
    menuBtn3.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const outdentBtn = document.querySelector(
      '[data-testid="tree-outdent-btn"]',
    ) as HTMLButtonElement;
    expect(outdentBtn.disabled).toBe(false);
    outdentBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(spy).toHaveBeenCalledWith({ card: subtask3, parentCardId: 'epic-1' });

    // Move CORE-3 directly to top level (parentCardId: null)
    menuBtn3.click();
    fixture.detectChanges();
    await fixture.whenStable();

    (document.querySelector('[data-testid="tree-move-root-btn"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(spy).toHaveBeenCalledWith({ card: subtask3, parentCardId: null });
  });

  it('hides authoring controls and renders status/priority pills when canEdit is false', () => {
    fixture.componentRef.setInput('canEdit', false);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="tree-new-root-btn"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="tree-add-child-btn"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="tree-row-menu-btn"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="tree-col-select"]')).toBeNull();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="tree-status-pill"]').length).toBe(
      4,
    );
  });

  it('smart-defaults 3-tier child work item types (level 2 -> level 1 -> level 0)', async () => {
    const threeTierTypes: WorkItemTypeDto[] = [
      { ...workItemTypes[0], hierarchyLevel: 2 }, // Epic level 2
      { ...workItemTypes[1], hierarchyLevel: 1 }, // Story level 1
      { ...workItemTypes[2], hierarchyLevel: 0 }, // Task level 0
    ];
    fixture.componentRef.setInput('board', { ...mockBoard, workItemTypes: threeTierTypes });
    fixture.componentRef.setInput('cards', [
      { ...epic1, workItemTypeHierarchyLevel: 2 },
      { ...story2, workItemTypeHierarchyLevel: 1 },
    ]);
    fixture.componentRef.setInput('allCards', [
      { ...epic1, workItemTypeHierarchyLevel: 2 },
      { ...story2, workItemTypeHierarchyLevel: 1 },
    ]);
    fixture.detectChanges();

    // Child under level-2 Epic -> defaults to level-1 Story
    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-add-child-btn"][data-parent-key="CORE-1"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="tree-composer-type-select"]')?.textContent,
    ).toContain('Story');

    // Child under level-1 Story -> defaults to level-0 Task
    (
      fixture.nativeElement.querySelector(
        '[data-testid="tree-add-child-btn"][data-parent-key="CORE-2"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="tree-composer-type-select"]')?.textContent,
    ).toContain('Task');

    // Done columns are excluded from tree composer status choices
    expect(
      fixture.componentInstance['composerAllowedColumns']().some(
        (c) => c.stage === ColumnStages.Done,
      ),
    ).toBe(false);
  });

  it('sorts siblings by positional ordinal and renders due dates, selection checkboxes, and parent menu', async () => {
    const secondChild = makeCard(4, {
      id: 'story-4',
      title: 'Earlier Sibling',
      workItemTypeId: 'wit-task',
      workItemTypeName: 'Task',
      workItemTypeHierarchyLevel: 0,
      parentCardId: 'epic-1',
      position: 'A0',
      dueDate: '2020-01-10T12:00:00.000Z',
    });
    const laterHigherLevelSibling = makeCard(5, {
      id: 'epic-child',
      title: 'Later Sibling',
      workItemTypeId: 'wit-epic',
      workItemTypeName: 'Epic',
      workItemTypeHierarchyLevel: 1,
      parentCardId: 'epic-1',
      position: 'A1',
      dueDate: '2099-05-01T12:00:00.000Z',
    });

    const customHierarchy = [epic1, laterHigherLevelSibling, secondChild];
    fixture.componentRef.setInput('cards', customHierarchy);
    fixture.componentRef.setInput('allCards', customHierarchy);
    fixture.componentRef.setInput('selectionMode', true);
    fixture.componentRef.setInput('selectedCardIds', new Set(['epic-1']));
    fixture.detectChanges();

    const rows = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="tree-view-row"]'),
    ) as HTMLElement[];
    expect(rows.map((r) => r.getAttribute('data-card-key'))).toEqual([
      'CORE-1',
      'CORE-4',
      'CORE-5',
    ]);

    const dueCells = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="tree-due-cell"]'),
    ) as HTMLElement[];
    expect(dueCells.length).toBe(2);
    expect(dueCells[0].classList.contains('is-overdue')).toBe(true);
    expect(dueCells[1].classList.contains('is-overdue')).toBe(false);

    const emittedSelections: { cardId: string; shiftKey: boolean }[] = [];
    fixture.componentInstance.toggleCardSelection.subscribe((e) => emittedSelections.push(e));
    const checkboxInput = fixture.nativeElement.querySelector(
      '[data-testid="tree-select-CORE-4"] input',
    ) as HTMLInputElement;
    expect(checkboxInput).toBeTruthy();
    checkboxInput.click();
    fixture.detectChanges();
    expect(emittedSelections).toEqual([{ cardId: 'story-4', shiftKey: false }]);
    expect(
      fixture.componentInstance['changeParentCandidates'](epic1).some(
        (c) => c.id === 'story-4' || c.id === 'epic-1',
      ),
    ).toBe(false);
  });

  it('emits reorderCard on tree row drag drop and prevents descendant parent cycles', () => {
    const task3 = makeCard(3, {
      id: 'task-3',
      title: 'Second Task',
      parentCardId: 'epic-1',
      position: 'V0003',
    });
    const task4 = makeCard(4, {
      id: 'task-4',
      title: 'Third Task',
      parentCardId: 'epic-1',
      position: 'V0004',
    });
    const dragCards = [epic1, story2, task3, task4];
    fixture.componentRef.setInput('cards', dragCards);
    fixture.componentRef.setInput('allCards', dragCards);
    fixture.detectChanges();

    const reordered: {
      card: CardSummaryDto;
      beforeCardId: string | null;
      afterCardId: string | null;
      parentCardId: string | null;
    }[] = [];
    fixture.componentInstance.reorderCard.subscribe((e) => reordered.push(e));

    // Drop task4 (index 3) between story2 (index 1) and task3 (index 2)
    fixture.componentInstance['onTreeRowDrop']({
      previousIndex: 3,
      currentIndex: 2,
    } as never);

    expect(reordered.length).toBe(1);
    expect(reordered[0].card.id).toBe('task-4');
    expect(reordered[0].parentCardId).toBe('epic-1');
    expect(reordered[0].afterCardId).toBe('story-2');
    expect(reordered[0].beforeCardId).toBe('task-3');
  });
});
