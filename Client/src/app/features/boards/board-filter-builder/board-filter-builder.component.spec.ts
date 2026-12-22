import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
} from '../../../core/models/board.models';
import { createEmptyFilterGroup } from '../../../core/utils/board-filter';
import { BoardFilterBuilderComponent } from './board-filter-builder.component';

describe('BoardFilterBuilderComponent', () => {
  let fixture: ComponentFixture<BoardFilterBuilderComponent>;

  const board: BoardDetailDto = {
    id: 'b-1',
    title: 'Core Board',
    description: null,
    keyPrefix: 'CB',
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
    ],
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
    labels: [{ id: 'l-1', boardId: 'b-1', name: 'Bug', color: '#dc2626' }],
    cards: [],
    customFields: [],
    savedViews: [],
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BoardFilterBuilderComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardFilterBuilderComponent);
    fixture.componentRef.setInput('board', board);
    fixture.componentRef.setInput('filterGroup', createEmptyFilterGroup('and'));
    fixture.componentRef.setInput('totalCount', 10);
    fixture.componentRef.setInput('matchingCount', 4);
    fixture.detectChanges();
  });

  it('toggles quick presets and updates match summary', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="filter-match-summary"]')?.textContent,
    ).toContain('4 of 10 matching');

    const blockedBtn = fixture.nativeElement.querySelector(
      '[data-testid="filter-preset-blocked"]',
    ) as HTMLButtonElement;
    blockedBtn.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.filterGroup().conditions.length).toBe(1);
    expect(
      fixture.nativeElement.querySelector('[data-testid="filter-expression-preview"]')?.textContent,
    ).toContain('Blocked is yes');

    blockedBtn.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.filterGroup().conditions.length).toBe(0);
  });

  it('switches root AND/OR logic, adds rules and nested groups, and clears all rules', () => {
    (
      fixture.nativeElement.querySelector(
        '[data-testid="filter-add-rule-btn"]',
      ) as HTMLButtonElement
    ).click();
    (
      fixture.nativeElement.querySelector(
        '[data-testid="filter-add-group-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelectorAll('[data-testid="filter-nested-group"]').length,
    ).toBe(1);
    expect(fixture.componentInstance.filterGroup().logic).toBe('and');
    const nested = fixture.componentInstance.filterGroup().conditions[1];
    expect(nested.kind).toBe('group');
    if (nested.kind === 'group') {
      expect(nested.logic).toBe('or');
    }

    (
      fixture.nativeElement.querySelector(
        '[data-testid="filter-root-logic-or"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.filterGroup().logic).toBe('or');

    const clearSpy = vi.fn();
    fixture.componentInstance.clearAll.subscribe(clearSpy);
    (
      fixture.nativeElement.querySelector(
        '[data-testid="filter-clear-rules-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(fixture.componentInstance.filterGroup().conditions.length).toBe(0);
    expect(clearSpy).toHaveBeenCalledTimes(1);
  });

  it('toggles High / Urgent preset with multi-value priority rule', () => {
    const btn = fixture.nativeElement.querySelector(
      '[data-testid="filter-preset-highUrgent"]',
    ) as HTMLButtonElement;
    btn.click();
    fixture.detectChanges();

    const cond = fixture.componentInstance.filterGroup().conditions[0];
    expect(cond.kind).toBe('rule');
    if (cond.kind === 'rule') {
      expect(cond.field).toBe('priority');
      expect(cond.operator).toBe('in');
      expect(cond.values).toEqual([String(CardPriorities.High), String(CardPriorities.Urgent)]);
    }
  });
});
