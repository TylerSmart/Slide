import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList } from '@angular/cdk/drag-drop';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelect, MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { isIsoDateOverdue } from '../../../core/api/iso-date';
import {
  BoardColumnDto,
  BoardDetailDto,
  CardPriorities,
  CardPriority,
  ColumnStages,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import { resolveBoardFeatures } from '../../../core/utils/board-features';
import { compareOrdinal } from '../../../core/utils/ordinal';
import { pickDefaultWorkItemTypeForParent } from '../../../core/utils/work-item-type-defaults';

export interface TreeCreateItemEvent {
  readonly title: string;
  readonly columnId: string;
  readonly workItemTypeId: string | null;
  readonly parentCardId: string | null;
}

export interface TreeReparentEvent {
  readonly card: CardSummaryDto;
  readonly parentCardId: string | null;
}

export interface TreeReorderEvent {
  readonly card: CardSummaryDto;
  readonly beforeCardId: string | null;
  readonly afterCardId: string | null;
  readonly parentCardId: string | null;
}

export interface TreeGuideSlot {
  readonly index: number;
  readonly isLast: boolean;
  readonly drawVertical: boolean;
}

export interface TreeCardRow {
  readonly kind: 'card';
  readonly rowId: string;
  readonly card: CardSummaryDto;
  readonly depth: number;
  readonly guideSlots: readonly TreeGuideSlot[];
  readonly hasChildren: boolean;
  readonly directChildCount: number;
  readonly isExpanded: boolean;
  readonly previousSiblingId: string | null;
  readonly grandParentId: string | null;
  readonly hasResolvedParent: boolean;
  readonly isContextAncestor: boolean;
  readonly isDone: boolean;
  readonly totalDescendants: number;
  readonly doneDescendants: number;
  readonly completionPercent: number;
  readonly rolledUpStoryPoints: number;
}

export interface TreeComposerRow {
  readonly kind: 'composer';
  readonly rowId: string;
  readonly parentCardId: string | null;
  readonly parentCardKey: string | null;
  readonly depth: number;
  readonly guideSlots: readonly TreeGuideSlot[];
}

export type TreeTableRow = TreeCardRow | TreeComposerRow;

interface RollupStats {
  totalDescendants: number;
  doneDescendants: number;
  rolledUpStoryPoints: number;
}

const PRIORITY_META: Record<CardPriority, { label: string; color: string; icon: string }> = {
  0: { label: 'None', color: '#94a3b8', icon: 'remove' },
  1: { label: 'Low', color: '#0ea5e9', icon: 'keyboard_arrow_down' },
  2: { label: 'Medium', color: '#d97706', icon: 'drag_handle' },
  3: { label: 'High', color: '#ea580c', icon: 'keyboard_arrow_up' },
  4: { label: 'Urgent', color: '#dc2626', icon: 'keyboard_double_arrow_up' },
};

const ROOT_COMPOSER_SENTINEL = '__root__';
const MAX_HIERARCHY_DEPTH = 64;

@Component({
  selector: 'app-board-hierarchy-view',
  imports: [
    DatePipe,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    MatTooltipModule,
  ],
  templateUrl: './board-hierarchy-view.component.html',
  styleUrl: './board-hierarchy-view.component.scss',
})
export class BoardHierarchyViewComponent {
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly board = input.required<BoardDetailDto>();
  readonly cards = input.required<readonly CardSummaryDto[]>();
  readonly allCards = input<readonly CardSummaryDto[] | null>(null);
  readonly isFiltered = input<boolean>(false);
  readonly canEdit = input<boolean>(false);
  readonly creating = input<boolean>(false);
  readonly selectionMode = input<boolean>(false);
  readonly selectedCardIds = input<ReadonlySet<string>>(new Set());

  readonly openCard = output<string>();
  readonly createItem = output<TreeCreateItemEvent>();
  readonly inlineMoveColumn = output<{ card: CardSummaryDto; columnId: string }>();
  readonly inlineUpdateCard = output<{
    card: CardSummaryDto;
    patch: { priority?: CardPriority; storyPoints?: number | null };
  }>();
  readonly reparentCard = output<TreeReparentEvent>();
  readonly reorderCard = output<TreeReorderEvent>();
  readonly toggleCardSelection = output<{ cardId: string; shiftKey: boolean }>();
  readonly archiveCard = output<CardSummaryDto>();

  private readonly composerTitleInput =
    viewChild<ElementRef<HTMLInputElement>>('composerTitleInput');
  private readonly hierarchyScroll = viewChild<ElementRef<HTMLElement>>('hierarchyScroll');
  private readonly activeInlineSelect = viewChild<MatSelect>('activeInlineSelect');

  protected readonly collapsedIds = signal<ReadonlySet<string>>(new Set());
  protected readonly composerParentId = signal<string | null>(null);
  protected readonly composerTitle = signal('');
  protected readonly composerTypeId = signal<string | null>(null);
  protected readonly composerColumnId = signal('');
  protected readonly editingCell = signal<{ cardId: string; field: 'column' | 'priority' } | null>(
    null,
  );

  private lastBoardId: string | null = null;
  private focusTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly priorityOptions: readonly { value: CardPriority; label: string }[] = [
    { value: CardPriorities.None, label: 'None' },
    { value: CardPriorities.Low, label: 'Low' },
    { value: CardPriorities.Medium, label: 'Medium' },
    { value: CardPriorities.High, label: 'High' },
    { value: CardPriorities.Urgent, label: 'Urgent' },
  ];

  protected readonly orderedColumns = computed<readonly BoardColumnDto[]>(() =>
    [...this.board().columns]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly columnLookup = computed(() => {
    const map = new Map<string, BoardColumnDto>();
    for (const col of this.board().columns) {
      map.set(col.id, col);
    }
    return map;
  });

  protected readonly doneColumnIds = computed(
    () =>
      new Set(
        this.board()
          .columns.filter((c) => c.stage === ColumnStages.Done)
          .map((c) => c.id),
      ),
  );

  protected readonly orderedWorkItemTypes = computed<readonly WorkItemTypeDto[]>(() =>
    [...(this.board().workItemTypes ?? [])].sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly workItemTypeLookup = computed(() => {
    const map = new Map<string, WorkItemTypeDto>();
    for (const wit of this.orderedWorkItemTypes()) {
      map.set(wit.id, wit);
    }
    return map;
  });

  protected readonly hasEpicType = computed(() =>
    this.orderedWorkItemTypes().some((t) => t.hierarchyLevel >= 1),
  );

  protected readonly displayedColumns = computed<string[]>(() => {
    const cols: string[] = [];
    if (this.selectionMode() || this.canEdit()) {
      cols.push('select');
    }
    cols.push('workItem', 'rollup', 'column', 'priority', 'dueDate', 'storyPoints', 'assignees');
    if (this.canEdit()) {
      cols.push('actions');
    }
    return cols;
  });

  protected readonly composerAllowedColumns = computed<readonly BoardColumnDto[]>(() =>
    this.composerAllowedColumnsForType(this.composerTypeId()),
  );

  private readonly treeModel = computed(() => {
    const activePool = (this.allCards() ?? this.cards()).filter((c) => !c.isArchived);
    const matchedCards = this.cards().filter((c) => !c.isArchived);
    const filtered = this.isFiltered();
    const doneIds = this.doneColumnIds();

    const byId = new Map<string, CardSummaryDto>();
    for (const card of activePool) {
      byId.set(card.id, card);
    }

    const effectiveParentById = new Map<string, string | null>();
    for (const card of activePool) {
      const candidate = card.parentCardId ?? null;
      if (!candidate || candidate === card.id || !byId.has(candidate)) {
        effectiveParentById.set(card.id, null);
        continue;
      }

      // Guard against cycles so flattening stays strictly acyclic.
      const seen = new Set<string>([card.id]);
      let cursor: string | null = candidate;
      let valid = true;
      for (let hops = 0; hops < MAX_HIERARCHY_DEPTH && cursor; hops++) {
        if (seen.has(cursor)) {
          valid = false;
          break;
        }
        seen.add(cursor);
        const nextParent: string | null = byId.get(cursor)?.parentCardId ?? null;
        cursor = nextParent && byId.has(nextParent) ? nextParent : null;
      }
      effectiveParentById.set(card.id, valid ? candidate : null);
    }

    const allChildrenMap = new Map<string, CardSummaryDto[]>();
    const allRoots: CardSummaryDto[] = [];
    for (const card of activePool) {
      const parentId = effectiveParentById.get(card.id) ?? null;
      if (parentId) {
        const list = allChildrenMap.get(parentId) ?? [];
        list.push(card);
        allChildrenMap.set(parentId, list);
      } else {
        allRoots.push(card);
      }
    }

    const rollupById = new Map<string, RollupStats>();
    const computeRollup = (card: CardSummaryDto, ancestry: Set<string>): RollupStats => {
      const cached = rollupById.get(card.id);
      if (cached) {
        return cached;
      }
      const stats: RollupStats = {
        totalDescendants: 0,
        doneDescendants: 0,
        rolledUpStoryPoints: card.storyPoints ?? 0,
      };
      ancestry.add(card.id);
      for (const child of allChildrenMap.get(card.id) ?? []) {
        if (ancestry.has(child.id)) {
          continue;
        }
        stats.totalDescendants += 1;
        if (doneIds.has(child.columnId)) {
          stats.doneDescendants += 1;
        }
        const childRollup = computeRollup(child, ancestry);
        stats.totalDescendants += childRollup.totalDescendants;
        stats.doneDescendants += childRollup.doneDescendants;
        stats.rolledUpStoryPoints += childRollup.rolledUpStoryPoints;
      }
      ancestry.delete(card.id);
      rollupById.set(card.id, stats);
      return stats;
    };

    for (const card of activePool) {
      computeRollup(card, new Set());
    }

    const matchedIds = new Set(matchedCards.map((c) => c.id));
    const includedIds = new Set<string>();
    if (!filtered) {
      for (const card of activePool) {
        includedIds.add(card.id);
      }
    } else {
      for (const id of matchedIds) {
        let cursor: string | null = id;
        for (let hops = 0; hops < MAX_HIERARCHY_DEPTH && cursor; hops++) {
          if (includedIds.has(cursor)) {
            break;
          }
          includedIds.add(cursor);
          cursor = effectiveParentById.get(cursor) ?? null;
        }
      }
    }

    const sortSiblings = (a: CardSummaryDto, b: CardSummaryDto): number => {
      const posDiff = compareOrdinal(a.position, b.position);
      if (posDiff !== 0) {
        return posDiff;
      }
      return a.cardNumber - b.cardNumber;
    };

    const visibleChildrenMap = new Map<string, CardSummaryDto[]>();
    const visibleRoots: CardSummaryDto[] = [];
    for (const card of activePool) {
      if (!includedIds.has(card.id)) {
        continue;
      }
      const parentId = effectiveParentById.get(card.id) ?? null;
      if (parentId && includedIds.has(parentId)) {
        const list = visibleChildrenMap.get(parentId) ?? [];
        list.push(card);
        visibleChildrenMap.set(parentId, list);
      } else {
        visibleRoots.push(card);
      }
    }

    visibleRoots.sort(sortSiblings);
    for (const children of visibleChildrenMap.values()) {
      children.sort(sortSiblings);
    }

    return {
      effectiveParentById,
      rollupById,
      matchedIds,
      visibleRoots,
      visibleChildrenMap,
      parentNodeIdsWithChildren: Array.from(visibleChildrenMap.keys()),
      filtered,
      matchedCount: matchedCards.length,
      doneMatchedCount: matchedCards.filter((c) => doneIds.has(c.columnId)).length,
    };
  });

  protected readonly rootCount = computed(() => this.treeModel().visibleRoots.length);
  protected readonly totalItemCount = computed(() => this.treeModel().matchedCount);
  protected readonly doneItemCount = computed(() => this.treeModel().doneMatchedCount);
  protected readonly anyExpandable = computed(
    () => this.treeModel().parentNodeIdsWithChildren.length > 0,
  );

  protected readonly tableRows = computed<readonly TreeTableRow[]>(() => {
    const model = this.treeModel();
    const collapsed = this.collapsedIds();
    const activeComposerParent = this.canEdit() ? this.composerParentId() : null;
    const doneIds = this.doneColumnIds();
    const rows: TreeTableRow[] = [];

    if (activeComposerParent === ROOT_COMPOSER_SENTINEL) {
      rows.push({
        kind: 'composer',
        rowId: 'composer:root',
        parentCardId: null,
        parentCardKey: null,
        depth: 0,
        guideSlots: [],
      });
    }

    const buildGuideSlots = (
      depth: number,
      ancestorContinues: readonly boolean[],
      hasNextSibling: boolean,
    ): TreeGuideSlot[] => {
      const slots: TreeGuideSlot[] = [];
      for (let i = 0; i < depth; i++) {
        const isLast = i === depth - 1;
        slots.push({
          index: i,
          isLast,
          drawVertical: isLast ? hasNextSibling : Boolean(ancestorContinues[i]),
        });
      }
      return slots;
    };

    const visitSiblings = (
      siblings: readonly CardSummaryDto[],
      depth: number,
      grandParentId: string | null,
      ancestorContinues: readonly boolean[],
    ): void => {
      for (let idx = 0; idx < siblings.length; idx++) {
        const card = siblings[idx];
        const children = model.visibleChildrenMap.get(card.id) ?? [];
        const hasChildren = children.length > 0;
        const isComposerOpenHere = activeComposerParent === card.id;
        const isExpanded = !collapsed.has(card.id) || isComposerOpenHere;
        const previousSiblingId = idx > 0 ? siblings[idx - 1].id : null;
        const hasNextSibling = idx < siblings.length - 1;
        const parentId = model.effectiveParentById.get(card.id) ?? null;
        const rollup = model.rollupById.get(card.id) ?? {
          totalDescendants: 0,
          doneDescendants: 0,
          rolledUpStoryPoints: card.storyPoints ?? 0,
        };
        const completionPercent =
          rollup.totalDescendants > 0
            ? Math.round((rollup.doneDescendants / rollup.totalDescendants) * 100)
            : 0;

        rows.push({
          kind: 'card',
          rowId: card.id,
          card,
          depth,
          guideSlots: buildGuideSlots(depth, ancestorContinues, hasNextSibling),
          hasChildren,
          directChildCount: children.length,
          isExpanded,
          previousSiblingId,
          grandParentId,
          hasResolvedParent: parentId !== null,
          isContextAncestor: model.filtered && !model.matchedIds.has(card.id),
          isDone: doneIds.has(card.columnId),
          totalDescendants: rollup.totalDescendants,
          doneDescendants: rollup.doneDescendants,
          completionPercent,
          rolledUpStoryPoints: rollup.rolledUpStoryPoints,
        });

        const nextAncestors =
          depth === 0 ? ancestorContinues : [...ancestorContinues, hasNextSibling];

        if (isComposerOpenHere) {
          rows.push({
            kind: 'composer',
            rowId: `composer:${card.id}`,
            parentCardId: card.id,
            parentCardKey: card.cardKey,
            depth: depth + 1,
            guideSlots: buildGuideSlots(depth + 1, nextAncestors, hasChildren),
          });
        }

        if (hasChildren && isExpanded) {
          visitSiblings(children, depth + 1, parentId, nextAncestors);
        }
      }
    };

    visitSiblings(model.visibleRoots, 0, null, []);
    return rows;
  });

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.focusTimer !== null) {
        clearTimeout(this.focusTimer);
      }
    });

    effect(() => {
      const boardId = this.board().id;
      if (boardId !== this.lastBoardId) {
        this.lastBoardId = boardId;
        untracked(() => {
          this.collapsedIds.set(new Set());
          this.composerParentId.set(null);
          this.composerTitle.set('');
        });
      }
    });
  }

  protected readonly trackByRowId = (_index: number, row: TreeTableRow): string => row.rowId;

  protected readonly isCardRow = (_index: number, row: TreeTableRow): boolean =>
    row.kind === 'card';

  protected readonly isComposerRow = (_index: number, row: TreeTableRow): boolean =>
    row.kind === 'composer';

  openRootComposer(): void {
    this.openComposer(null);
  }

  protected openComposer(parent: CardSummaryDto | null): void {
    if (!this.canEdit()) {
      return;
    }

    if (parent) {
      this.collapsedIds.update((prev) => {
        if (!prev.has(parent.id)) {
          return prev;
        }
        const next = new Set(prev);
        next.delete(parent.id);
        return next;
      });
    }

    const defaultType = this.pickDefaultTypeForParent(parent);
    const defaultTypeId = defaultType?.id ?? null;
    const allowedCols = this.composerAllowedColumnsForType(defaultTypeId);
    const defaultColId = allowedCols[0]?.id ?? '';

    this.composerParentId.set(parent ? parent.id : ROOT_COMPOSER_SENTINEL);
    this.composerTitle.set('');
    this.composerTypeId.set(defaultTypeId);
    this.composerColumnId.set(defaultColId);

    this.scheduleComposerFocus();
  }

  protected closeComposer(event?: Event): void {
    event?.stopPropagation();
    this.composerParentId.set(null);
    this.composerTitle.set('');
  }

  protected onComposerTypeChange(typeId: string | null): void {
    this.composerTypeId.set(typeId);
    const allowedCols = this.composerAllowedColumnsForType(typeId);
    if (allowedCols.length > 0 && !allowedCols.some((c) => c.id === this.composerColumnId())) {
      this.composerColumnId.set(allowedCols[0].id);
    }
  }

  protected submitComposer(): void {
    const title = this.composerTitle().trim();
    const targetParentSentinel = this.composerParentId();
    const columnId = this.composerColumnId();
    if (!this.canEdit() || !title || !targetParentSentinel || !columnId || this.creating()) {
      return;
    }

    const parentCardId =
      targetParentSentinel === ROOT_COMPOSER_SENTINEL ? null : targetParentSentinel;

    this.createItem.emit({
      title,
      columnId,
      workItemTypeId: this.composerTypeId(),
      parentCardId,
    });

    this.composerTitle.set('');
    this.scheduleComposerFocus();
  }

  protected toggleExpand(cardId: string): void {
    this.collapsedIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(cardId)) {
        next.delete(cardId);
      } else {
        next.add(cardId);
      }
      return next;
    });
  }

  protected expandAll(): void {
    this.collapsedIds.set(new Set());
  }

  protected collapseAll(): void {
    this.collapsedIds.set(new Set(this.treeModel().parentNodeIdsWithChildren));
  }

  protected allowedColumnsForCard(card: CardSummaryDto): readonly BoardColumnDto[] {
    const cols = this.orderedColumns();
    const wit = card.workItemTypeId ? this.workItemTypeLookup().get(card.workItemTypeId) : null;
    if (!wit || wit.allowedStatusIds.length === 0) {
      return cols;
    }
    const allowedSet = new Set(wit.allowedStatusIds);
    const filtered = cols.filter((c) => allowedSet.has(c.id) || c.id === card.columnId);
    return filtered.length > 0 ? filtered : cols;
  }

  protected columnTitle(columnId: string): string {
    return this.columnLookup().get(columnId)?.title ?? 'Unknown';
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_META[priority]?.color ?? '#94a3b8';
  }

  protected priorityIcon(priority: CardPriority): string {
    return PRIORITY_META[priority]?.icon ?? 'remove';
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_META[priority]?.label ?? 'None';
  }

  protected isCardOverdue(card: CardSummaryDto): boolean {
    if (!card.dueDate || this.doneColumnIds().has(card.columnId)) {
      return false;
    }
    return isIsoDateOverdue(card.dueDate);
  }

  protected changeParentCandidates(card: CardSummaryDto): readonly CardSummaryDto[] {
    const active = (this.allCards() ?? this.cards()).filter((c) => !c.isArchived);
    const childrenMap = new Map<string, CardSummaryDto[]>();
    for (const c of active) {
      if (c.parentCardId) {
        const list = childrenMap.get(c.parentCardId) ?? [];
        list.push(c);
        childrenMap.set(c.parentCardId, list);
      }
    }

    const excluded = new Set<string>([card.id]);
    const queue = [card.id];
    while (queue.length > 0) {
      const cur = queue.shift()!;
      for (const ch of childrenMap.get(cur) ?? []) {
        if (excluded.add(ch.id)) {
          queue.push(ch.id);
        }
      }
    }

    return active
      .filter((c) => !excluded.has(c.id))
      .sort((a, b) => compareOrdinal(a.position, b.position) || a.cardNumber - b.cardNumber);
  }

  protected onRowCheckboxClick(cardId: string, event: MouseEvent): void {
    event.stopPropagation();
    this.toggleCardSelection.emit({ cardId, shiftKey: event.shiftKey });
  }

  protected onTreeRowDrop(event: CdkDragDrop<readonly TreeTableRow[]>): void {
    if (!this.canEdit() || event.previousIndex === event.currentIndex) {
      return;
    }

    const rows = this.tableRows();
    const dragged = rows[event.previousIndex];
    if (!dragged || dragged.kind !== 'card') {
      return;
    }

    const withoutDragged = rows.filter((_, i) => i !== event.previousIndex);
    const insertAt = Math.max(0, Math.min(event.currentIndex, withoutDragged.length));
    const prevRow = insertAt > 0 ? withoutDragged[insertAt - 1] : null;
    const nextRow = insertAt < withoutDragged.length ? withoutDragged[insertAt] : null;

    let targetParentId: string | null;
    if (nextRow?.kind === 'card' && nextRow.depth > 0) {
      targetParentId = nextRow.card.parentCardId ?? null;
    } else if (prevRow?.kind === 'card') {
      if (
        prevRow.hasChildren &&
        prevRow.isExpanded &&
        (dragged.card.workItemTypeHierarchyLevel ?? 0) <=
          (prevRow.card.workItemTypeHierarchyLevel ?? 0)
      ) {
        targetParentId = prevRow.card.id;
      } else {
        targetParentId = prevRow.card.parentCardId ?? null;
      }
    } else {
      targetParentId = null;
    }

    // Never allow dragging under own descendant
    if (targetParentId) {
      const descendants = new Set<string>([dragged.card.id]);
      const byParent = new Map<string, CardSummaryDto[]>();
      for (const r of rows) {
        if (r.kind === 'card' && r.card.parentCardId) {
          const list = byParent.get(r.card.parentCardId) ?? [];
          list.push(r.card);
          byParent.set(r.card.parentCardId, list);
        }
      }
      const q = [dragged.card.id];
      while (q.length > 0) {
        const cur = q.shift()!;
        for (const ch of byParent.get(cur) ?? []) {
          if (descendants.add(ch.id)) {
            q.push(ch.id);
          }
        }
      }
      if (descendants.has(targetParentId)) {
        targetParentId = dragged.card.parentCardId ?? null;
      }
    }

    let afterCardId: string | null = null;
    for (let i = insertAt - 1; i >= 0; i--) {
      const candidate = withoutDragged[i];
      if (
        candidate.kind === 'card' &&
        (candidate.card.parentCardId ?? null) === targetParentId &&
        candidate.card.columnId === dragged.card.columnId &&
        candidate.card.swimlaneId === dragged.card.swimlaneId
      ) {
        afterCardId = candidate.card.id;
        break;
      }
    }

    let beforeCardId: string | null = null;
    for (let i = insertAt; i < withoutDragged.length; i++) {
      const candidate = withoutDragged[i];
      if (
        candidate.kind === 'card' &&
        (candidate.card.parentCardId ?? null) === targetParentId &&
        candidate.card.columnId === dragged.card.columnId &&
        candidate.card.swimlaneId === dragged.card.swimlaneId
      ) {
        beforeCardId = candidate.card.id;
        break;
      }
    }

    this.reorderCard.emit({
      card: dragged.card,
      beforeCardId,
      afterCardId,
      parentCardId: targetParentId,
    });
  }

  protected rollupTooltip(row: TreeCardRow): string {
    const base = `${row.doneDescendants} of ${row.totalDescendants} nested item(s) done (${row.completionPercent}%)`;
    if (row.rolledUpStoryPoints > 0) {
      return `${base} · ${row.rolledUpStoryPoints} total pts`;
    }
    return base;
  }

  protected isEditingCell(cardId: string, field: 'column' | 'priority'): boolean {
    const active = this.editingCell();
    return active !== null && active.cardId === cardId && active.field === field;
  }

  protected activateInlineSelect(cardId: string, field: 'column' | 'priority'): void {
    if (!this.canEdit()) {
      return;
    }
    this.editingCell.set({ cardId, field });
    this.cdr.detectChanges();
    this.activeInlineSelect()?.open();
  }

  protected closeInlineSelect(): void {
    this.editingCell.set(null);
  }

  protected onColumnSelect(card: CardSummaryDto, columnId: string, selectRef?: MatSelect): void {
    if (!this.canEdit() || columnId === card.columnId) {
      return;
    }
    if (resolveBoardFeatures(this.board()).promptForResolutionOnDone) {
      const cols = this.board().columns;
      const sourceStage = cols.find((c) => c.id === card.columnId)?.stage;
      const targetStage = cols.find((c) => c.id === columnId)?.stage;
      if (sourceStage !== ColumnStages.Done && targetStage === ColumnStages.Done && selectRef) {
        selectRef.value = card.columnId;
      }
    }
    this.editingCell.set(null);
    this.inlineMoveColumn.emit({ card, columnId });
  }

  protected onPrioritySelect(card: CardSummaryDto, nextPriority: CardPriority): void {
    if (!this.canEdit() || nextPriority === card.priority) {
      this.editingCell.set(null);
      return;
    }
    this.editingCell.set(null);
    this.inlineUpdateCard.emit({ card, patch: { priority: nextPriority } });
  }

  protected onStoryPointsChange(card: CardSummaryDto, rawValue: string): void {
    if (!this.canEdit()) {
      return;
    }
    const trimmed = rawValue.trim();
    const parsed = trimmed === '' ? null : Number(trimmed);
    if (parsed !== null && (Number.isNaN(parsed) || parsed < 0)) {
      return;
    }
    if (parsed !== card.storyPoints) {
      this.inlineUpdateCard.emit({ card, patch: { storyPoints: parsed } });
    }
  }

  private pickDefaultTypeForParent(parent: CardSummaryDto | null): WorkItemTypeDto | null {
    return pickDefaultWorkItemTypeForParent(this.orderedWorkItemTypes(), parent);
  }

  private composerAllowedColumnsForType(typeId: string | null): readonly BoardColumnDto[] {
    const allowed = this.allowedColumnsForType(typeId);
    const nonDone = allowed.filter((c) => c.stage !== ColumnStages.Done);
    return nonDone.length > 0 ? nonDone : allowed;
  }

  private allowedColumnsForType(typeId: string | null): readonly BoardColumnDto[] {
    const cols = this.orderedColumns();
    if (!typeId) {
      return cols;
    }
    const wit = this.workItemTypeLookup().get(typeId);
    if (!wit || wit.allowedStatusIds.length === 0) {
      return cols;
    }
    const allowedSet = new Set(wit.allowedStatusIds);
    const filtered = cols.filter((c) => allowedSet.has(c.id));
    return filtered.length > 0 ? filtered : cols;
  }

  private scheduleComposerFocus(): void {
    if (this.focusTimer !== null) {
      clearTimeout(this.focusTimer);
    }
    this.focusTimer = setTimeout(() => {
      this.focusTimer = null;
      const input = this.composerTitleInput()?.nativeElement;
      if (!input) {
        return;
      }
      input.focus({ preventScroll: true });
      const scroller = this.hierarchyScroll()?.nativeElement;
      if (scroller && scroller.scrollLeft > 0) {
        scroller.scrollLeft = 0;
      }
    }, 0);
  }
}
