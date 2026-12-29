import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { BreakpointObserver } from '@angular/cdk/layout';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import {
  Component,
  DestroyRef,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
import { MatRippleModule, provideNativeDateAdapter } from '@angular/material/core';
import {
  MatDatepicker,
  MatDatepickerInputEvent,
  MatDatepickerModule,
} from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, ParamMap, Router, RouterLink, convertToParamMap } from '@angular/router';
import { EMPTY, debounceTime, fromEvent, map, of, switchMap } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  fromIsoDateString,
  isIsoDateDueSoon,
  isIsoDateOverdue,
  isIsoDateToday,
  toMiddayUtcIso,
} from '../../../core/api/iso-date';
import {
  BoardBackgroundTypes,
  BoardCardSortDirection,
  BoardCardSortField,
  BoardColumnDto,
  BoardDetailDto,
  BoardLabelDto,
  BoardRoles,
  BoardSwimlaneDto,
  BulkCardActionTypes,
  CardDensities,
  CardDensity,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
  CustomFieldTypes,
  ProjectBoardColumnDto,
  ProjectBoardDto,
  SavedBoardViewDto,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import {
  BulkCardActionRequest,
  CardDetailDto,
  CardSummaryDto,
} from '../../../core/models/card.models';
import { BoardFilterPreset } from '../../../core/models/workspace.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardService } from '../../../core/services/board/board.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { OfflineOutboxService } from '../../../core/services/offline-outbox/offline-outbox.service';
import { SavedViewService } from '../../../core/services/saved-view/saved-view.service';
import { TemplateService } from '../../../core/services/template/template.service';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { getAvatarColors, getAvatarInitials } from '../../../core/utils/avatar';
import {
  COLUMN_LOAD_MORE_BATCH_SIZE,
  formatRecurrenceCadence,
  formatRequeueCountdown,
  resolveBoardFeatures,
  resolveDoneCardRetentionDays,
  resolveResolutionOptions,
  resolutionTone,
} from '../../../core/utils/board-features';
import {
  BOARD_CARD_SORT_FIELDS,
  BOARD_CARD_SORT_OPTIONS,
  BoardCardSortOption,
  boardSortDirectionLabel,
  compareCardsByBoardSort,
  defaultBoardSortDirection,
  getBoardSortOption,
  normalizeBoardSortDirection,
  normalizeBoardSortField,
  readStoredBoardSort,
  resolveBoardDefaultSort,
  writeStoredBoardSort,
} from '../../../core/utils/board-sort';
import {
  ColumnAgeSeverity,
  formatColumnAgeShort,
  formatColumnAgeTooltip,
  getColumnAgeSeverity,
  hasColumnAge,
} from '../../../core/utils/column-age';
import {
  BoardFilterGroup,
  FilterEvaluationContext,
  countActiveFilterRules,
  createEmptyFilterGroup,
  createFilterEvaluationContext,
  decodeFilterGroupParam,
  encodeFilterGroupParam,
  evaluateFilterGroup,
  formatFilterConditionChip,
  getFilterFieldDefinitions,
  hasActiveFilterGroup,
  normalizeSavedFilterGroup,
  pruneFilterGroup,
} from '../../../core/utils/board-filter';
import {
  LIST_SORT_FIELDS,
  readStoredListColumns,
  writeStoredListColumns,
} from '../../../core/utils/list-columns';
import { compareOrdinal } from '../../../core/utils/ordinal';
import { parseBooleanFlagParam } from '../../../core/utils/query-param-state';
import {
  navigateWithQueryParams,
  paramMapToRecord,
  readEnumParam,
  readIntParam,
  readIsoDateParam,
  serializeQueryParams,
} from '../../../core/utils/url-query-sync';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import {
  AnalyticsWeightMode,
  BoardAnalyticsViewComponent,
} from '../board-analytics-view/board-analytics-view.component';
import {
  BoardAutomationDialogComponent,
  BoardAutomationDialogResult,
} from '../board-automation-dialog/board-automation-dialog.component';
import {
  BoardCalendarViewComponent,
  CalendarMode,
} from '../board-calendar-view/board-calendar-view.component';
import { BoardDialogComponent } from '../board-dialog/board-dialog.component';
import {
  BulkEditDialogComponent,
  BulkEditDialogData,
  BulkEditDialogResult,
} from '../bulk-edit-dialog/bulk-edit-dialog.component';
import {
  BoardHierarchyViewComponent,
  TreeCreateItemEvent,
  TreeReorderEvent,
  TreeReparentEvent,
} from '../board-hierarchy-view/board-hierarchy-view.component';
import { BoardTimelineViewComponent } from '../board-timeline-view/board-timeline-view.component';
import { BoardFilterBuilderComponent } from '../board-filter-builder/board-filter-builder.component';
import {
  BoardListViewComponent,
  ListSortField,
  defaultListSortAscending,
} from '../board-list-view/board-list-view.component';
import {
  BoardPortabilityDialogComponent,
  BoardPortabilityDialogResult,
} from '../board-portability-dialog/board-portability-dialog.component';
import { BoardShareDialogComponent } from '../board-share-dialog/board-share-dialog.component';
import {
  CardFlagDialogComponent,
  CardFlagDialogData,
  CardFlagDialogResult,
} from '../card-flag-dialog/card-flag-dialog.component';
import {
  CardResolutionDialogComponent,
  CardResolutionDialogData,
  CardResolutionDialogResult,
} from '../card-resolution-dialog/card-resolution-dialog.component';
import { CardDetailDrawerComponent } from '../card-detail-drawer/card-detail-drawer.component';
import { ColumnDialogComponent } from '../column-dialog/column-dialog.component';
import {
  CreateCardDialogComponent,
  CreateCardDialogData,
  CreateCardDialogResult,
} from '../create-card-dialog/create-card-dialog.component';
import { CustomFieldManagerDialogComponent } from '../custom-field-manager-dialog/custom-field-manager-dialog.component';
import { LabelManagerDialogComponent } from '../label-manager-dialog/label-manager-dialog.component';
import {
  ProjectBoardDialogComponent,
  ProjectBoardDialogResult,
} from '../project-board-dialog/project-board-dialog.component';
import { ShortcutsHelpDialogComponent } from '../shortcuts-help-dialog/shortcuts-help-dialog.component';
import { SwimlaneDialogComponent } from '../swimlane-dialog/swimlane-dialog.component';
import { WorkItemTypesDialogComponent } from '../work-item-types-dialog/work-item-types-dialog.component';

export type GroupByMode =
  'none' | 'custom' | 'epic' | 'workType' | 'priority' | 'assignee' | 'label' | 'flagged';
export type BoardViewMode = 'board' | 'list' | 'calendar' | 'analytics' | 'tree' | 'timeline';
export type DueFilterState = 'all' | 'overdue' | 'dueToday' | 'dueSoon' | 'unscheduled';

const VIEW_MODES: readonly BoardViewMode[] = [
  'board',
  'list',
  'calendar',
  'analytics',
  'tree',
  'timeline',
];
const GROUP_BY_MODES: readonly GroupByMode[] = [
  'none',
  'custom',
  'epic',
  'workType',
  'priority',
  'assignee',
  'label',
  'flagged',
];
const DUE_FILTER_STATES: readonly DueFilterState[] = [
  'all',
  'overdue',
  'dueToday',
  'dueSoon',
  'unscheduled',
];
const CALENDAR_MODES: readonly CalendarMode[] = ['month', 'week'];
const ANALYTICS_WINDOWS: readonly number[] = [7, 30, 90];
const ANALYTICS_WEIGHTS: readonly AnalyticsWeightMode[] = ['cards', 'points'];
const PRIORITY_PARAM_VALUES: readonly CardPriority[] = [
  CardPriorities.None,
  CardPriorities.Low,
  CardPriorities.Medium,
  CardPriorities.High,
  CardPriorities.Urgent,
];
const DENSITY_BY_PARAM: Record<'compact' | 'comfortable' | 'detailed', CardDensity> = {
  compact: CardDensities.Compact,
  comfortable: CardDensities.Comfortable,
  detailed: CardDensities.Detailed,
};
const DENSITY_TO_PARAM: Record<CardDensity, 'compact' | 'comfortable' | 'detailed'> = {
  0: 'compact',
  1: 'comfortable',
  2: 'detailed',
};

const BACKLOG_PREF_STORAGE_PREFIX = 'slide.board.showBacklog.';

function readStoredBacklogPreference(boardId: string | null | undefined): boolean {
  if (!boardId || typeof localStorage === 'undefined') {
    return true;
  }
  try {
    return localStorage.getItem(`${BACKLOG_PREF_STORAGE_PREFIX}${boardId}`) !== '0';
  } catch {
    return true;
  }
}

function writeStoredBacklogPreference(boardId: string, show: boolean): void {
  if (!boardId || typeof localStorage === 'undefined') {
    return;
  }
  try {
    if (show) {
      localStorage.removeItem(`${BACKLOG_PREF_STORAGE_PREFIX}${boardId}`);
    } else {
      localStorage.setItem(`${BACKLOG_PREF_STORAGE_PREFIX}${boardId}`, '0');
    }
  } catch {
    // Ignore storage quota / privacy mode errors
  }
}

interface DropTargetData {
  readonly boardColumnId: string;
  readonly swimlaneId: string | null;
  readonly dynamicValue?: string | number | null;
}

interface SwimlaneRowView {
  readonly id: string;
  readonly title: string;
  readonly color: string | null;
  readonly icon?: string | null;
  readonly swimlaneId: string | null;
  readonly dynamicValue?: string | number | null;
  readonly isCustom: boolean;
  readonly customLane?: BoardSwimlaneDto;
}

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

const PRIORITY_COLORS: Record<CardPriority, string> = {
  0: '#94a3b8',
  1: '#0ea5e9',
  2: '#d97706',
  3: '#ea580c',
  4: '#dc2626',
};

const PRIORITY_ICONS: Record<CardPriority, string> = {
  0: 'remove',
  1: 'keyboard_arrow_down',
  2: 'drag_handle',
  3: 'keyboard_arrow_up',
  4: 'keyboard_double_arrow_up',
};

@Component({
  selector: 'app-board-workspace',
  providers: [provideNativeDateAdapter()],
  imports: [
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    MatBadgeModule,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatChipsModule,
    MatDatepickerModule,
    MatDividerModule,
    MatExpansionModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatListModule,
    MatMenuModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    MatRippleModule,
    MatSelectModule,
    MatSidenavModule,
    MatTabsModule,
    MatTooltipModule,
    CardDetailDrawerComponent,
    BoardFilterBuilderComponent,
    BoardHierarchyViewComponent,
    BoardListViewComponent,
    BoardCalendarViewComponent,
    BoardAnalyticsViewComponent,
    BoardTimelineViewComponent,
  ],
  templateUrl: './board-workspace.component.html',
  styleUrl: './board-workspace.component.scss',
})
export class BoardWorkspaceComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly boardService = inject(BoardService);
  private readonly boardRealtimeService = inject(BoardRealtimeService);
  private readonly cardCollaborationService = inject(CardCollaborationService);
  private readonly cardService = inject(CardService);
  private readonly offlineOutboxService = inject(OfflineOutboxService, { optional: true });
  private readonly savedViewService = inject(SavedViewService);
  private readonly templateService = inject(TemplateService);
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breakpointObserver = inject(BreakpointObserver);
  private readonly hierarchyView = viewChild(BoardHierarchyViewComponent);

  protected readonly isMobileSidebar = toSignal(
    this.breakpointObserver.observe('(max-width: 899px)').pipe(map((r) => r.matches)),
    { initialValue: false },
  );

  private readonly paramMap = toSignal(this.route.paramMap, {
    initialValue: this.route.snapshot?.paramMap ?? convertToParamMap({}),
  });
  private readonly queryParamMap = toSignal(this.route.queryParamMap ?? EMPTY, {
    initialValue: this.route.snapshot?.queryParamMap ?? convertToParamMap({}),
  });
  private loadedBoardId: string | null = null;
  private loadedCardKey: string | null = null;
  private cardLoadSeq = 0;
  private isHydratingFromRoute = false;
  private hasExplicitGroupParam = false;
  private hasExplicitViewParam = false;
  private hasAnyExplicitViewOrFilterParam = false;
  private appliedInitialDefaultForBoardId: string | null = null;
  private hasExplicitDensityParam = false;
  private hasExplicitBacklogParam = false;
  private hasExplicitBoardSortParam = false;
  private hasStoredBoardSort = false;
  private loadingFullBoard = false;
  private pendingQuerySignature: string | null = null;
  private prevNavKey = 'board|';
  private lastLocalMutationAt = 0;

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly offlineSnapshotSavedAt = signal<string | null>(null);
  protected readonly board = signal<BoardDetailDto | null>(null);
  protected readonly activeCard = signal<CardDetailDto | null>(null);
  protected readonly activeCardMenuCard = signal<CardSummaryDto | null>(null);
  protected readonly activeTimer = this.timeTrackingService.activeTimer;
  protected readonly avatarInitials = getAvatarInitials;
  protected readonly avatarColors = getAvatarColors;
  protected readonly presenceUsers = this.boardRealtimeService.presence;
  protected readonly realtimeConnectionState = this.boardRealtimeService.connectionState;
  protected readonly coverThumbUrls = signal<Record<string, string>>({});

  protected readonly sidebarCollapsed = signal(false);
  protected readonly mobileSidebarOpen = signal(false);
  protected readonly mobileFiltersOpen = signal(false);
  protected readonly showBacklogColumn = signal(true);
  protected readonly showExpiredDoneCards = signal(false);
  protected readonly activeSubBoardId = signal<string | null>(null);
  protected readonly draggingCard = signal<CardSummaryDto | null>(null);
  protected readonly boardCardsCapped = signal(false);
  protected readonly loadedFullBoardId = signal<string | null>(null);
  protected readonly maxExpandedStageLimit = signal<number | null>(null);
  protected readonly loadingMoreColumnIds = signal<ReadonlySet<string>>(new Set());

  protected readonly viewMode = signal<BoardViewMode>('board');
  protected readonly searchQuery = signal('');
  protected readonly filterPriority = signal<CardPriority | null>(null);
  protected readonly filterLabelId = signal<string | null>(null);
  protected readonly filterAssigneeId = signal<string | null>(null);
  protected readonly filterWorkTypeId = signal<string | null>(null);
  protected readonly filterParentCardId = signal<string | null>(null);
  protected readonly filterDueState = signal<DueFilterState>('all');
  protected readonly showFilterBuilder = signal(false);
  protected readonly filterGroup = signal<BoardFilterGroup>(createEmptyFilterGroup('and'));
  protected readonly listVisibleColumns = signal<readonly string[] | null>(null);
  protected readonly showSaveViewComposer = signal(false);
  protected readonly newSavedViewName = signal('');
  protected readonly newSavedViewShared = signal(false);
  protected readonly newSavedViewDefault = signal(false);
  protected readonly savedViewBusy = signal(false);

  protected readonly collapsedSwimlaneRowIds = signal<ReadonlySet<string>>(new Set());
  protected readonly manuallyExpandedEmptySwimlaneRowIds = signal<ReadonlySet<string>>(new Set());

  protected readonly selectionMode = signal(false);
  protected readonly selectedCardIds = signal<ReadonlySet<string>>(new Set());
  protected readonly focusedCardId = signal<string | null>(null);
  protected readonly bulkBusy = signal(false);

  protected readonly groupBy = signal<GroupByMode>('none');
  protected readonly boardSortField = signal<BoardCardSortField>('manual');
  protected readonly boardSortDirection = signal<BoardCardSortDirection>('asc');
  protected readonly applyingBoardSort = signal(false);
  protected readonly density = signal<CardDensity>(CardDensities.Comfortable);
  protected readonly mobileActiveColumnId = signal<string | null>(null);
  protected readonly listSortField = signal<ListSortField>('column');
  protected readonly listSortAscending = signal<boolean>(true);
  protected readonly calendarMode = signal<CalendarMode>('month');
  protected readonly calendarDateIso = signal<string>('');
  protected readonly calendarShowCompleted = signal<boolean>(false);
  protected readonly analyticsWindowDays = signal<number>(30);
  protected readonly analyticsWeightMode = signal<AnalyticsWeightMode>('cards');

  protected readonly showArchivePanel = signal(false);
  protected readonly archivedCards = signal<CardSummaryDto[]>([]);
  protected readonly treeCreateBusy = signal(false);

  protected readonly cardDensityConstants = CardDensities;
  protected readonly columnStageConstants = ColumnStages;
  protected readonly cardPriorityConstants = CardPriorities;

  protected readonly features = computed(() => resolveBoardFeatures(this.board()));

  protected readonly availableBoardSortOptions = computed<readonly BoardCardSortOption[]>(() => {
    const f = this.features();
    const activeField = this.boardSortField();
    return BOARD_CARD_SORT_OPTIONS.filter(
      (opt) => !opt.featureFlag || f[opt.featureFlag] || opt.field === activeField,
    );
  });

  protected readonly activeBoardSortOption = computed<BoardCardSortOption>(() =>
    getBoardSortOption(this.boardSortField()),
  );

  protected readonly activeBoardSortDirectionLabel = computed<string>(() =>
    boardSortDirectionLabel(this.boardSortField(), this.boardSortDirection()),
  );

  protected readonly isBoardSorted = computed(() => this.boardSortField() !== 'manual');

  protected readonly canEdit = computed(() => {
    const role = this.board()?.role;
    return role === BoardRoles.Owner || role === BoardRoles.Editor;
  });

  protected readonly isOwner = computed(() => this.board()?.role === BoardRoles.Owner);

  protected readonly backgroundClass = computed(() => {
    const bg = this.board()?.backgroundType;
    switch (bg) {
      case BoardBackgroundTypes.Tint:
        return 'tint';
      case BoardBackgroundTypes.Dots:
        return 'dots';
      case BoardBackgroundTypes.Grid:
        return 'grid';
      case BoardBackgroundTypes.CoverImage:
        return 'cover';
      default:
        return 'default';
    }
  });

  protected readonly coverImageStyle = computed(() => {
    const current = this.board();
    if (current?.backgroundType === BoardBackgroundTypes.CoverImage && current.backgroundValue) {
      return `url("${current.backgroundValue}")`;
    }
    return null;
  });

  protected readonly labelLookup = computed(() => {
    const map = new Map<string, BoardLabelDto>();
    for (const label of this.board()?.labels ?? []) {
      map.set(label.id, label);
    }
    return map;
  });

  protected readonly orderedColumns = computed(() => {
    return [...(this.board()?.columns ?? [])]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position));
  });

  protected readonly statusColumnLookup = computed(() => {
    const map = new Map<string, BoardColumnDto>();
    for (const col of this.board()?.columns ?? []) {
      map.set(col.id, col);
    }
    return map;
  });

  protected readonly workItemTypes = computed<readonly WorkItemTypeDto[]>(() => {
    return [...(this.board()?.workItemTypes ?? [])].sort((a, b) =>
      compareOrdinal(a.position, b.position),
    );
  });

  protected readonly workItemTypeLookup = computed(() => {
    const map = new Map<string, WorkItemTypeDto>();
    for (const wit of this.workItemTypes()) {
      map.set(wit.id, wit);
    }
    return map;
  });

  protected readonly availableSubBoards = computed<readonly ProjectBoardDto[]>(() => {
    const current = this.board();
    if (!current) {
      return [];
    }
    if (current.projectBoards && current.projectBoards.length > 0) {
      return [...current.projectBoards].sort((a, b) => compareOrdinal(a.position, b.position));
    }

    // Fallback virtual sub-board when legacy/unit mock DTO omits projectBoards
    const cols = this.orderedColumns();
    return [
      {
        id: `virtual-main-${current.id}`,
        boardId: current.id,
        name: 'Main Board',
        description: null,
        icon: 'view_kanban',
        isDefault: true,
        position: 'V',
        filteredWorkItemTypeIds: [],
        columns: cols.map((c) => ({
          id: c.id,
          projectBoardId: `virtual-main-${current.id}`,
          title: c.title,
          position: c.position,
          wipLimit: c.wipLimit,
          enforceWipLimit: c.enforceWipLimit,
          isCollapsed: c.isCollapsed,
          mappedStatusIds: [c.id],
        })),
      },
    ];
  });

  protected readonly activeSubBoard = computed<ProjectBoardDto | null>(() => {
    const boards = this.availableSubBoards();
    if (boards.length === 0) {
      return null;
    }
    const chosenId = this.activeSubBoardId();
    return (
      (chosenId ? boards.find((b) => b.id === chosenId) : null) ??
      boards.find((b) => b.isDefault) ??
      boards[0]
    );
  });

  protected readonly allSubBoardColumns = computed<readonly ProjectBoardColumnDto[]>(() => {
    const sb = this.activeSubBoard();
    if (!sb) {
      return [];
    }
    return [...sb.columns].sort((a, b) => compareOrdinal(a.position, b.position));
  });

  protected readonly backlogBoardColumns = computed<readonly ProjectBoardColumnDto[]>(() =>
    this.allSubBoardColumns().filter((col) => this.isBacklogBoardColumn(col)),
  );

  protected readonly hasToggleableBacklogColumn = computed(() => {
    const allCols = this.allSubBoardColumns();
    const backlogCols = this.backlogBoardColumns();
    return backlogCols.length > 0 && backlogCols.length < allCols.length;
  });

  protected readonly backlogTotalCardCount = computed(() =>
    this.backlogBoardColumns().reduce((sum, col) => sum + this.boardColumnActiveCount(col), 0),
  );

  protected readonly visibleBoardColumns = computed<readonly ProjectBoardColumnDto[]>(() => {
    const all = this.allSubBoardColumns();
    if (
      this.viewMode() === 'board' &&
      this.hasToggleableBacklogColumn() &&
      !this.showBacklogColumn()
    ) {
      return all.filter((col) => !this.isBacklogBoardColumn(col));
    }
    return all;
  });

  protected readonly boardPermittedWorkTypes = computed<readonly WorkItemTypeDto[]>(() => {
    const all = this.workItemTypes();
    const filterIds = this.activeSubBoard()?.filteredWorkItemTypeIds ?? [];
    if (filterIds.length === 0) {
      return all;
    }
    const allowed = new Set(filterIds);
    return all.filter((t) => allowed.has(t.id));
  });

  protected readonly epicCards = computed(() =>
    (this.board()?.cards ?? [])
      .filter((c) => !c.isArchived && (c.workItemTypeHierarchyLevel ?? 0) >= 1)
      .sort((a, b) => a.cardKey.localeCompare(b.cardKey)),
  );

  protected readonly activeMobileColumn = computed(() => {
    const cols = this.visibleBoardColumns();
    if (cols.length === 0) {
      return null;
    }
    const selectedId = this.mobileActiveColumnId();
    return cols.find((c) => c.id === selectedId) ?? cols[0];
  });

  protected readonly activeProjectCards = computed<readonly CardSummaryDto[]>(() =>
    (this.board()?.cards ?? []).filter((c) => !c.isArchived),
  );

  protected readonly filteredCards = computed(() => {
    const current = this.board();
    if (!current) {
      return [];
    }
    const subBoardTypeScope = this.activeSubBoard()?.filteredWorkItemTypeIds ?? [];
    const subBoardTypeSet = subBoardTypeScope.length > 0 ? new Set(subBoardTypeScope) : null;
    const parentCardId = this.filterParentCardId();
    const criteria = this.activeFilterCriteria(current);

    return current.cards.filter((c) => {
      if (c.isArchived) {
        return false;
      }
      if (subBoardTypeSet && (!c.workItemTypeId || !subBoardTypeSet.has(c.workItemTypeId))) {
        return false;
      }
      if (parentCardId && c.parentCardId !== parentCardId) {
        return false;
      }
      return this.matchesCommonFilterCriteria(c, criteria);
    });
  });

  protected readonly treeMatchedCards = computed<readonly CardSummaryDto[]>(() => {
    const current = this.board();
    if (!current) {
      return [];
    }
    const active = this.activeProjectCards();
    const parentFilterId = this.filterParentCardId();
    const criteria = this.activeFilterCriteria(current);

    let scopedIds: Set<string> | null = null;
    if (parentFilterId) {
      scopedIds = new Set<string>([parentFilterId]);
      let added = true;
      while (added) {
        added = false;
        for (const card of active) {
          if (!scopedIds.has(card.id) && card.parentCardId && scopedIds.has(card.parentCardId)) {
            scopedIds.add(card.id);
            added = true;
          }
        }
      }
    }

    return active.filter((c) => {
      if (scopedIds && !scopedIds.has(c.id)) {
        return false;
      }
      return this.matchesCommonFilterCriteria(c, criteria);
    });
  });

  private activeFilterCriteria(current: BoardDetailDto): {
    readonly query: string;
    readonly prio: CardPriority | null;
    readonly labelId: string | null;
    readonly assigneeId: string | null;
    readonly workTypeFilterId: string | null;
    readonly dueState: DueFilterState;
    readonly doneColIds: Set<string>;
    readonly filterGroup: BoardFilterGroup;
    readonly filterEvalContext: FilterEvaluationContext;
    readonly nowMs: number;
    readonly sevenDaysMs: number;
  } {
    const nowMs = Date.now();
    return {
      query: this.searchQuery().trim().toLowerCase(),
      prio: this.filterPriority(),
      labelId: this.filterLabelId(),
      assigneeId: this.filterAssigneeId(),
      workTypeFilterId: this.filterWorkTypeId(),
      dueState: this.filterDueState(),
      doneColIds: new Set(
        current.columns.filter((c) => c.stage === ColumnStages.Done).map((c) => c.id),
      ),
      filterGroup: this.filterGroup(),
      filterEvalContext: createFilterEvaluationContext(current, nowMs),
      nowMs,
      sevenDaysMs: nowMs + 7 * 86_400_000,
    };
  }

  private matchesCommonFilterCriteria(
    c: CardSummaryDto,
    criteria: {
      readonly query: string;
      readonly prio: CardPriority | null;
      readonly labelId: string | null;
      readonly assigneeId: string | null;
      readonly workTypeFilterId: string | null;
      readonly dueState: DueFilterState;
      readonly doneColIds: Set<string>;
      readonly filterGroup: BoardFilterGroup;
      readonly filterEvalContext: FilterEvaluationContext;
      readonly nowMs: number;
      readonly sevenDaysMs: number;
    },
  ): boolean {
    if (criteria.workTypeFilterId && c.workItemTypeId !== criteria.workTypeFilterId) {
      return false;
    }
    if (
      criteria.query &&
      !c.title.toLowerCase().includes(criteria.query) &&
      !c.cardKey.toLowerCase().includes(criteria.query) &&
      !(c.parentCardKey?.toLowerCase().includes(criteria.query) ?? false) &&
      !(c.parentCardTitle?.toLowerCase().includes(criteria.query) ?? false) &&
      !(c.flagNote?.toLowerCase().includes(criteria.query) ?? false) &&
      !c.assignees.some((a) => a.username.toLowerCase().includes(criteria.query))
    ) {
      return false;
    }
    if (criteria.prio !== null && c.priority !== criteria.prio) {
      return false;
    }
    if (criteria.labelId && !c.labelIds.includes(criteria.labelId)) {
      return false;
    }
    if (criteria.assigneeId && !c.assignees.some((a) => a.userId === criteria.assigneeId)) {
      return false;
    }
    if (criteria.dueState === 'overdue') {
      if (
        !c.dueDate ||
        criteria.doneColIds.has(c.columnId) ||
        !isIsoDateOverdue(c.dueDate, criteria.nowMs)
      ) {
        return false;
      }
    } else if (criteria.dueState === 'dueToday') {
      if (
        !c.dueDate ||
        criteria.doneColIds.has(c.columnId) ||
        !isIsoDateToday(c.dueDate, criteria.nowMs)
      ) {
        return false;
      }
    } else if (criteria.dueState === 'dueSoon') {
      if (
        !c.dueDate ||
        criteria.doneColIds.has(c.columnId) ||
        !isIsoDateDueSoon(c.dueDate, 7, criteria.nowMs)
      ) {
        return false;
      }
    } else if (criteria.dueState === 'unscheduled') {
      if (c.dueDate || c.startDate) {
        return false;
      }
    }
    if (!evaluateFilterGroup(c, criteria.filterGroup, criteria.filterEvalContext)) {
      return false;
    }
    return true;
  }

  protected readonly activeBuilderRuleCount = computed(() =>
    countActiveFilterRules(this.filterGroup()),
  );

  protected readonly activeConditionChips = computed<
    readonly {
      readonly id: string;
      readonly label: string;
      readonly kind: 'builder' | 'priority' | 'label' | 'epic';
    }[]
  >(() => {
    const current = this.board();
    const chips: {
      readonly id: string;
      readonly label: string;
      readonly kind: 'builder' | 'priority' | 'label' | 'epic';
    }[] = [];

    const prio = this.filterPriority();
    if (prio !== null) {
      chips.push({
        id: 'legacy-priority',
        label: `Priority is ${PRIORITY_LABELS[prio]}`,
        kind: 'priority',
      });
    }
    const labelId = this.filterLabelId();
    if (labelId && current) {
      const lbl = current.labels.find((l) => l.id === labelId);
      if (lbl) {
        chips.push({ id: 'legacy-label', label: `Label: ${lbl.name}`, kind: 'label' });
      }
    }
    const epicId = this.filterParentCardId();
    if (epicId && current) {
      const epic = current.cards.find((c) => c.id === epicId);
      if (epic) {
        chips.push({ id: 'legacy-epic', label: `Epic: ${epic.cardKey}`, kind: 'epic' });
      }
    }

    if (current) {
      const fields = getFilterFieldDefinitions(current);
      const group = this.filterGroup();
      for (const cond of group.conditions) {
        const isActive =
          cond.kind === 'rule'
            ? countActiveFilterRules({ ...group, conditions: [cond] }) > 0
            : hasActiveFilterGroup(cond);
        if (!isActive) {
          continue;
        }
        chips.push({
          id: cond.id,
          label: formatFilterConditionChip(cond, fields),
          kind: 'builder',
        });
      }
    }

    return chips;
  });

  protected readonly hasActiveFilters = computed(
    () =>
      this.searchQuery().trim().length > 0 ||
      this.filterPriority() !== null ||
      this.filterLabelId() !== null ||
      this.filterAssigneeId() !== null ||
      this.filterWorkTypeId() !== null ||
      this.filterParentCardId() !== null ||
      this.filterDueState() !== 'all' ||
      hasActiveFilterGroup(this.filterGroup()),
  );

  protected readonly activeFilterCount = computed(() => {
    let count = 0;
    if (this.searchQuery().trim().length > 0) count++;
    if (this.filterPriority() !== null) count++;
    if (this.filterLabelId() !== null) count++;
    if (this.filterAssigneeId() !== null) count++;
    if (this.filterWorkTypeId() !== null) count++;
    if (this.filterParentCardId() !== null) count++;
    if (this.filterDueState() !== 'all') count++;
    count += countActiveFilterRules(this.filterGroup());
    if (this.groupBy() !== 'none') count++;
    return count;
  });

  protected readonly selectedCount = computed(() => this.selectedCardIds().size);

  protected readonly swimlaneRows = computed<SwimlaneRowView[]>(() => {
    const current = this.board();
    const mode = this.groupBy();
    if (!current || mode === 'none') {
      return [];
    }

    if (mode === 'custom') {
      const customLanes = [...current.swimlanes]
        .sort((a, b) => compareOrdinal(a.position, b.position))
        .map<SwimlaneRowView>((lane) => ({
          id: lane.id,
          title: lane.title,
          color: lane.color,
          swimlaneId: lane.id,
          isCustom: true,
          customLane: lane,
        }));

      return [
        ...customLanes,
        {
          id: 'general',
          title: 'General',
          color: null,
          swimlaneId: null,
          isCustom: false,
        },
      ];
    }

    if (mode === 'epic') {
      const epics = this.epicCards().map<SwimlaneRowView>((epic) => ({
        id: `epic-${epic.id}`,
        title: `${epic.cardKey} · ${epic.title}`,
        color: epic.workItemTypeColor ?? '#9333ea',
        icon: epic.workItemTypeIcon ?? 'bolt',
        swimlaneId: null,
        dynamicValue: epic.id,
        isCustom: false,
      }));
      return [
        ...epics,
        {
          id: 'epic-none',
          title: 'No Parent Epic',
          color: '#64748b',
          swimlaneId: null,
          dynamicValue: null,
          isCustom: false,
        },
      ];
    }

    if (mode === 'workType') {
      const types = this.boardPermittedWorkTypes().map<SwimlaneRowView>((wit) => ({
        id: `type-${wit.id}`,
        title: wit.name,
        color: wit.color,
        icon: wit.icon,
        swimlaneId: null,
        dynamicValue: wit.id,
        isCustom: false,
      }));
      return types;
    }

    if (mode === 'priority') {
      return [
        CardPriorities.Urgent,
        CardPriorities.High,
        CardPriorities.Medium,
        CardPriorities.Low,
        CardPriorities.None,
      ].map((priority) => ({
        id: `priority-${priority}`,
        title: `${PRIORITY_LABELS[priority]} Priority`,
        color: PRIORITY_COLORS[priority],
        swimlaneId: null,
        dynamicValue: priority,
        isCustom: false,
      }));
    }

    if (mode === 'assignee') {
      const memberRows: SwimlaneRowView[] = current.members.map((m) => ({
        id: `assignee-${m.userId}`,
        title: m.username,
        color: '#2563eb',
        swimlaneId: null,
        dynamicValue: m.userId,
        isCustom: false,
      }));
      return [
        ...memberRows,
        {
          id: 'assignee-none',
          title: 'Unassigned',
          color: '#64748b',
          swimlaneId: null,
          dynamicValue: null,
          isCustom: false,
        },
      ];
    }

    if (mode === 'flagged') {
      return [
        {
          id: 'flagged-yes',
          title: 'Flagged',
          color: '#d97706',
          icon: 'flag',
          swimlaneId: null,
          dynamicValue: 'flagged',
          isCustom: false,
        },
        {
          id: 'flagged-no',
          title: 'Not Flagged',
          color: '#64748b',
          icon: 'outlined_flag',
          swimlaneId: null,
          dynamicValue: 'unflagged',
          isCustom: false,
        },
      ];
    }

    const labelRows: SwimlaneRowView[] = current.labels.map((l) => ({
      id: `label-${l.id}`,
      title: l.name,
      color: l.color,
      swimlaneId: null,
      dynamicValue: l.id,
      isCustom: false,
    }));
    return [
      ...labelRows,
      {
        id: 'label-none',
        title: 'Unlabeled',
        color: '#64748b',
        swimlaneId: null,
        dynamicValue: null,
        isCustom: false,
      },
    ];
  });

  protected readonly doneRetentionDays = computed(() => resolveDoneCardRetentionDays(this.board()));

  protected readonly swimlaneRowCounts = computed<ReadonlyMap<string, number>>(() => {
    const rows = this.swimlaneRows();
    const cols = this.visibleBoardColumns();
    const mode = this.groupBy();
    const counts = new Map<string, number>();
    if (rows.length === 0 || cols.length === 0 || mode === 'none') {
      return counts;
    }
    const cards = this.filteredCards();
    const colStatusSets = cols.map((col) => new Set(col.mappedStatusIds));
    for (const row of rows) {
      let total = 0;
      for (const card of cards) {
        if (
          this.isCardHiddenByDoneRetention(card) ||
          !this.cardMatchesSwimlaneRow(card, mode, row)
        ) {
          continue;
        }
        for (const statusSet of colStatusSets) {
          if (statusSet.has(card.columnId)) {
            total++;
          }
        }
      }
      counts.set(row.id, total);
    }
    return counts;
  });

  protected readonly allSwimlaneRowsCollapsed = computed<boolean>(() => {
    const rows = this.swimlaneRows();
    if (rows.length === 0) {
      return false;
    }
    return rows.every((r) => this.isSwimlaneRowCollapsed(r));
  });

  constructor() {
    this.hydrateStateFromQueryParams(
      this.route.snapshot?.queryParamMap,
      this.route.snapshot?.paramMap?.get('boardId') ?? null,
    );
    this.prevNavKey = this.currentNavKey();

    effect(() => {
      if (!this.isMobileSidebar()) {
        untracked(() => this.mobileSidebarOpen.set(false));
      }
    });

    effect(() => {
      const counts = this.swimlaneRowCounts();
      untracked(() => {
        const expanded = this.manuallyExpandedEmptySwimlaneRowIds();
        if (expanded.size === 0) {
          return;
        }
        let changed = false;
        const next = new Set<string>();
        for (const id of expanded) {
          if ((counts.get(id) ?? 0) === 0) {
            next.add(id);
          } else {
            changed = true;
          }
        }
        if (changed) {
          this.manuallyExpandedEmptySwimlaneRowIds.set(next);
        }
      });
    });

    effect(() => {
      const params = this.paramMap();
      const qMap = this.queryParamMap();

      untracked(() => {
        const boardId = params?.get('boardId') ?? null;
        const cardKey = params?.get('cardKey') ?? null;

        if (boardId && boardId !== this.loadedBoardId) {
          this.pendingQuerySignature = null;
          this.appliedInitialDefaultForBoardId = null;
          this.loadedFullBoardId.set(null);
          this.boardCardsCapped.set(false);
          this.showExpiredDoneCards.set(false);
          this.maxExpandedStageLimit.set(null);
          this.loadingMoreColumnIds.set(new Set());
          this.loadingFullBoard = false;
          this.cardLoadSeq++;
          this.activeCard.set(null);
          this.hydrateStateFromQueryParams(qMap, boardId);
          this.prevNavKey = this.currentNavKey();
          this.loadedBoardId = boardId;
          this.loadedCardKey = cardKey;
          this.mobileSidebarOpen.set(false);
          this.loadBoard(boardId, cardKey);
          void this.boardRealtimeService.connectBoard(boardId);
          return;
        }

        if (boardId && cardKey !== this.loadedCardKey) {
          this.loadedCardKey = cardKey;
          if (cardKey) {
            this.loadCardByKey(boardId, cardKey);
          } else {
            this.cardLoadSeq++;
            this.activeCard.set(null);
          }
        }

        if (boardId && qMap) {
          const incomingSig = serializeQueryParams(paramMapToRecord(qMap));
          if (this.pendingQuerySignature !== null) {
            if (incomingSig === this.pendingQuerySignature) {
              this.pendingQuerySignature = null;
            }
          } else if (incomingSig !== serializeQueryParams(this.buildUrlQueryParams())) {
            const wasShowingArchive = this.showArchivePanel();
            const prevSortSig = `${this.boardSortField()}|${this.boardSortDirection()}`;
            this.hydrateStateFromQueryParams(qMap, boardId);
            this.prevNavKey = this.currentNavKey();
            const nextSortSig = `${this.boardSortField()}|${this.boardSortDirection()}`;
            if (prevSortSig !== nextSortSig && this.boardCardsCapped()) {
              this.maxExpandedStageLimit.set(null);
              this.loadBoard(boardId, this.loadedCardKey, true);
            }
            if (!wasShowingArchive && this.showArchivePanel() && this.board()) {
              this.loadArchivedCards(boardId);
            }
          }
        }
      });
    });

    effect(() => {
      const current = this.board();
      const capped = this.boardCardsCapped();
      const view = this.viewMode();
      const hasFilters = this.hasActiveFilters();
      const grp = this.groupBy();
      const subBoardTypeCount = this.activeSubBoard()?.filteredWorkItemTypeIds.length ?? 0;

      if (
        !current ||
        !capped ||
        this.loadingFullBoard ||
        (view === 'board' && !hasFilters && grp === 'none' && subBoardTypeCount === 0)
      ) {
        return;
      }

      this.loadingFullBoard = true;
      untracked(() => this.loadBoard(current.id, this.loadedCardKey, true, true));
    });

    effect(() => {
      if (!this.loadedBoardId || this.isHydratingFromRoute) {
        return;
      }
      const nextParams = this.buildUrlQueryParams();
      const nextNavKey = this.currentNavKey();
      const nextSig = serializeQueryParams(nextParams);
      const currentSig = serializeQueryParams(
        paramMapToRecord(untracked(() => this.queryParamMap())),
      );
      if (nextSig === currentSig || nextSig === this.pendingQuerySignature) {
        this.prevNavKey = nextNavKey;
        return;
      }

      const pushHistory = nextNavKey !== this.prevNavKey;
      this.prevNavKey = nextNavKey;
      this.pendingQuerySignature = nextSig;
      void navigateWithQueryParams(this.router, this.route, nextParams, !pushHistory).then(() => {
        if (this.pendingQuerySignature === nextSig) {
          this.pendingQuerySignature = null;
        }
      });
    });

    this.boardRealtimeService.events$
      .pipe(debounceTime(180), takeUntilDestroyed(this.destroyRef))
      .subscribe((evt) => {
        if (!this.loadedBoardId || evt.boardId !== this.loadedBoardId) {
          return;
        }
        const currentUserId = this.authService.currentUser()?.id ?? null;
        if (
          currentUserId &&
          evt.actorUserId === currentUserId &&
          Date.now() - this.lastLocalMutationAt < 1500
        ) {
          return;
        }
        this.loadBoard(this.loadedBoardId, this.loadedCardKey, true);
      });

    this.boardRealtimeService.reconnected$
      ?.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.loadedBoardId) {
          this.loadBoard(this.loadedBoardId, this.loadedCardKey, true);
        }
      });

    if (typeof window !== 'undefined') {
      fromEvent<KeyboardEvent>(window, 'keydown')
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((event) => this.handleBoardShortcut(event));
    }

    this.destroyRef.onDestroy(() => {
      void this.boardRealtimeService.disconnect();
      this.cardCollaborationService.clearCache();
    });
  }

  ngOnInit(): void {
    const boardId = this.route.snapshot.paramMap.get('boardId');
    const cardKey = this.route.snapshot.paramMap.get('cardKey');
    if (boardId && !this.loadedBoardId) {
      this.loadedBoardId = boardId;
      this.loadedCardKey = cardKey;
      this.loadBoard(boardId, cardKey);
      void this.boardRealtimeService.connectBoard(boardId);
    }
  }

  protected loadBoard(
    boardId: string,
    cardKeyToOpen: string | null = this.loadedCardKey,
    silent = false,
    forceFull = false,
  ): void {
    if (!silent) {
      this.loading.set(true);
    }
    this.errorMessage.set(null);

    const useCap = !forceFull && this.shouldRequestCappedBoard(boardId);
    const stageOverride = useCap ? this.maxExpandedStageLimit() : null;
    const sendExplicitSort =
      useCap &&
      (this.boardSortField() !== 'manual' ||
        this.hasExplicitBoardSortParam ||
        this.hasStoredBoardSort);
    const sortByParam = sendExplicitSort ? this.boardSortField() : null;
    const sortDirParam = sendExplicitSort ? this.boardSortDirection() : null;

    const boardRequest$ =
      sortByParam !== null
        ? this.boardService.getBoard(
            boardId,
            false,
            useCap,
            stageOverride,
            sortByParam,
            sortDirParam,
          )
        : this.boardService.getBoard(boardId, false, useCap, stageOverride);

    boardRequest$.subscribe({
      next: (detail) => {
        this.loadingFullBoard = false;
        this.offlineSnapshotSavedAt.set(null);
        this.board.set(detail);
        this.offlineOutboxService?.saveBoardSnapshot(detail);
        if (!this.hasExplicitBoardSortParam && !this.hasStoredBoardSort) {
          const boardDefault = resolveBoardDefaultSort(detail);
          this.boardSortField.set(boardDefault.field);
          this.boardSortDirection.set(boardDefault.direction);
        }
        const hasHiddenDone = Object.values(detail.hiddenDoneColumnCardCounts ?? {}).some(
          (n) => n > 0,
        );
        const anyCapped = this.hasAnyCappedColumns(detail) || (useCap && hasHiddenDone);
        this.boardCardsCapped.set(anyCapped);
        if (!useCap || !anyCapped) {
          this.loadedFullBoardId.set(boardId);
        }
        const features = resolveBoardFeatures(detail);
        if (!silent && this.appliedInitialDefaultForBoardId !== detail.id) {
          this.appliedInitialDefaultForBoardId = detail.id;
          if (!this.hasAnyExplicitViewOrFilterParam) {
            const defaultSaved = detail.savedViews.find((v) => v.isShared && v.isDefault);
            if (defaultSaved && this.isViewModeAllowed(defaultSaved.viewMode, features)) {
              this.isHydratingFromRoute = true;
              try {
                this.applySavedView(defaultSaved, true);
              } finally {
                this.isHydratingFromRoute = false;
              }
            } else if (!this.hasExplicitViewParam) {
              this.viewMode.set(this.resolveEffectiveDefaultViewMode(detail));
            }
          } else if (!this.hasExplicitViewParam) {
            this.viewMode.set(this.resolveEffectiveDefaultViewMode(detail));
          }
        }
        const activeMode = this.viewMode();
        if (!this.isViewModeAllowed(activeMode, features)) {
          this.viewMode.set('board');
        }
        if (!silent && !this.hasExplicitDensityParam) {
          this.density.set(detail.defaultCardDensity);
        }
        if (
          !this.hasExplicitGroupParam &&
          detail.swimlanes.length > 0 &&
          this.groupBy() === 'none'
        ) {
          this.groupBy.set('custom');
        }
        if (!silent) {
          this.hydrateCollapsedSwimlaneRows(detail.id, this.groupBy(), detail);
        }
        const subBoardCols = this.visibleBoardColumns();
        if (
          subBoardCols.length > 0 &&
          (!this.mobileActiveColumnId() ||
            !subBoardCols.some((c) => c.id === this.mobileActiveColumnId()))
        ) {
          this.mobileActiveColumnId.set(subBoardCols[0].id);
        }
        this.loading.set(false);
        this.loadCoverThumbnails(detail);
        if (!silent && this.showArchivePanel()) {
          this.loadArchivedCards(boardId);
        }
        if (cardKeyToOpen && cardKeyToOpen === this.loadedCardKey) {
          this.loadCardByKey(boardId, cardKeyToOpen);
        }
      },
      error: (err) => {
        this.loadingFullBoard = false;
        this.loading.set(false);
        const status = (err as { status?: number } | null)?.status;
        if (status === 0 && !this.board()) {
          const snapshot = this.offlineOutboxService?.getBoardSnapshot(boardId);
          if (snapshot) {
            this.board.set(snapshot.board);
            this.offlineSnapshotSavedAt.set(snapshot.savedAt || 'cached');
            return;
          }
        }
        if (!silent) {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load project.'));
        }
      },
    });
  }

  private shouldRequestCappedBoard(boardId: string): boolean {
    if (this.loadedFullBoardId() === boardId || this.showExpiredDoneCards()) {
      return false;
    }
    if (this.viewMode() !== 'board' || this.hasActiveFilters() || this.groupBy() !== 'none') {
      return false;
    }
    const current = this.board();
    if (current?.id === boardId) {
      return (this.activeSubBoard()?.filteredWorkItemTypeIds.length ?? 0) === 0;
    }
    return !this.activeSubBoardId();
  }

  private hasAnyCappedColumns(detail: BoardDetailDto): boolean {
    const counts = detail.columnCardCounts;
    if (!counts) {
      return false;
    }
    const loadedByCol = new Map<string, number>();
    for (const card of detail.cards) {
      if (!card.isArchived) {
        loadedByCol.set(card.columnId, (loadedByCol.get(card.columnId) ?? 0) + 1);
      }
    }
    return Object.entries(counts).some(([colId, total]) => (loadedByCol.get(colId) ?? 0) < total);
  }

  protected selectSubBoard(subBoard: ProjectBoardDto): void {
    this.activeSubBoardId.set(subBoard.id);
    this.filterWorkTypeId.set(null);
    this.viewMode.set('board');
    this.mobileSidebarOpen.set(false);
    const cols = [...subBoard.columns].sort((a, b) => compareOrdinal(a.position, b.position));
    this.mobileActiveColumnId.set(cols[0]?.id ?? null);
  }

  protected selectViewMode(mode: BoardViewMode): void {
    if (!this.isViewModeAllowed(mode, this.features())) {
      return;
    }
    this.viewMode.set(mode);
    this.focusedCardId.set(null);
    this.mobileSidebarOpen.set(false);
  }

  protected openCreateSubBoard(): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(ProjectBoardDialogComponent, {
      width: '680px',
      maxWidth: '95vw',
      data: {
        boardId: current.id,
        statuses: this.orderedColumns(),
        workItemTypes: this.workItemTypes(),
      },
    });

    ref.afterClosed().subscribe((result?: ProjectBoardDialogResult) => {
      if (result?.board) {
        this.activeSubBoardId.set(result.board.id);
        this.viewMode.set('board');
        this.loadBoard(current.id);
      }
    });
  }

  protected openConfigureSubBoard(subBoard: ProjectBoardDto | null = this.activeSubBoard()): void {
    const current = this.board();
    if (!current || !subBoard || !this.canEdit()) {
      return;
    }
    if (subBoard.id.startsWith('virtual-main-')) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(ProjectBoardDialogComponent, {
      width: '680px',
      maxWidth: '95vw',
      data: {
        boardId: current.id,
        statuses: this.orderedColumns(),
        workItemTypes: this.workItemTypes(),
        projectBoard: subBoard,
      },
    });

    ref.afterClosed().subscribe((result?: ProjectBoardDialogResult) => {
      if (result?.deletedBoardId) {
        this.activeSubBoardId.set(null);
        this.loadBoard(current.id);
      } else if (result?.board) {
        this.activeSubBoardId.set(result.board.id);
        this.loadBoard(current.id);
      }
    });
  }

  protected openWorkItemTypesDialog(): void {
    const current = this.board();
    if (!current) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(WorkItemTypesDialogComponent, {
      width: '760px',
      maxWidth: '95vw',
      data: {
        boardId: current.id,
        columns: this.orderedColumns(),
        types: this.workItemTypes(),
        canManageTypes: this.isOwner(),
      },
    });

    ref.afterClosed().subscribe((changed) => {
      if (changed || ref.componentInstance?.changed()) {
        this.loadBoard(current.id);
      }
    });
  }

  protected headerCreateCard(): void {
    if (!this.canEdit()) {
      return;
    }
    if (this.viewMode() === 'tree') {
      this.hierarchyView()?.openRootComposer();
      return;
    }
    const activeCol = this.activeMobileColumn();
    const targetCol =
      activeCol && this.canCreateInBoardColumn(activeCol)
        ? activeCol
        : this.firstCreatableBoardColumn();
    this.openCreateCardDialog(targetCol);
  }

  protected toggleBacklogColumn(): void {
    const next = !this.showBacklogColumn();
    this.hasExplicitBacklogParam = !next;
    this.showBacklogColumn.set(next);
    const boardId = this.board()?.id ?? this.loadedBoardId;
    if (boardId) {
      writeStoredBacklogPreference(boardId, next);
    }
    const visibleCols = this.visibleBoardColumns();
    if (
      visibleCols.length > 0 &&
      (!this.mobileActiveColumnId() ||
        !visibleCols.some((c) => c.id === this.mobileActiveColumnId()))
    ) {
      this.mobileActiveColumnId.set(visibleCols[0].id);
    }
  }

  protected isBacklogBoardColumn(col: ProjectBoardColumnDto): boolean {
    if (col.mappedStatusIds.length === 0) {
      return false;
    }
    const lookup = this.statusColumnLookup();
    return col.mappedStatusIds.every((id) => lookup.get(id)?.stage === ColumnStages.Backlog);
  }

  protected isCardExpiredByDoneRetention(card: CardSummaryDto): boolean {
    const days = this.doneRetentionDays();
    if (days <= 0) {
      return false;
    }
    const statusCol = this.statusColumnLookup().get(card.columnId);
    if (statusCol?.stage !== ColumnStages.Done) {
      return false;
    }
    const rawTs = card.completedAt ?? card.columnEnteredAt ?? card.modifiedAt;
    if (!rawTs) {
      return false;
    }
    const parsedMs = Date.parse(rawTs);
    if (Number.isNaN(parsedMs)) {
      return false;
    }
    return parsedMs < Date.now() - days * 86_400_000;
  }

  protected isCardHiddenByDoneRetention(card: CardSummaryDto): boolean {
    return !this.showExpiredDoneCards() && this.isCardExpiredByDoneRetention(card);
  }

  protected hiddenDoneCountForBoardColumn(boardCol: ProjectBoardColumnDto): number {
    const current = this.board();
    if (!current || this.doneRetentionDays() <= 0) {
      return 0;
    }
    const scopeIds = this.activeSubBoard()?.filteredWorkItemTypeIds ?? [];
    if (scopeIds.length === 0 && current.hiddenDoneColumnCardCounts) {
      let sum = 0;
      for (const sid of boardCol.mappedStatusIds) {
        sum += current.hiddenDoneColumnCardCounts[sid] ?? 0;
      }
      return sum;
    }
    const mappedSet = new Set(boardCol.mappedStatusIds);
    const scopeSet = scopeIds.length > 0 ? new Set(scopeIds) : null;
    return current.cards.filter(
      (c) =>
        !c.isArchived &&
        mappedSet.has(c.columnId) &&
        (!scopeSet || (c.workItemTypeId && scopeSet.has(c.workItemTypeId))) &&
        this.isCardExpiredByDoneRetention(c),
    ).length;
  }

  protected toggleShowExpiredDoneCards(): void {
    const next = !this.showExpiredDoneCards();
    this.showExpiredDoneCards.set(next);
    const current = this.board();
    if (next && current && this.loadedFullBoardId() !== current.id) {
      this.loadBoard(current.id, this.loadedCardKey, true);
    }
  }

  protected activeDueFilterLabel(): string {
    switch (this.filterDueState()) {
      case 'overdue':
        return 'Overdue';
      case 'dueToday':
        return 'Due Today';
      case 'dueSoon':
        return 'Due Next 7 Days';
      case 'unscheduled':
        return 'Unscheduled';
      default:
        return '';
    }
  }

  protected columnLoadedCardCount(boardCol: ProjectBoardColumnDto): number {
    const mappedSet = new Set(boardCol.mappedStatusIds);
    const scopeIds = this.activeSubBoard()?.filteredWorkItemTypeIds ?? [];
    const scopeSet = scopeIds.length > 0 ? new Set(scopeIds) : null;

    return (this.board()?.cards ?? []).filter(
      (c) =>
        !c.isArchived &&
        !this.isCardHiddenByDoneRetention(c) &&
        mappedSet.has(c.columnId) &&
        (!scopeSet || (c.workItemTypeId && scopeSet.has(c.workItemTypeId))),
    ).length;
  }

  protected columnRemainingCardCount(boardCol: ProjectBoardColumnDto): number {
    if (
      this.hasActiveFilters() ||
      (this.activeSubBoard()?.filteredWorkItemTypeIds.length ?? 0) > 0
    ) {
      return 0;
    }
    return Math.max(
      0,
      this.boardColumnActiveCount(boardCol) - this.columnLoadedCardCount(boardCol),
    );
  }

  protected nextColumnBatchCount(boardCol: ProjectBoardColumnDto): number {
    return Math.min(COLUMN_LOAD_MORE_BATCH_SIZE, this.columnRemainingCardCount(boardCol));
  }

  protected isColumnLoadingMore(boardColId: string): boolean {
    return this.loadingMoreColumnIds().has(boardColId);
  }

  protected loadMoreCardsForColumn(boardCol: ProjectBoardColumnDto): void {
    const current = this.board();
    if (
      !current ||
      boardCol.mappedStatusIds.length === 0 ||
      this.isColumnLoadingMore(boardCol.id)
    ) {
      return;
    }

    const skip = this.columnLoadedCardCount(boardCol);
    this.loadingMoreColumnIds.update((set) => new Set(set).add(boardCol.id));

    const sendSortForPage =
      this.boardSortField() !== 'manual' ||
      this.hasExplicitBoardSortParam ||
      this.hasStoredBoardSort;
    const excludeExpiredDone = !this.showExpiredDoneCards() && this.doneRetentionDays() > 0;
    const page$ = sendSortForPage
      ? excludeExpiredDone
        ? this.cardService.listColumnCardsPage(
            current.id,
            boardCol.mappedStatusIds,
            skip,
            COLUMN_LOAD_MORE_BATCH_SIZE,
            this.boardSortField(),
            this.boardSortDirection(),
            true,
          )
        : this.cardService.listColumnCardsPage(
            current.id,
            boardCol.mappedStatusIds,
            skip,
            COLUMN_LOAD_MORE_BATCH_SIZE,
            this.boardSortField(),
            this.boardSortDirection(),
          )
      : excludeExpiredDone
        ? this.cardService.listColumnCardsPage(
            current.id,
            boardCol.mappedStatusIds,
            skip,
            COLUMN_LOAD_MORE_BATCH_SIZE,
            undefined,
            undefined,
            true,
          )
        : this.cardService.listColumnCardsPage(
            current.id,
            boardCol.mappedStatusIds,
            skip,
            COLUMN_LOAD_MORE_BATCH_SIZE,
          );

    page$.subscribe({
      next: (page) => {
        let nextCardsSnapshot: CardSummaryDto[] = [];
        this.board.update((b) => {
          if (!b) {
            return b;
          }
          const mergedMap = new Map<string, CardSummaryDto>();
          for (const existing of b.cards) {
            mergedMap.set(existing.id, existing);
          }
          for (const incoming of page.cards) {
            mergedMap.set(incoming.id, incoming);
          }
          const mergedCards = Array.from(mergedMap.values()).sort((a, bCard) =>
            compareOrdinal(a.position, bCard.position),
          );
          nextCardsSnapshot = mergedCards;

          const nextCounts = b.columnCardCounts ? { ...b.columnCardCounts } : null;
          if (nextCounts && boardCol.mappedStatusIds.length === 1) {
            nextCounts[boardCol.mappedStatusIds[0]] = page.totalCount;
          }

          return {
            ...b,
            cards: mergedCards,
            ...(nextCounts ? { columnCardCounts: nextCounts } : {}),
          };
        });

        const loadedNow = skip + page.cards.length;
        this.maxExpandedStageLimit.update((prev) => Math.max(prev ?? 0, loadedNow));

        const latest = this.board();
        if (latest) {
          const anyRemaining = this.hasAnyCappedColumns(latest);
          this.boardCardsCapped.set(anyRemaining);
          if (!anyRemaining) {
            this.loadedFullBoardId.set(latest.id);
          }
          this.loadCoverThumbnails({ ...latest, cards: nextCardsSnapshot });
        }

        this.loadingMoreColumnIds.update((set) => {
          const next = new Set(set);
          next.delete(boardCol.id);
          return next;
        });
      },
      error: (err) => {
        this.loadingMoreColumnIds.update((set) => {
          const next = new Set(set);
          next.delete(boardCol.id);
          return next;
        });
        this.snackBar.open(apiErrorMessage(err, 'Unable to load more cards.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected toggleMobileFilters(): void {
    this.mobileFiltersOpen.update((open) => !open);
  }

  protected resetAllFiltersAndGrouping(): void {
    this.clearFilters();
    this.hasExplicitGroupParam = true;
    this.groupBy.set('none');
  }

  protected toggleWorkTypeFilter(typeId: string): void {
    this.filterWorkTypeId.update((prev) => (prev === typeId ? null : typeId));
  }

  protected toggleMemberFilter(userId: string): void {
    this.filterAssigneeId.update((prev) => (prev === userId ? null : userId));
  }

  protected boardColumnStatusTitles(col: ProjectBoardColumnDto): string {
    const lookup = this.statusColumnLookup();
    return col.mappedStatusIds
      .map((id) => lookup.get(id)?.title)
      .filter((t): t is string => Boolean(t))
      .join(' · ');
  }

  protected getUnderlyingStatusColumn(boardCol: ProjectBoardColumnDto): BoardColumnDto | null {
    if (boardCol.mappedStatusIds.length !== 1) {
      return null;
    }
    return this.statusColumnLookup().get(boardCol.mappedStatusIds[0]) ?? null;
  }

  protected isSingleStatusDefaultColumn(boardCol: ProjectBoardColumnDto): boolean {
    return (
      this.activeSubBoard()?.isDefault === true &&
      boardCol.mappedStatusIds.length === 1 &&
      Boolean(this.getUnderlyingStatusColumn(boardCol))
    );
  }

  private cardMatchesSwimlaneRow(
    card: CardSummaryDto,
    mode: GroupByMode,
    row: SwimlaneRowView,
  ): boolean {
    if (mode === 'none') {
      return true;
    }
    if (mode === 'custom') {
      return card.swimlaneId === row.swimlaneId;
    }
    if (mode === 'epic') {
      return row.dynamicValue ? card.parentCardId === row.dynamicValue : !card.parentCardId;
    }
    if (mode === 'workType') {
      return card.workItemTypeId === row.dynamicValue;
    }
    if (mode === 'priority') {
      return card.priority === row.dynamicValue;
    }
    if (mode === 'assignee') {
      return row.dynamicValue
        ? card.assignees.some((a) => a.userId === row.dynamicValue)
        : card.assignees.length === 0;
    }
    if (mode === 'label') {
      return row.dynamicValue
        ? card.labelIds.includes(String(row.dynamicValue))
        : card.labelIds.length === 0;
    }
    if (mode === 'flagged') {
      return row.dynamicValue === 'flagged' ? Boolean(card.isFlagged) : !card.isFlagged;
    }
    return true;
  }

  private readonly cardsByColumnAndLane = computed<ReadonlyMap<string, readonly CardSummaryDto[]>>(
    () => {
      const buckets = new Map<string, CardSummaryDto[]>();
      const cols = this.visibleBoardColumns();
      const rows = this.swimlaneRows();
      const mode = this.groupBy();
      const sortField = this.boardSortField();
      const sortDir = this.boardSortDirection();
      const filtered = this.filteredCards().filter(
        (card) => !this.isCardHiddenByDoneRetention(card),
      );

      for (const col of cols) {
        const mappedSet = new Set(col.mappedStatusIds);
        const colCards = filtered
          .filter((card) => mappedSet.has(card.columnId))
          .sort((a, b) => compareCardsByBoardSort(a, b, sortField, sortDir));
        buckets.set(`${col.id}::`, colCards);

        if (mode !== 'none' && rows.length > 0) {
          for (const row of rows) {
            buckets.set(
              `${col.id}::${row.id}`,
              colCards.filter((card) => this.cardMatchesSwimlaneRow(card, mode, row)),
            );
          }
        }
      }

      return buckets;
    },
  );

  protected getBoardColumnCards(
    boardCol: ProjectBoardColumnDto,
    row?: SwimlaneRowView,
  ): readonly CardSummaryDto[] {
    const key = row ? `${boardCol.id}::${row.id}` : `${boardCol.id}::`;
    return this.cardsByColumnAndLane().get(key) ?? [];
  }

  private markLocalMutation(): void {
    this.lastLocalMutationAt = Date.now();
  }

  protected boardColumnActiveCount(boardCol: ProjectBoardColumnDto): number {
    const current = this.board();
    const scopeIds = this.activeSubBoard()?.filteredWorkItemTypeIds ?? [];
    if (
      current &&
      scopeIds.length === 0 &&
      current.columnCardCounts &&
      !(
        this.doneRetentionDays() > 0 &&
        (this.showExpiredDoneCards() || this.loadedFullBoardId() === current.id)
      )
    ) {
      let sum = 0;
      for (const sid of boardCol.mappedStatusIds) {
        sum += current.columnCardCounts[sid] ?? 0;
      }
      return sum;
    }

    const mappedSet = new Set(boardCol.mappedStatusIds);
    const scopeSet = scopeIds.length > 0 ? new Set(scopeIds) : null;

    return (current?.cards ?? []).filter(
      (c) =>
        !c.isArchived &&
        !this.isCardHiddenByDoneRetention(c) &&
        mappedSet.has(c.columnId) &&
        (!scopeSet || (c.workItemTypeId && scopeSet.has(c.workItemTypeId))),
    ).length;
  }

  protected isBoardColumnOverWip(col: ProjectBoardColumnDto): boolean {
    return col.wipLimit !== null && this.boardColumnActiveCount(col) > col.wipLimit;
  }

  protected isCardOverdue(card: CardSummaryDto, mappedCol?: ProjectBoardColumnDto): boolean {
    if (!card.dueDate) {
      return false;
    }
    const statusCol = this.statusColumnLookup().get(card.columnId);
    if (statusCol?.stage === ColumnStages.Done) {
      return false;
    }
    void mappedCol;
    return isIsoDateOverdue(card.dueDate);
  }

  protected cardHasColumnAge(card: CardSummaryDto): boolean {
    return hasColumnAge(card);
  }

  protected cardColumnAgeShort(card: CardSummaryDto): string {
    return formatColumnAgeShort(card);
  }

  protected cardColumnAgeTooltip(card: CardSummaryDto, mappedCol?: ProjectBoardColumnDto): string {
    const statusCol = this.statusColumnLookup().get(card.columnId);
    return formatColumnAgeTooltip(card, statusCol?.title ?? mappedCol?.title ?? null);
  }

  protected cardColumnAgeSeverity(card: CardSummaryDto): ColumnAgeSeverity {
    const statusCol = this.statusColumnLookup().get(card.columnId);
    return getColumnAgeSeverity(card, statusCol?.stage);
  }

  protected cardIsInDoneStage(card: CardSummaryDto): boolean {
    return this.statusColumnLookup().get(card.columnId)?.stage === ColumnStages.Done;
  }

  protected cardRecurrenceBadgeLabel(card: CardSummaryDto): string {
    const freq = card.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
    if (freq === CardRecurrenceFrequencies.None) {
      return '';
    }
    const cadence = formatRecurrenceCadence(
      freq,
      card.recurrenceIntervalDays,
      card.recurrenceIntervalUnit,
      card.recurrenceIntervalValue,
      card.recurrenceDaysOfWeek,
      card.recurrenceDayOfMonth,
      card.recurrenceMonthlyPattern,
      card.recurrenceMonthlyOrdinal,
      card.recurrenceMonthlyDayType,
    );
    if (!this.cardIsInDoneStage(card)) {
      return cadence;
    }
    const countdown = formatRequeueCountdown(card.nextRequeueAt);
    if (countdown) {
      return `${cadence} · ${countdown}`;
    }
    return card.lastRequeuedAt ? `${cadence} · Requeued` : cadence;
  }

  protected cardRecurrenceTooltip(card: CardSummaryDto): string {
    const cadence = formatRecurrenceCadence(
      card.recurrenceFrequency ?? CardRecurrenceFrequencies.None,
      card.recurrenceIntervalDays,
      card.recurrenceIntervalUnit,
      card.recurrenceIntervalValue,
      card.recurrenceDaysOfWeek,
      card.recurrenceDayOfMonth,
      card.recurrenceMonthlyPattern,
      card.recurrenceMonthlyOrdinal,
      card.recurrenceMonthlyDayType,
    );
    if (!cadence) {
      return '';
    }
    const modeText = card.recurrenceRequeueImmediately
      ? card.recurrenceMode === CardRecurrenceModes.FixedSchedule
        ? 'Fixed schedule · Creates next card on Done'
        : 'After completion · Creates next card on Done'
      : card.recurrenceMode === CardRecurrenceModes.FixedSchedule
        ? 'Fixed calendar schedule'
        : 'Requeues after Done';
    const countdown = formatRequeueCountdown(card.nextRequeueAt);
    if (countdown) {
      return `${cadence} (${modeText}) · Next requeue ${countdown}`;
    }
    if (this.cardIsInDoneStage(card) && card.lastRequeuedAt) {
      return `${cadence} (${modeText}) · Already requeued as a new card`;
    }
    return `${cadence} (${modeText})`;
  }

  protected resolveTargetStatusForCard(
    card: CardSummaryDto,
    targetBoardCol: ProjectBoardColumnDto,
  ): { statusId: string | null; disallowedReason?: string } {
    if (targetBoardCol.mappedStatusIds.length === 0) {
      return {
        statusId: null,
        disallowedReason: `Column "${targetBoardCol.title}" has no mapped statuses.`,
      };
    }

    const wit = card.workItemTypeId ? this.workItemTypeLookup().get(card.workItemTypeId) : null;
    if (!wit || wit.allowedStatusIds.length === 0) {
      return { statusId: targetBoardCol.mappedStatusIds[0] };
    }

    const allowedSet = new Set(wit.allowedStatusIds);
    const match = targetBoardCol.mappedStatusIds.find((sid) => allowedSet.has(sid));
    if (match) {
      return { statusId: match };
    }

    return {
      statusId: null,
      disallowedReason: `${wit.name} items cannot move to "${targetBoardCol.title}" under project workflow rules.`,
    };
  }

  protected isColumnWorkflowDisallowedForDrag(col: ProjectBoardColumnDto): boolean {
    const dragging = this.draggingCard();
    if (!dragging) {
      return false;
    }
    return this.resolveTargetStatusForCard(dragging, col).statusId === null;
  }

  protected canCreateInBoardColumn(col: ProjectBoardColumnDto): boolean {
    if (!this.canEdit()) {
      return false;
    }
    const lookup = this.statusColumnLookup();
    return col.mappedStatusIds.some((sid) => {
      const statusCol = lookup.get(sid);
      return statusCol && !statusCol.isArchived && statusCol.stage !== ColumnStages.Done;
    });
  }

  private firstCreatableBoardColumn(): ProjectBoardColumnDto | null {
    return this.visibleBoardColumns().find((c) => this.canCreateInBoardColumn(c)) ?? null;
  }

  protected openShareDialog(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    const ref = this.dialog.open(BoardShareDialogComponent, {
      width: '580px',
      maxWidth: '95vw',
      data: { board: current },
    });

    ref.afterClosed().subscribe((result) => {
      if (result === 'left') {
        void this.router.navigate(['/boards']);
      } else if (result) {
        this.loadBoard(current.id, this.loadedCardKey, true);
      }
    });
  }

  protected openLinkedCard(cardKey: string): void {
    this.focusedCardId.set(null);
    const current = this.board();
    if (current) {
      void this.router.navigate(['/boards', current.id, 'cards', cardKey], {
        queryParamsHandling: 'preserve',
      });
    }
  }

  protected setGroupBy(mode: GroupByMode): void {
    this.hasExplicitGroupParam = true;
    this.groupBy.set(mode);
    const current = this.board();
    this.hydrateCollapsedSwimlaneRows(current?.id ?? this.loadedBoardId, mode, current);
  }

  protected isSwimlaneRowCollapsed(row: SwimlaneRowView): boolean {
    if (this.collapsedSwimlaneRowIds().has(row.id)) {
      return true;
    }
    return (
      this.swimlaneRowCardCount(row) === 0 &&
      !this.manuallyExpandedEmptySwimlaneRowIds().has(row.id)
    );
  }

  protected toggleSwimlaneRow(row: SwimlaneRowView): void {
    const boardId = this.board()?.id ?? this.loadedBoardId;
    const mode = this.groupBy();
    const wasCollapsed = this.isSwimlaneRowCollapsed(row);
    const isEmpty = this.swimlaneRowCardCount(row) === 0;

    if (wasCollapsed) {
      if (this.collapsedSwimlaneRowIds().has(row.id)) {
        this.collapsedSwimlaneRowIds.update((prev) => {
          const next = new Set(prev);
          next.delete(row.id);
          this.writeStoredCollapsedLaneIds(boardId, mode, next);
          return next;
        });
      }
      if (isEmpty) {
        this.manuallyExpandedEmptySwimlaneRowIds.update((prev) => {
          const next = new Set(prev);
          next.add(row.id);
          return next;
        });
      }
    } else {
      if (this.manuallyExpandedEmptySwimlaneRowIds().has(row.id)) {
        this.manuallyExpandedEmptySwimlaneRowIds.update((prev) => {
          const next = new Set(prev);
          next.delete(row.id);
          return next;
        });
      }
      if (!isEmpty) {
        this.collapsedSwimlaneRowIds.update((prev) => {
          const next = new Set(prev);
          next.add(row.id);
          this.writeStoredCollapsedLaneIds(boardId, mode, next);
          return next;
        });
      }
    }
  }

  protected onSwimlanePanelOpened(row: SwimlaneRowView): void {
    if (this.isSwimlaneRowCollapsed(row)) {
      this.toggleSwimlaneRow(row);
    }
  }

  protected onSwimlanePanelClosed(row: SwimlaneRowView): void {
    if (!this.isSwimlaneRowCollapsed(row)) {
      this.toggleSwimlaneRow(row);
    }
  }

  protected toggleAllSwimlaneRows(): void {
    const rows = this.swimlaneRows();
    const boardId = this.board()?.id ?? this.loadedBoardId;
    const mode = this.groupBy();
    if (rows.length === 0) {
      return;
    }
    if (this.allSwimlaneRowsCollapsed()) {
      const emptyIds = new Set(
        rows.filter((r) => this.swimlaneRowCardCount(r) === 0).map((r) => r.id),
      );
      this.collapsedSwimlaneRowIds.set(new Set());
      this.writeStoredCollapsedLaneIds(boardId, mode, new Set());
      this.manuallyExpandedEmptySwimlaneRowIds.set(emptyIds);
    } else {
      const allIds = new Set<string>(rows.map((r) => r.id));
      this.manuallyExpandedEmptySwimlaneRowIds.set(new Set());
      this.collapsedSwimlaneRowIds.set(allIds);
      this.writeStoredCollapsedLaneIds(boardId, mode, allIds);
    }
  }

  protected swimlaneRowCardCount(row: SwimlaneRowView): number {
    return this.swimlaneRowCounts().get(row.id) ?? 0;
  }

  protected selectBoardSort(field: BoardCardSortField): void {
    if (field === this.boardSortField()) {
      if (field === 'manual') {
        return;
      }
      const nextDir: BoardCardSortDirection = this.boardSortDirection() === 'asc' ? 'desc' : 'asc';
      this.boardSortDirection.set(nextDir);
    } else {
      this.boardSortField.set(field);
      this.boardSortDirection.set(defaultBoardSortDirection(field));
    }
    this.hasExplicitBoardSortParam = false;
    const current = this.board();
    const boardId = current?.id ?? this.loadedBoardId;
    if (boardId) {
      this.persistCurrentBoardSort(boardId);
    }
    if (current && this.boardCardsCapped()) {
      this.maxExpandedStageLimit.set(null);
      this.loadBoard(current.id, this.loadedCardKey, true);
    }
  }

  protected toggleBoardSortDirection(): void {
    const field = this.boardSortField();
    if (field === 'manual') {
      return;
    }
    this.selectBoardSort(field);
  }

  protected applyBoardSortAsManualOrder(): void {
    const current = this.board();
    const field = this.boardSortField();
    if (!current || !this.canEdit() || field === 'manual' || this.applyingBoardSort()) {
      return;
    }
    const direction = this.boardSortDirection();
    const opt = getBoardSortOption(field);
    const dirLabel = boardSortDirectionLabel(field, direction);
    const subBoard = this.activeSubBoard();
    const columnIds =
      subBoard && !subBoard.isDefault
        ? Array.from(new Set(subBoard.columns.flatMap((c) => c.mappedStatusIds)))
        : null;

    const ref = this.dialog.open(ConfirmDialogComponent, {
      width: '440px',
      data: {
        title: 'Apply as manual order?',
        message: `Save the "${opt.label} (${dirLabel})" sequence as the new manual drag-and-drop card order${columnIds ? ` for ${subBoard?.name}` : ''}? You can drag cards individually afterward.`,
        confirmText: 'Apply Order',
        isDestructive: false,
      },
    });

    ref.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }
      this.applyingBoardSort.set(true);
      this.cardService
        .applyBoardSortOrder(current.id, {
          sortField: field,
          sortDirection: direction,
          columnIds,
        })
        .subscribe({
          next: (res) => {
            this.applyingBoardSort.set(false);
            this.hasExplicitBoardSortParam = false;
            this.boardSortField.set('manual');
            this.boardSortDirection.set('asc');
            this.persistCurrentBoardSort(current.id);
            this.maxExpandedStageLimit.set(null);
            this.loadBoard(current.id, this.loadedCardKey, true);
            this.snackBar.open(
              `Applied ${opt.label} order to ${res.updatedCardCount} card(s).`,
              'Close',
              { duration: 3500 },
            );
          },
          error: (err) => {
            this.applyingBoardSort.set(false);
            this.snackBar.open(apiErrorMessage(err, 'Unable to apply sort order.'), 'Close', {
              duration: 4000,
            });
          },
        });
    });
  }

  private persistCurrentBoardSort(boardId: string): void {
    const field = this.boardSortField();
    const direction = this.boardSortDirection();
    const boardDefault = resolveBoardDefaultSort(
      this.board()?.id === boardId ? this.board() : null,
    );
    if (field === boardDefault.field && direction === boardDefault.direction) {
      writeStoredBoardSort(boardId, null);
      this.hasStoredBoardSort = false;
      return;
    }
    writeStoredBoardSort(boardId, { field, direction });
    this.hasStoredBoardSort = true;
  }

  protected setDensity(density: CardDensity): void {
    this.hasExplicitDensityParam = true;
    this.density.set(density);
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority];
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_COLORS[priority];
  }

  protected priorityIcon(priority: CardPriority): string {
    return PRIORITY_ICONS[priority];
  }

  protected cardBlockedTooltip(card: CardSummaryDto): string {
    if (card.activeBlockerCount === 1) {
      return 'Blocked by 1 open dependency';
    }
    if (card.activeBlockerCount > 1) {
      return `Blocked by ${card.activeBlockerCount} open dependencies`;
    }
    return 'Blocked by an open dependency';
  }

  protected cardDueDateTooltip(card: CardSummaryDto, col?: ProjectBoardColumnDto): string {
    if (!card.dueDate) {
      return '';
    }
    const formatted = new Intl.DateTimeFormat('en-US', {
      month: 'short',
      day: 'numeric',
      year: 'numeric',
    }).format(fromIsoDateString(card.dueDate) ?? new Date(card.dueDate));
    if (this.isCardOverdue(card, col)) {
      return `Due ${formatted} (Overdue)`;
    }
    if (!this.cardIsInDoneStage(card) && isIsoDateToday(card.dueDate)) {
      return `Due ${formatted} (Due today)`;
    }
    return `Due ${formatted}`;
  }

  protected cardChecklistTooltip(card: CardSummaryDto): string {
    const noun = card.checklistItemCount === 1 ? 'item' : 'items';
    return `Checklist: ${card.completedChecklistItemCount} of ${card.checklistItemCount} ${noun} completed`;
  }

  protected cardCommentsTooltip(card: CardSummaryDto): string {
    return card.commentCount === 1 ? '1 comment' : `${card.commentCount} comments`;
  }

  protected cardStoryPointsTooltip(card: CardSummaryDto): string {
    if (card.storyPoints === null) {
      return '';
    }
    return card.storyPoints === 1 ? '1 story point' : `${card.storyPoints} story points`;
  }

  protected cardTrackedTimeTooltip(card: CardSummaryDto): string {
    return `Time tracked: ${this.formatDuration(card.totalTrackedSeconds)}`;
  }

  protected cardPriorityTooltip(priority: CardPriority): string {
    return `Priority: ${this.priorityLabel(priority)}`;
  }

  protected cardAssigneeTooltip(username: string): string {
    return `Assigned to ${username}`;
  }

  protected cardLabels(card: CardSummaryDto): BoardLabelDto[] {
    const current = this.board();
    if (!current || card.labelIds.length === 0) {
      return [];
    }
    const idSet = new Set(card.labelIds);
    return current.labels.filter((l) => idSet.has(l.id));
  }

  protected openBoardSettings(): void {
    const current = this.board();
    if (!current || !this.isOwner()) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(BoardDialogComponent, {
      width: '600px',
      maxWidth: '95vw',
      data: { board: current, folders: [] },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        const prevDefault = resolveBoardDefaultSort(current);
        const nextDefault = resolveBoardDefaultSort(updated);
        if (
          prevDefault.field !== nextDefault.field ||
          prevDefault.direction !== nextDefault.direction
        ) {
          writeStoredBoardSort(current.id, null);
          this.hasExplicitBoardSortParam = false;
          this.hasStoredBoardSort = false;
          this.boardSortField.set(nextDefault.field);
          this.boardSortDirection.set(nextDefault.direction);
        }
        this.loadedFullBoardId.set(null);
        this.maxExpandedStageLimit.set(null);
        this.boardCardsCapped.set(false);
        this.loadBoard(current.id);
      }
    });
  }

  protected openCreateColumn(): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ColumnDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: { boardId: current.id },
    });

    ref.afterClosed().subscribe((created) => {
      if (created) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openEditBoardColumn(boardCol: ProjectBoardColumnDto): void {
    const statusCol = this.getUnderlyingStatusColumn(boardCol);
    if (this.isSingleStatusDefaultColumn(boardCol) && statusCol) {
      this.openEditColumn(statusCol);
    } else {
      this.openConfigureSubBoard();
    }
  }

  protected openEditColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ColumnDialogComponent, {
      width: '440px',
      maxWidth: '95vw',
      data: { boardId: current.id, column },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        const prevDefault = resolveBoardDefaultSort(current);
        const nextDefault = resolveBoardDefaultSort(updated);
        if (
          prevDefault.field !== nextDefault.field ||
          prevDefault.direction !== nextDefault.direction
        ) {
          writeStoredBoardSort(current.id, null);
          this.hasExplicitBoardSortParam = false;
          this.hasStoredBoardSort = false;
          this.boardSortField.set(nextDefault.field);
          this.boardSortDirection.set(nextDefault.direction);
        }
        this.loadedFullBoardId.set(null);
        this.maxExpandedStageLimit.set(null);
        this.boardCardsCapped.set(false);
        this.loadBoard(current.id);
      }
    });
  }

  protected toggleColumnCollapse(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.boardService
      .updateColumn(current.id, column.id, {
        title: column.title,
        stage: column.stage,
        color: column.color,
        icon: column.icon,
        wipLimit: column.wipLimit,
        enforceWipLimit: column.enforceWipLimit,
        isCollapsed: !column.isCollapsed,
      })
      .subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to update column.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected shiftColumn(column: BoardColumnDto, direction: -1 | 1): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }
    const cols = this.orderedColumns();
    const index = cols.findIndex((c) => c.id === column.id);
    const targetIndex = index + direction;
    if (index < 0 || targetIndex < 0 || targetIndex >= cols.length) {
      return;
    }

    const remaining = cols.filter((c) => c.id !== column.id);
    const beforeId = targetIndex > 0 ? (remaining[targetIndex - 1]?.id ?? null) : null;
    const afterId = targetIndex < remaining.length ? (remaining[targetIndex]?.id ?? null) : null;

    this.boardService
      .moveColumn(current.id, column.id, { beforeColumnId: beforeId, afterColumnId: afterId })
      .subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move column.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected archiveColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.boardService.archiveColumn(current.id, column.id).subscribe({
      next: () => {
        this.loadBoard(current.id);
        const ref = this.snackBar.open(`Archived column "${column.title}"`, 'Undo', {
          duration: 5000,
        });
        ref.onAction().subscribe(() => {
          this.boardService
            .restoreColumn(current.id, column.id)
            .subscribe(() => this.loadBoard(current.id));
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive column.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected deleteColumn(column: BoardColumnDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete "${column.title}"?`,
        message: 'Permanently delete this status column? All cards inside must be moved first.',
        confirmText: 'Delete Column',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteColumnPermanently(current.id, column.id).subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete column.'), 'Close', {
            duration: 4000,
          }),
      });
    });
  }

  protected openCreateSwimlane(): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(SwimlaneDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: { boardId: current.id },
    });

    ref.afterClosed().subscribe((created) => {
      if (created) {
        this.groupBy.set('custom');
        this.loadBoard(current.id);
      }
    });
  }

  protected openEditSwimlane(lane: BoardSwimlaneDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(SwimlaneDialogComponent, {
      width: '420px',
      maxWidth: '95vw',
      data: { boardId: current.id, swimlane: lane },
    });

    ref.afterClosed().subscribe((updated) => {
      if (updated) {
        const prevDefault = resolveBoardDefaultSort(current);
        const nextDefault = resolveBoardDefaultSort(updated);
        if (
          prevDefault.field !== nextDefault.field ||
          prevDefault.direction !== nextDefault.direction
        ) {
          writeStoredBoardSort(current.id, null);
          this.hasExplicitBoardSortParam = false;
          this.hasStoredBoardSort = false;
          this.boardSortField.set(nextDefault.field);
          this.boardSortDirection.set(nextDefault.direction);
        }
        this.loadedFullBoardId.set(null);
        this.maxExpandedStageLimit.set(null);
        this.boardCardsCapped.set(false);
        this.loadBoard(current.id);
      }
    });
  }

  protected deleteSwimlane(lane: BoardSwimlaneDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete Swimlane "${lane.title}"?`,
        message: 'Cards in this swimlane will move to General.',
        confirmText: 'Delete Swimlane',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.boardService.deleteSwimlanePermanently(current.id, lane.id).subscribe({
        next: () => this.loadBoard(current.id),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete swimlane.'), 'Close', {
            duration: 3500,
          }),
      });
    });
  }

  protected openLabelManager(): void {
    const current = this.board();
    if (!current) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(LabelManagerDialogComponent, {
      width: '460px',
      maxWidth: '95vw',
      data: { boardId: current.id, labels: current.labels, canEdit: this.canEdit() },
    });

    ref.afterClosed().subscribe(() => {
      this.loadBoard(current.id);
    });
  }

  protected openCustomFieldManager(): void {
    const current = this.board();
    if (!current) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(CustomFieldManagerDialogComponent, {
      width: '560px',
      maxWidth: '95vw',
      data: {
        boardId: current.id,
        customFields: current.customFields,
        canEdit: this.isOwner(),
      },
    });

    ref.afterClosed().subscribe((changed) => {
      if (changed) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openAutomations(): void {
    const current = this.board();
    if (!current) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(BoardAutomationDialogComponent, {
      width: '760px',
      maxWidth: '95vw',
      autoFocus: 'dialog',
      data: {
        board: current,
        isOwner: this.isOwner(),
        canEdit: this.canEdit(),
      },
    });

    ref.afterClosed().subscribe((result?: BoardAutomationDialogResult) => {
      if (result?.mutated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected openPortability(): void {
    const current = this.board();
    if (!current) {
      return;
    }
    this.mobileSidebarOpen.set(false);

    const ref = this.dialog.open(BoardPortabilityDialogComponent, {
      width: '720px',
      maxWidth: '95vw',
      data: {
        board: current,
        canEdit: this.canEdit(),
      },
    });

    ref.afterClosed().subscribe((result?: BoardPortabilityDialogResult) => {
      if (result?.mutated) {
        this.loadBoard(current.id);
      }
    });
  }

  protected saveAsTemplate(): void {
    const current = this.board();
    if (!current) {
      return;
    }

    this.templateService
      .saveBoardAsTemplate(current.id, {
        name: `${current.title} Template`,
        description: current.description,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tpl) => {
          this.snackBar.open(`Saved "${tpl.name}" to your board templates.`, 'Close', {
            duration: 3000,
          });
        },
        error: (err) => {
          this.snackBar.open(apiErrorMessage(err, 'Unable to save board as template.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected openShortcutsHelp(): void {
    this.dialog.open(ShortcutsHelpDialogComponent, {
      width: '500px',
      maxWidth: '95vw',
    });
  }

  protected clearFilters(): void {
    this.searchQuery.set('');
    this.filterPriority.set(null);
    this.filterLabelId.set(null);
    this.filterAssigneeId.set(null);
    this.filterWorkTypeId.set(null);
    this.filterParentCardId.set(null);
    this.filterDueState.set('all');
    this.filterGroup.set(createEmptyFilterGroup('and'));
  }

  protected clearBuilderFilters(): void {
    this.filterGroup.set(createEmptyFilterGroup('and'));
    this.filterPriority.set(null);
    this.filterLabelId.set(null);
    this.filterParentCardId.set(null);
  }

  protected removeActiveFilterChip(chip: {
    readonly id: string;
    readonly kind: 'builder' | 'priority' | 'label' | 'epic';
  }): void {
    if (chip.kind === 'priority') {
      this.filterPriority.set(null);
      return;
    }
    if (chip.kind === 'label') {
      this.filterLabelId.set(null);
      return;
    }
    if (chip.kind === 'epic') {
      this.filterParentCardId.set(null);
      return;
    }
    this.filterGroup.update((root) => ({
      ...root,
      conditions: root.conditions.filter((cond) => cond.id !== chip.id),
    }));
  }

  protected onListVisibleColumnsChange(columns: readonly string[] | null): void {
    this.listVisibleColumns.set(columns);
    const boardId = this.board()?.id ?? this.loadedBoardId;
    if (boardId) {
      writeStoredListColumns(boardId, columns);
    }
  }

  protected applySavedView(view: SavedBoardViewDto, skipReload = false): void {
    const features = this.features();
    if (this.isViewModeAllowed(view.viewMode, features)) {
      this.viewMode.set(view.viewMode);
    } else {
      this.viewMode.set('board');
    }
    try {
      const preset = JSON.parse(view.filterJson) as BoardFilterPreset;
      this.searchQuery.set(preset.searchQuery ?? '');
      this.filterPriority.set(preset.priority ?? null);
      this.filterLabelId.set(preset.labelId ?? null);
      this.filterAssigneeId.set(preset.assigneeId ?? null);
      this.filterWorkTypeId.set(preset.workTypeId ?? null);
      this.filterParentCardId.set(preset.parentCardId ?? null);
      this.filterDueState.set(preset.dueState ?? 'all');
      this.filterGroup.set(normalizeSavedFilterGroup(preset.filterGroup));
      if (typeof preset.calendarShowCompleted === 'boolean') {
        this.calendarShowCompleted.set(preset.calendarShowCompleted);
      }
      if (Array.isArray(preset.listColumns)) {
        const nextCols = preset.listColumns.filter(
          (col): col is string => typeof col === 'string' && col.length > 0,
        );
        this.onListVisibleColumnsChange(nextCols.length > 0 ? nextCols : null);
      }
      if (preset.groupBy) {
        this.hasExplicitGroupParam = true;
        this.groupBy.set(preset.groupBy);
        this.hydrateCollapsedSwimlaneRows(
          this.board()?.id ?? this.loadedBoardId,
          preset.groupBy,
          this.board(),
        );
      }
      if (preset.boardSortField) {
        const field = normalizeBoardSortField(preset.boardSortField);
        const direction = normalizeBoardSortDirection(field, preset.boardSortDirection);
        this.hasExplicitBoardSortParam = false;
        this.boardSortField.set(field);
        this.boardSortDirection.set(direction);
        const bId = this.board()?.id ?? this.loadedBoardId;
        if (bId) {
          this.persistCurrentBoardSort(bId);
          if (!skipReload && this.boardCardsCapped() && this.board()) {
            this.maxExpandedStageLimit.set(null);
            this.loadBoard(this.board()!.id, this.loadedCardKey, true);
          }
        }
      }
    } catch {
      this.clearFilters();
    }
  }

  protected onNewSavedViewSharedChange(checked: boolean): void {
    this.newSavedViewShared.set(checked);
    if (!checked) {
      this.newSavedViewDefault.set(false);
    }
  }

  protected onNewSavedViewDefaultChange(checked: boolean): void {
    this.newSavedViewDefault.set(checked);
    if (checked) {
      this.newSavedViewShared.set(true);
    }
  }

  protected toggleDefaultSavedView(view: SavedBoardViewDto): void {
    const current = this.board();
    if (!current || !this.canEdit() || !view.isShared || this.savedViewBusy()) {
      return;
    }

    const nextDefault = !view.isDefault;
    this.savedViewBusy.set(true);
    this.savedViewService
      .updateView(current.id, view.id, {
        name: view.name,
        viewMode: view.viewMode,
        filterJson: view.filterJson,
        isShared: true,
        isDefault: nextDefault,
      })
      .subscribe({
        next: () => {
          this.savedViewBusy.set(false);
          this.loadBoard(current.id, this.loadedCardKey, true);
          this.snackBar.open(
            nextDefault
              ? `Set "${view.name}" as default view for everyone`
              : `Removed "${view.name}" as default view`,
            'Close',
            { duration: 2500 },
          );
        },
        error: (err) => {
          this.savedViewBusy.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to update default view.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected saveCurrentView(): void {
    const current = this.board();
    const name = this.newSavedViewName().trim();
    if (!current || !name || this.savedViewBusy()) {
      return;
    }

    const prunedGroup = pruneFilterGroup(this.filterGroup());
    const customListCols = this.listVisibleColumns();
    const preset: BoardFilterPreset = {
      searchQuery: this.searchQuery().trim() || undefined,
      priority: this.filterPriority(),
      labelId: this.filterLabelId(),
      assigneeId: this.filterAssigneeId(),
      workTypeId: this.filterWorkTypeId(),
      parentCardId: this.filterParentCardId(),
      dueState: this.filterDueState(),
      groupBy: this.groupBy(),
      boardSortField: this.boardSortField(),
      boardSortDirection: this.boardSortDirection(),
      filterGroup: prunedGroup.conditions.length > 0 ? prunedGroup : null,
      listColumns: customListCols && customListCols.length > 0 ? [...customListCols] : null,
      calendarShowCompleted:
        this.viewMode() === 'calendar' ? this.calendarShowCompleted() : undefined,
    };

    this.savedViewBusy.set(true);
    this.savedViewService
      .createView(current.id, {
        name,
        viewMode: this.viewMode(),
        filterJson: JSON.stringify(preset),
        isShared: this.canEdit() && (this.newSavedViewShared() || this.newSavedViewDefault()),
        isDefault: this.canEdit() && this.newSavedViewDefault(),
      })
      .subscribe({
        next: () => {
          this.savedViewBusy.set(false);
          this.newSavedViewName.set('');
          this.newSavedViewShared.set(false);
          this.newSavedViewDefault.set(false);
          this.showSaveViewComposer.set(false);
          this.loadBoard(current.id, this.loadedCardKey, true);
          this.snackBar.open(`Saved view "${name}"`, 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.savedViewBusy.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to save view.'), 'Close', {
            duration: 3500,
          });
        },
      });
  }

  protected deleteSavedView(view: SavedBoardViewDto): void {
    const current = this.board();
    if (!current || this.savedViewBusy()) {
      return;
    }

    this.savedViewBusy.set(true);
    this.savedViewService.deleteView(current.id, view.id).subscribe({
      next: () => {
        this.savedViewBusy.set(false);
        this.loadBoard(current.id, this.loadedCardKey, true);
      },
      error: (err) => {
        this.savedViewBusy.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to delete saved view.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected toggleSelectionMode(): void {
    const next = !this.selectionMode();
    this.selectionMode.set(next);
    if (!next) {
      this.selectedCardIds.set(new Set());
    }
  }

  protected clearSelection(): void {
    this.selectedCardIds.set(new Set());
    this.selectionMode.set(false);
  }

  protected toggleCardSelection(cardId: string, shiftKey = false): void {
    if (shiftKey && !this.selectionMode()) {
      this.selectionMode.set(true);
    }
    this.selectedCardIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(cardId)) {
        next.delete(cardId);
      } else {
        next.add(cardId);
      }
      return next;
    });
  }

  protected setSelectedCards(ids: ReadonlySet<string>): void {
    this.selectedCardIds.set(new Set(ids));
  }

  protected onCardClick(event: MouseEvent, card: CardSummaryDto): void {
    if (event.shiftKey || this.selectionMode()) {
      event.preventDefault();
      event.stopPropagation();
      this.toggleCardSelection(card.id, event.shiftKey);
    }
  }

  protected canBulkMoveToColumn(columnId: string): boolean {
    const selectedIds = this.selectedCardIds();
    const current = this.board();
    if (!current || selectedIds.size === 0) {
      return true;
    }
    const typeLookup = this.workItemTypeLookup();
    for (const card of current.cards) {
      if (!selectedIds.has(card.id) || card.columnId === columnId) {
        continue;
      }
      const wit = card.workItemTypeId ? typeLookup.get(card.workItemTypeId) : null;
      if (wit && wit.allowedStatusIds.length > 0 && !wit.allowedStatusIds.includes(columnId)) {
        return false;
      }
    }
    return true;
  }

  protected runBulkMove(targetColumnId: string): void {
    const current = this.board();
    const cardIds = Array.from(this.selectedCardIds());
    if (!current || cardIds.length === 0) {
      return;
    }

    const targetCol = current.columns.find((c) => c.id === targetColumnId);
    const doneColIds = new Set(
      current.columns.filter((c) => c.stage === ColumnStages.Done).map((c) => c.id),
    );
    const hasNonDoneSelection = current.cards.some(
      (c) => this.selectedCardIds().has(c.id) && !doneColIds.has(c.columnId),
    );

    if (
      resolveBoardFeatures(current).promptForResolutionOnDone &&
      targetCol?.stage === ColumnStages.Done &&
      hasNonDoneSelection
    ) {
      const movingCount = current.cards.filter(
        (c) => this.selectedCardIds().has(c.id) && c.columnId !== targetColumnId,
      ).length;
      this.openCardResolutionDialog(current, targetCol.title, {
        bulkCount: Math.max(1, movingCount),
      }).subscribe((res) => {
        if (!res) {
          return;
        }
        this.executeBulkAction({
          cardIds,
          action: BulkCardActionTypes.MoveToColumn,
          targetColumnId,
          resolution: res.resolution,
          closingCommentMarkdown: res.closingCommentMarkdown,
        });
      });
      return;
    }

    this.executeBulkAction({
      cardIds,
      action: BulkCardActionTypes.MoveToColumn,
      targetColumnId,
    });
  }

  protected runBulkPriority(priority: CardPriority): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.SetPriority,
      priority,
    });
  }

  protected runBulkDueDate(dueDateIso: string | null): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.SetDueDate,
      dueDate: dueDateIso,
    });
  }

  protected runBulkDueDateOffset(daysFromToday: number): void {
    const target = new Date();
    target.setHours(12, 0, 0, 0);
    target.setDate(target.getDate() + daysFromToday);
    this.runBulkDueDate(toMiddayUtcIso(target));
  }

  protected openBulkDueDatePicker(picker: MatDatepicker<Date>): void {
    picker.open();
  }

  protected onBulkDueDatePicked(event: MatDatepickerInputEvent<Date>): void {
    const picked = event.value;
    if (!picked) {
      return;
    }
    event.target.value = null;
    this.runBulkDueDate(toMiddayUtcIso(picked));
  }

  protected runBulkAddLabel(labelId: string): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.AddLabel,
      labelId,
    });
  }

  protected runBulkAddAssignee(assigneeUserId: string): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.AddAssignee,
      assigneeUserId,
    });
  }

  protected openBulkEditDialog(): void {
    const current = this.board();
    const selectedIds = this.selectedCardIds();
    if (!current || !this.canEdit() || selectedIds.size === 0 || this.bulkBusy()) {
      return;
    }

    const selectedCards = current.cards.filter((c) => selectedIds.has(c.id) && !c.isArchived);
    if (selectedCards.length === 0) {
      return;
    }

    const ref = this.dialog.open<
      BulkEditDialogComponent,
      BulkEditDialogData,
      BulkEditDialogResult | undefined
    >(BulkEditDialogComponent, {
      width: '680px',
      maxWidth: '95vw',
      maxHeight: '90vh',
      data: {
        board: current,
        cards: selectedCards,
      },
    });

    ref.afterClosed().subscribe((result) => {
      if (result) {
        this.clearSelection();
        this.loadBoard(current.id, this.loadedCardKey, true);
        this.snackBar.open(`Updated ${result.affectedCount} card(s)`, 'Close', {
          duration: 2500,
        });
      }
    });
  }

  protected runBulkArchive(): void {
    this.executeBulkAction({
      cardIds: Array.from(this.selectedCardIds()),
      action: BulkCardActionTypes.Archive,
    });
  }

  protected runBulkDelete(): void {
    const count = this.selectedCardIds().size;
    if (count === 0 || !this.canEdit()) {
      return;
    }

    const ref = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${count} card(s)?`,
        message: 'Permanently delete the selected work items? This cannot be undone.',
        confirmText: 'Delete Cards',
        isDestructive: true,
      },
    });

    ref.afterClosed().subscribe((confirmed) => {
      if (confirmed) {
        this.executeBulkAction({
          cardIds: Array.from(this.selectedCardIds()),
          action: BulkCardActionTypes.Delete,
        });
      }
    });
  }

  protected onInlineCardUpdate(event: {
    card: CardSummaryDto;
    patch: { priority?: CardPriority; dueDate?: string | null; storyPoints?: number | null };
  }): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService
      .getCard(current.id, event.card.id)
      .pipe(
        switchMap((detail) =>
          this.cardService.updateCard(current.id, event.card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: event.patch.priority !== undefined ? event.patch.priority : detail.priority,
            startDate: detail.startDate,
            dueDate: event.patch.dueDate !== undefined ? event.patch.dueDate : detail.dueDate,
            storyPoints:
              event.patch.storyPoints !== undefined ? event.patch.storyPoints : detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: detail.assignees.map((a) => a.userId),
            ...this.preserveCardRecurrence(detail),
          }),
        ),
      )
      .subscribe({
        next: () => this.loadBoard(current.id, this.loadedCardKey, true),
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to update card.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected onTreeCreateItem(event: TreeCreateItemEvent): void {
    const current = this.board();
    if (!current || !this.canEdit() || this.treeCreateBusy()) {
      return;
    }

    this.treeCreateBusy.set(true);
    this.cardService
      .createCard(current.id, {
        columnId: event.columnId,
        title: event.title,
        ...(event.workItemTypeId ? { workItemTypeId: event.workItemTypeId } : {}),
        ...(event.parentCardId ? { parentCardId: event.parentCardId } : {}),
      })
      .subscribe({
        next: (created) => {
          this.treeCreateBusy.set(false);
          this.loadBoard(current.id, this.loadedCardKey, true);
          this.snackBar.open(`Created ${created.cardKey}`, 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.treeCreateBusy.set(false);
          this.snackBar.open(apiErrorMessage(err, 'Unable to create work item.'), 'Close', {
            duration: 4000,
          });
        },
      });
  }

  protected onTreeReparentCard(event: TreeReparentEvent): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }
    const prevParentId = event.card.parentCardId ?? null;
    if (prevParentId === event.parentCardId) {
      return;
    }

    const applyParentUpdate = (targetParentId: string | null) =>
      this.cardService.getCard(current.id, event.card.id).pipe(
        switchMap((detail) =>
          this.cardService.updateCard(current.id, event.card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: detail.priority,
            startDate: detail.startDate,
            dueDate: detail.dueDate,
            storyPoints: detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: detail.assignees.map((a) => a.userId),
            ...this.preserveCardRecurrence(detail),
            ...(targetParentId ? { parentCardId: targetParentId } : { clearParentCard: true }),
          }),
        ),
      );

    applyParentUpdate(event.parentCardId).subscribe({
      next: () => {
        this.loadBoard(current.id, this.loadedCardKey, true);
        const ref = this.snackBar.open(`Updated hierarchy for ${event.card.cardKey}`, 'Undo', {
          duration: 5000,
        });
        ref.onAction().subscribe(() => {
          applyParentUpdate(prevParentId).subscribe(() =>
            this.loadBoard(current.id, this.loadedCardKey, true),
          );
        });
      },
      error: (err) => {
        this.snackBar.open(apiErrorMessage(err, 'Unable to update hierarchy.'), 'Close', {
          duration: 4000,
        });
      },
    });
  }

  protected onTreeReorderCard(event: TreeReorderEvent): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const parentChanged = (event.card.parentCardId ?? null) !== event.parentCardId;
    const hasMovePos = event.beforeCardId !== null || event.afterCardId !== null;
    if (!parentChanged && !hasMovePos) {
      return;
    }

    const move$ = hasMovePos
      ? this.cardService.moveCard(current.id, event.card.id, {
          targetColumnId: event.card.columnId,
          targetSwimlaneId: event.card.swimlaneId,
          beforeCardId: event.beforeCardId,
          afterCardId: event.afterCardId,
        })
      : of(null);

    const chain$ = parentChanged
      ? this.cardService
          .bulkEditCards(current.id, {
            cardIds: [event.card.id],
            updateParentCard: true,
            parentCardId: event.parentCardId,
          })
          .pipe(switchMap(() => move$))
      : move$;

    chain$.subscribe({
      next: () => this.loadBoard(current.id, this.loadedCardKey, true),
      error: (err) => {
        this.snackBar.open(apiErrorMessage(err, 'Unable to reorder backlog item.'), 'Close', {
          duration: 3500,
        });
      },
    });
  }

  protected openCreateCardForDate(dueDateIso: string): void {
    this.openCreateCardDialog(null, undefined, dueDateIso);
  }

  protected onCalendarReschedule(event: {
    card: CardSummaryDto;
    startDate: string | null;
    dueDate: string | null;
  }): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService
      .getCard(current.id, event.card.id)
      .pipe(
        switchMap((detail) =>
          this.cardService.updateCard(current.id, event.card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: detail.priority,
            startDate: event.startDate,
            dueDate: event.dueDate,
            storyPoints: detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: detail.assignees.map((a) => a.userId),
            ...this.preserveCardRecurrence(detail),
          }),
        ),
      )
      .subscribe({
        next: () => {
          this.loadBoard(current.id, this.loadedCardKey, true);
          const msg =
            event.startDate === null && event.dueDate === null
              ? `Unscheduled ${event.card.cardKey}`
              : `Rescheduled ${event.card.cardKey}`;
          this.snackBar.open(msg, 'Close', { duration: 2500 });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to reschedule card.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  protected visibleFaceCustomFields(
    card: CardSummaryDto,
  ): readonly { name: string; value: string }[] {
    const fields = this.board()?.customFields ?? [];
    const badges: { name: string; value: string }[] = [];

    for (const field of fields) {
      if (!field.showOnCardFace) {
        continue;
      }
      const val = card.customFieldValues.find((v) => v.customFieldId === field.id);
      if (!val) {
        continue;
      }
      let display: string | null;
      switch (field.fieldType) {
        case CustomFieldTypes.Number:
          display = val.numberValue !== null ? String(val.numberValue) : null;
          break;
        case CustomFieldTypes.Date:
          display = val.dateValue ? val.dateValue.slice(0, 10) : null;
          break;
        case CustomFieldTypes.Checkbox:
          display = val.boolValue !== null ? (val.boolValue ? 'Yes' : 'No') : null;
          break;
        default:
          display = val.textValue ?? null;
          break;
      }
      if (display) {
        badges.push({ name: field.name, value: display });
      }
    }

    return badges;
  }

  protected formatDuration(seconds: number): string {
    return formatDurationSeconds(seconds);
  }

  private executeBulkAction(request: BulkCardActionRequest): void {
    const current = this.board();
    if (!current || !this.canEdit() || request.cardIds.length === 0 || this.bulkBusy()) {
      return;
    }

    this.bulkBusy.set(true);
    this.markLocalMutation();
    this.cardService.bulkAction(current.id, request).subscribe({
      next: (res) => {
        this.bulkBusy.set(false);
        this.clearSelection();
        this.loadBoard(current.id, this.loadedCardKey, true);
        this.snackBar.open(`Updated ${res.affectedCount} card(s)`, 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.bulkBusy.set(false);
        this.snackBar.open(apiErrorMessage(err, 'Unable to apply bulk action.'), 'Close', {
          duration: 4000,
        });
      },
    });
  }

  private handleBoardShortcut(event: KeyboardEvent): void {
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (this.activeCard() !== null || (this.dialog.openDialogs?.length ?? 0) > 0) {
      return;
    }

    const rawTarget = event.target;
    const target = rawTarget instanceof Element ? (rawTarget as HTMLElement) : null;
    if (
      target &&
      (target.tagName === 'INPUT' ||
        target.tagName === 'TEXTAREA' ||
        target.tagName === 'SELECT' ||
        (target as HTMLElement).isContentEditable)
    ) {
      return;
    }

    const f = this.features();
    if (event.key === '1') {
      this.selectViewMode('board');
    } else if (event.key === '2') {
      this.selectViewMode('list');
    } else if (event.key === '3' && f.calendarView) {
      this.selectViewMode('calendar');
    } else if (event.key === '4' && f.analyticsView) {
      this.selectViewMode('analytics');
    } else if (event.key === '5' && f.hierarchy) {
      this.selectViewMode('tree');
    } else if (event.key === '6' && f.timelineView) {
      this.selectViewMode('timeline');
    } else if (event.key === 'n' && this.canEdit()) {
      event.preventDefault();
      this.headerCreateCard();
    } else if (event.key === '/') {
      event.preventDefault();
      const input = document.querySelector(
        '[data-testid="card-filter-input"]',
      ) as HTMLInputElement | null;
      input?.focus();
    } else if (event.key === '?') {
      event.preventDefault();
      this.openShortcutsHelp();
    } else if (event.key === 'Escape') {
      if (this.focusedCardId()) {
        this.focusedCardId.set(null);
      } else if (this.selectionMode() || this.selectedCount() > 0) {
        this.clearSelection();
      } else if (this.showArchivePanel()) {
        this.showArchivePanel.set(false);
      }
    } else if (this.viewMode() === 'board') {
      this.handleBoardCardNavigationShortcut(event, target);
    }
  }

  private handleBoardCardNavigationShortcut(
    event: KeyboardEvent,
    target: HTMLElement | null,
  ): void {
    const key = event.key;
    const isMoveDown = key === 'j' || key === 'ArrowDown';
    const isMoveUp = key === 'k' || key === 'ArrowUp';
    const isMoveRight = key === 'l' || key === 'ArrowRight';
    const isMoveLeft = key === 'h' || key === 'ArrowLeft';

    if (isMoveDown || isMoveUp || isMoveRight || isMoveLeft) {
      if (target?.closest('[role="menu"], mat-select, [role="listbox"]')) {
        return;
      }
      const columns = this.getBoardNavigationColumns();
      const nonEmptyIndices = columns
        .map((cards, idx) => (cards.length > 0 ? idx : -1))
        .filter((idx) => idx >= 0);
      if (nonEmptyIndices.length === 0) {
        return;
      }

      event.preventDefault();
      const currentId = this.focusedCardId();
      let colIdx = -1;
      let cardIdx = -1;
      if (currentId) {
        for (let c = 0; c < columns.length; c++) {
          const idx = columns[c].findIndex((card) => card.id === currentId);
          if (idx >= 0) {
            colIdx = c;
            cardIdx = idx;
            break;
          }
        }
      }

      if (colIdx < 0) {
        const firstCol = nonEmptyIndices[0];
        this.setFocusedCard(columns[firstCol][0].id);
        return;
      }

      if (isMoveDown) {
        const colCards = columns[colIdx];
        const nextIdx = Math.min(colCards.length - 1, cardIdx + 1);
        this.setFocusedCard(colCards[nextIdx].id);
      } else if (isMoveUp) {
        const colCards = columns[colIdx];
        const nextIdx = Math.max(0, cardIdx - 1);
        this.setFocusedCard(colCards[nextIdx].id);
      } else if (isMoveRight) {
        const nextCol = nonEmptyIndices.find((idx) => idx > colIdx);
        if (nextCol !== undefined) {
          const targetCards = columns[nextCol];
          this.setFocusedCard(targetCards[Math.min(cardIdx, targetCards.length - 1)].id);
        }
      } else if (isMoveLeft) {
        const prevCols = nonEmptyIndices.filter((idx) => idx < colIdx);
        const prevCol = prevCols[prevCols.length - 1];
        if (prevCol !== undefined) {
          const targetCards = columns[prevCol];
          this.setFocusedCard(targetCards[Math.min(cardIdx, targetCards.length - 1)].id);
        }
      }
      return;
    }

    const focused = this.findFocusedCard();
    if (!focused) {
      return;
    }

    if (key === 'Enter' && !target?.closest('button, a, [role="menuitem"]')) {
      event.preventDefault();
      this.openLinkedCard(focused.cardKey);
    } else if (key === 'x') {
      event.preventDefault();
      if (!this.selectionMode()) {
        this.selectionMode.set(true);
      }
      this.toggleCardSelection(focused.id);
    } else if (key === 'c') {
      event.preventDefault();
      this.openLinkedCard(focused.cardKey);
      setTimeout(() => {
        const input = document.querySelector(
          '[data-testid="comment-input"]',
        ) as HTMLTextAreaElement | null;
        input?.focus();
      }, 250);
    } else if (!this.canEdit()) {
      return;
    } else if (key === 'm') {
      event.preventDefault();
      this.toggleAssignSelfFromBoard(focused);
    } else if (key === 'i') {
      event.preventDefault();
      this.moveCardToInProgressFromBoard(focused);
    } else if (key === 'p') {
      event.preventDefault();
      this.cycleCardPriorityFromBoard(focused);
    } else if (key === 'f') {
      event.preventDefault();
      this.toggleCardFlagFromBoard(focused);
    } else if (key === '#') {
      event.preventDefault();
      this.archiveCardFromBoard(focused);
      this.focusedCardId.set(null);
    }
  }

  private getBoardNavigationColumns(): readonly (readonly CardSummaryDto[])[] {
    const cols = this.visibleBoardColumns();
    const rows = this.swimlaneRows();
    if (rows.length === 0) {
      return cols.map((col) => this.getBoardColumnCards(col));
    }
    return cols.map((col) => {
      const cards: CardSummaryDto[] = [];
      for (const row of rows) {
        if (!this.isSwimlaneRowCollapsed(row)) {
          cards.push(...this.getBoardColumnCards(col, row));
        }
      }
      return cards;
    });
  }

  private findFocusedCard(): CardSummaryDto | null {
    const id = this.focusedCardId();
    if (!id) {
      return null;
    }
    return this.filteredCards().find((c) => c.id === id) ?? null;
  }

  private setFocusedCard(cardId: string): void {
    this.focusedCardId.set(cardId);
    if (typeof document !== 'undefined') {
      setTimeout(() => {
        const el = document.querySelector(`[data-card-id="${cardId}"]`) as HTMLElement | null;
        if (typeof el?.scrollIntoView === 'function') {
          el.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }
      });
    }
  }

  private toggleAssignSelfFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    const me = this.authService.currentUser();
    if (!current || !me || !this.canEdit()) {
      return;
    }
    this.cardService
      .getCard(current.id, card.id)
      .pipe(
        switchMap((detail) => {
          const existingIds = detail.assignees.map((a) => a.userId);
          const alreadyAssigned = existingIds.includes(me.id);
          const nextAssigneeIds = alreadyAssigned
            ? existingIds.filter((id) => id !== me.id)
            : [...existingIds, me.id];
          return this.cardService.updateCard(current.id, card.id, {
            title: detail.title,
            descriptionMarkdown: detail.descriptionMarkdown,
            priority: detail.priority,
            startDate: detail.startDate,
            dueDate: detail.dueDate,
            storyPoints: detail.storyPoints,
            coverColor: detail.coverColor,
            labelIds: detail.labelIds,
            assigneeIds: nextAssigneeIds,
            ...this.preserveCardRecurrence(detail),
          });
        }),
      )
      .subscribe({
        next: (updated) => {
          this.loadBoard(current.id, this.loadedCardKey, true);
          const assignedNow = updated.assignees.some((a) => a.userId === me.id);
          this.snackBar.open(
            assignedNow ? `Assigned you to ${card.cardKey}` : `Unassigned you from ${card.cardKey}`,
            'Close',
            { duration: 2200 },
          );
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to update assignee.'), 'Close', {
            duration: 3500,
          }),
      });
  }

  private moveCardToInProgressFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }
    const statusLookup = this.statusColumnLookup();
    const typeLookup = this.workItemTypeLookup();
    const wit = card.workItemTypeId ? typeLookup.get(card.workItemTypeId) : null;
    const allowedSet =
      wit && wit.allowedStatusIds.length > 0 ? new Set(wit.allowedStatusIds) : null;

    let targetCol: BoardColumnDto | null = null;
    for (const boardCol of this.visibleBoardColumns()) {
      const candidate = boardCol.mappedStatusIds
        .map((id) => statusLookup.get(id))
        .find(
          (col): col is BoardColumnDto =>
            Boolean(col) &&
            !col!.isArchived &&
            col!.stage === ColumnStages.Active &&
            (!allowedSet || allowedSet.has(col!.id)),
        );
      if (candidate) {
        targetCol = candidate;
        break;
      }
    }

    if (!targetCol || targetCol.id === card.columnId) {
      return;
    }
    this.moveCardToColumn(card, targetCol.id, targetCol.title);
  }

  private cycleCardPriorityFromBoard(card: CardSummaryDto): void {
    const order: readonly CardPriority[] = [
      CardPriorities.None,
      CardPriorities.Low,
      CardPriorities.Medium,
      CardPriorities.High,
      CardPriorities.Urgent,
    ];
    const currentIdx = order.indexOf(card.priority);
    const nextPriority = order[(currentIdx + 1) % order.length];
    this.onInlineCardUpdate({ card, patch: { priority: nextPriority } });
    this.snackBar.open(`${card.cardKey} priority: ${PRIORITY_LABELS[nextPriority]}`, 'Close', {
      duration: 2000,
    });
  }

  protected toggleArchivePanel(): void {
    const next = !this.showArchivePanel();
    this.showArchivePanel.set(next);
    const current = this.board();
    if (next && current) {
      this.loadArchivedCards(current.id);
    }
  }

  private loadArchivedCards(boardId: string): void {
    this.cardService.listArchivedCards(boardId).subscribe({
      next: (items) => this.archivedCards.set(items),
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to load archived cards.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected openCreateCardDialog(
    col?: ProjectBoardColumnDto | null,
    row?: SwimlaneRowView,
    initialDueDate?: string | null,
  ): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const statusLookup = this.statusColumnLookup();
    const resolveNonDoneStatusId = (boardCol?: ProjectBoardColumnDto | null): string | null =>
      boardCol?.mappedStatusIds.find((sid) => {
        const s = statusLookup.get(sid);
        return s && !s.isArchived && s.stage !== ColumnStages.Done;
      }) ?? null;

    const initialColumnId =
      resolveNonDoneStatusId(col) ??
      resolveNonDoneStatusId(this.firstCreatableBoardColumn()) ??
      current.columns
        .filter((c) => !c.isArchived && c.stage !== ColumnStages.Done)
        .sort((a, b) => compareOrdinal(a.position, b.position))[0]?.id ??
      null;

    if (!initialColumnId) {
      this.snackBar.open('No open (non-Done) column is available to create items.', 'Close', {
        duration: 3500,
      });
      return;
    }

    const mode = this.groupBy();
    const initialSwimlaneId = mode === 'custom' ? (row?.swimlaneId ?? null) : null;
    const initialPriority =
      mode === 'priority' && typeof row?.dynamicValue === 'number'
        ? (row.dynamicValue as CardPriority)
        : null;
    const initialAssigneeIds =
      mode === 'assignee' && typeof row?.dynamicValue === 'string' ? [row.dynamicValue] : undefined;
    const initialLabelIds =
      mode === 'label' && typeof row?.dynamicValue === 'string' ? [row.dynamicValue] : undefined;
    const initialParentCardId =
      mode === 'epic' && typeof row?.dynamicValue === 'string' ? row.dynamicValue : null;
    const initialWorkItemTypeId =
      mode === 'workType' && typeof row?.dynamicValue === 'string' ? row.dynamicValue : null;

    const ref = this.dialog.open<
      CreateCardDialogComponent,
      CreateCardDialogData,
      CreateCardDialogResult | undefined
    >(CreateCardDialogComponent, {
      width: '620px',
      maxWidth: '94vw',
      data: {
        board: current,
        activeSubBoard: this.activeSubBoard(),
        initialColumnId,
        initialSwimlaneId,
        initialPriority,
        initialAssigneeIds,
        initialLabelIds,
        initialParentCardId,
        initialWorkItemTypeId,
        initialDueDate: initialDueDate ?? null,
      },
    });

    ref.afterClosed().subscribe((result) => {
      const count = result?.createdCards?.length ?? 0;
      if (count > 0) {
        this.loadBoard(current.id, this.loadedCardKey, true);
        const msg =
          count === 1
            ? `Created ${result!.createdCards[0].cardKey}`
            : `Created ${count} work items`;
        this.snackBar.open(msg, 'Close', { duration: 2500 });
      }
    });
  }

  protected dropTarget(
    boardColumnId: string,
    swimlaneId: string | null = null,
    dynamicValue?: string | number | null,
  ): DropTargetData {
    return { boardColumnId, swimlaneId, dynamicValue };
  }

  protected onCardDrop(event: CdkDragDrop<DropTargetData>): void {
    this.draggingCard.set(null);
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    if (event.previousContainer === event.container && event.previousIndex === event.currentIndex) {
      return;
    }

    const isManualSort = this.boardSortField() === 'manual';
    if (!isManualSort && event.previousContainer === event.container) {
      const ref = this.snackBar.open(
        `Sorted by ${this.activeBoardSortOption().label}. Switch to Manual sort to reorder within a column.`,
        'Switch to Manual',
        { duration: 4000 },
      );
      ref.onAction().subscribe(() => this.selectBoardSort('manual'));
      return;
    }

    const card = event.item.data as CardSummaryDto;
    const target = event.container.data;
    const targetBoardCol = this.visibleBoardColumns().find((c) => c.id === target.boardColumnId);
    if (!targetBoardCol) {
      return;
    }

    const resolution = this.resolveTargetStatusForCard(card, targetBoardCol);
    if (!resolution.statusId) {
      this.snackBar.open(
        resolution.disallowedReason ?? 'Move blocked by project workflow rules.',
        'Close',
        { duration: 4000 },
      );
      return;
    }

    const targetStatusId = resolution.statusId;
    const mode = this.groupBy();
    const targetSwimlaneId = mode === 'custom' ? target.swimlaneId : card.swimlaneId;
    const targetRow =
      mode === 'none'
        ? undefined
        : this.swimlaneRows().find(
            (r) => r.swimlaneId === target.swimlaneId && r.dynamicValue === target.dynamicValue,
          );
    const targetCards = this.getBoardColumnCards(targetBoardCol, targetRow).filter(
      (c) => c.id !== card.id,
    );

    const sameTargetContainer = (c: CardSummaryDto): boolean =>
      c.columnId === targetStatusId && c.swimlaneId === targetSwimlaneId;

    let beforeCardId: string | null = null;
    let afterCardId: string | null = null;
    if (isManualSort) {
      for (let i = Math.min(event.currentIndex - 1, targetCards.length - 1); i >= 0; i--) {
        if (sameTargetContainer(targetCards[i])) {
          beforeCardId = targetCards[i].id;
          break;
        }
      }

      for (let i = Math.max(0, event.currentIndex); i < targetCards.length; i++) {
        if (sameTargetContainer(targetCards[i])) {
          afterCardId = targetCards[i].id;
          break;
        }
      }
    }

    const prevColId = card.columnId;
    const prevLaneId = card.swimlaneId;
    const prevSiblings = current.cards
      .filter((c) => c.columnId === prevColId && c.swimlaneId === prevLaneId && c.id !== card.id)
      .sort((a, b) => compareOrdinal(a.position, b.position));
    const prevIdx = prevSiblings.findIndex((c) => compareOrdinal(c.position, card.position) > 0);
    const undoBeforeId =
      prevIdx === -1
        ? (prevSiblings.at(-1)?.id ?? null)
        : prevIdx > 0
          ? (prevSiblings[prevIdx - 1]?.id ?? null)
          : null;
    const undoAfterId = prevIdx >= 0 ? (prevSiblings[prevIdx]?.id ?? null) : null;

    const executeDrop = (
      resolutionResult?: CardResolutionDialogResult,
      flagChange?: { readonly isFlagged: boolean; readonly noteMarkdown: string | null },
    ) =>
      this.performCardDropMove(
        current,
        card,
        targetBoardCol,
        target,
        targetStatusId,
        targetSwimlaneId,
        beforeCardId,
        afterCardId,
        prevColId,
        prevLaneId,
        undoBeforeId,
        undoAfterId,
        resolutionResult,
        flagChange,
      );

    const proceedAfterFlag = (flagChange?: {
      readonly isFlagged: boolean;
      readonly noteMarkdown: string | null;
    }) => {
      if (this.shouldPromptForResolution(current, prevColId, targetStatusId)) {
        const targetStageCol = current.columns.find((c) => c.id === targetStatusId);
        this.openCardResolutionDialog(current, targetStageCol?.title ?? targetBoardCol.title, {
          card,
        }).subscribe((res) => {
          if (!res) {
            return;
          }
          executeDrop(res, flagChange);
        });
        return;
      }

      executeDrop(undefined, flagChange);
    };

    const targetIsFlagged =
      mode === 'flagged' &&
      (target.dynamicValue === 'flagged' || target.dynamicValue === 'unflagged')
        ? target.dynamicValue === 'flagged'
        : null;
    if (targetIsFlagged !== null && Boolean(card.isFlagged) !== targetIsFlagged) {
      this.openCardFlagDialog(card, targetIsFlagged).subscribe((flagRes) => {
        if (flagRes === undefined) {
          return;
        }
        proceedAfterFlag({
          isFlagged: targetIsFlagged,
          noteMarkdown: flagRes.noteMarkdown,
        });
      });
      return;
    }

    proceedAfterFlag();
  }

  private performCardDropMove(
    current: BoardDetailDto,
    card: CardSummaryDto,
    targetBoardCol: ProjectBoardColumnDto,
    target: DropTargetData,
    targetStatusId: string,
    targetSwimlaneId: string | null,
    beforeCardId: string | null,
    afterCardId: string | null,
    prevColId: string,
    prevLaneId: string | null,
    undoBeforeId: string | null,
    undoAfterId: string | null,
    resolutionResult?: CardResolutionDialogResult,
    flagChange?: { readonly isFlagged: boolean; readonly noteMarkdown: string | null },
  ): void {
    const mode = this.groupBy();
    if (prevColId !== targetStatusId || prevLaneId !== targetSwimlaneId || flagChange) {
      this.board.update((b) => {
        if (!b) {
          return b;
        }
        let nextCounts = b.columnCardCounts;
        if (nextCounts && prevColId !== targetStatusId) {
          const updatedCounts = { ...nextCounts };
          updatedCounts[prevColId] = Math.max(0, (updatedCounts[prevColId] ?? 1) - 1);
          updatedCounts[targetStatusId] = (updatedCounts[targetStatusId] ?? 0) + 1;
          nextCounts = updatedCounts;
        }
        return {
          ...b,
          ...(nextCounts ? { columnCardCounts: nextCounts } : {}),
          cards: b.cards.map((c) =>
            c.id === card.id
              ? {
                  ...c,
                  columnId: targetStatusId,
                  swimlaneId: targetSwimlaneId,
                  columnEnteredAt:
                    prevColId !== targetStatusId ? new Date().toISOString() : c.columnEnteredAt,
                  resolution: resolutionResult ? resolutionResult.resolution : c.resolution,
                  ...(flagChange
                    ? {
                        isFlagged: flagChange.isFlagged,
                        flagNote: flagChange.isFlagged ? flagChange.noteMarkdown : null,
                      }
                    : {}),
                }
              : c,
          ),
        };
      });
    }

    this.markLocalMutation();
    const move$ = this.cardService.moveCard(current.id, card.id, {
      targetColumnId: targetStatusId,
      targetSwimlaneId,
      beforeCardId,
      afterCardId,
      ...(resolutionResult
        ? {
            resolution: resolutionResult.resolution,
            closingCommentMarkdown: resolutionResult.closingCommentMarkdown,
            duplicateOfCardId: resolutionResult.duplicateOfCardId,
          }
        : {}),
    });

    const needsDynamicUpdate =
      (mode === 'priority' &&
        typeof target.dynamicValue === 'number' &&
        card.priority !== target.dynamicValue) ||
      (mode === 'assignee' &&
        ((typeof target.dynamicValue === 'string' &&
          !card.assignees.some((a) => a.userId === target.dynamicValue)) ||
          (target.dynamicValue === null && card.assignees.length > 0))) ||
      (mode === 'label' &&
        ((typeof target.dynamicValue === 'string' &&
          !card.labelIds.includes(target.dynamicValue)) ||
          (target.dynamicValue === null && card.labelIds.length > 0))) ||
      (mode === 'epic' &&
        ((typeof target.dynamicValue === 'string' && card.parentCardId !== target.dynamicValue) ||
          (target.dynamicValue === null && Boolean(card.parentCardId)))) ||
      (mode === 'workType' &&
        typeof target.dynamicValue === 'string' &&
        card.workItemTypeId !== target.dynamicValue);

    const needsMove =
      prevColId !== targetStatusId ||
      prevLaneId !== targetSwimlaneId ||
      Boolean(resolutionResult) ||
      (this.boardSortField() === 'manual' && (beforeCardId !== null || afterCardId !== null));

    const baseOp$ = needsDynamicUpdate
      ? this.cardService.getCard(current.id, card.id).pipe(
          switchMap((detail) =>
            this.cardService.updateCard(current.id, card.id, {
              title: detail.title,
              descriptionMarkdown: detail.descriptionMarkdown,
              priority:
                mode === 'priority' && typeof target.dynamicValue === 'number'
                  ? (target.dynamicValue as CardPriority)
                  : detail.priority,
              startDate: detail.startDate,
              dueDate: detail.dueDate,
              storyPoints: detail.storyPoints,
              coverColor: detail.coverColor,
              labelIds:
                mode === 'label'
                  ? typeof target.dynamicValue === 'string'
                    ? [target.dynamicValue]
                    : []
                  : detail.labelIds,
              assigneeIds:
                mode === 'assignee'
                  ? typeof target.dynamicValue === 'string'
                    ? [target.dynamicValue]
                    : []
                  : detail.assignees.map((a) => a.userId),
              ...(mode === 'epic'
                ? typeof target.dynamicValue === 'string'
                  ? { parentCardId: target.dynamicValue }
                  : { clearParentCard: true }
                : {}),
              ...(mode === 'workType' && typeof target.dynamicValue === 'string'
                ? { workItemTypeId: target.dynamicValue }
                : {}),
              ...this.preserveCardRecurrence(detail),
            }),
          ),
          switchMap(() => move$),
        )
      : move$;

    const operation$ = flagChange
      ? this.cardService
          .setCardFlag(current.id, card.id, {
            isFlagged: flagChange.isFlagged,
            noteMarkdown: flagChange.noteMarkdown,
          })
          .pipe(switchMap((updated) => (needsMove ? baseOp$ : of(updated))))
      : baseOp$;

    operation$.subscribe({
      next: () => {
        this.loadBoard(current.id, this.loadedCardKey, true);
        if (prevColId !== targetStatusId) {
          const ref = this.snackBar.open(
            `Moved ${card.cardKey} to ${targetBoardCol.title}`,
            'Undo',
            { duration: 5000 },
          );
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(current.id, card.id, {
                targetColumnId: prevColId,
                targetSwimlaneId: prevLaneId,
                beforeCardId: undoBeforeId,
                afterCardId: undoAfterId,
              })
              .subscribe(() => this.loadBoard(current.id, this.loadedCardKey, true));
          });
        } else if (flagChange) {
          this.snackBar.open(
            flagChange.isFlagged ? `Flagged ${card.cardKey}` : `Removed flag from ${card.cardKey}`,
            'Close',
            { duration: 2500 },
          );
        }
      },
      error: (err) => {
        this.loadBoard(current.id, this.loadedCardKey, true);
        this.snackBar.open(apiErrorMessage(err, 'Unable to move card.'), 'Close', {
          duration: 4500,
        });
      },
    });
  }

  protected moveCardToBoardColumn(
    card: CardSummaryDto,
    targetBoardCol: ProjectBoardColumnDto,
  ): void {
    const resolution = this.resolveTargetStatusForCard(card, targetBoardCol);
    if (!resolution.statusId) {
      this.snackBar.open(
        resolution.disallowedReason ?? 'Move blocked by project workflow rules.',
        'Close',
        { duration: 4000 },
      );
      return;
    }
    this.moveCardToColumn(card, resolution.statusId, targetBoardCol.title);
  }

  protected moveCardToColumn(
    card: CardSummaryDto,
    targetColumnId: string,
    displayTitle?: string,
  ): void {
    const current = this.board();
    if (!current || !this.canEdit() || card.columnId === targetColumnId) {
      return;
    }

    if (this.shouldPromptForResolution(current, card.columnId, targetColumnId)) {
      const targetTitle =
        displayTitle ?? current.columns.find((c) => c.id === targetColumnId)?.title ?? 'Done';
      this.openCardResolutionDialog(current, targetTitle, { card }).subscribe((res) => {
        if (!res) {
          return;
        }
        this.performMoveCardToColumn(current, card, targetColumnId, displayTitle, res);
      });
      return;
    }

    this.performMoveCardToColumn(current, card, targetColumnId, displayTitle);
  }

  private performMoveCardToColumn(
    current: BoardDetailDto,
    card: CardSummaryDto,
    targetColumnId: string,
    displayTitle?: string,
    resolutionResult?: CardResolutionDialogResult,
  ): void {
    const prevColId = card.columnId;
    const prevLaneId = card.swimlaneId;
    this.cardService
      .moveCard(current.id, card.id, {
        targetColumnId,
        targetSwimlaneId: prevLaneId,
        ...(resolutionResult
          ? {
              resolution: resolutionResult.resolution,
              closingCommentMarkdown: resolutionResult.closingCommentMarkdown,
              duplicateOfCardId: resolutionResult.duplicateOfCardId,
            }
          : {}),
      })
      .subscribe({
        next: () => {
          this.loadBoard(current.id, this.loadedCardKey, true);
          const colTitle =
            displayTitle ?? current.columns.find((c) => c.id === targetColumnId)?.title ?? 'column';
          const ref = this.snackBar.open(`Moved ${card.cardKey} to ${colTitle}`, 'Undo', {
            duration: 5000,
          });
          ref.onAction().subscribe(() => {
            this.cardService
              .moveCard(current.id, card.id, {
                targetColumnId: prevColId,
                targetSwimlaneId: prevLaneId,
              })
              .subscribe(() => this.loadBoard(current.id, this.loadedCardKey, true));
          });
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to move card.'), 'Close', {
            duration: 4500,
          }),
      });
  }

  protected cardResolutionTone(resolution?: string | null): 'done' | 'warn' | 'muted' {
    return resolutionTone(resolution);
  }

  private shouldPromptForResolution(
    board: BoardDetailDto,
    sourceColumnId: string,
    targetColumnId: string,
  ): boolean {
    if (!resolveBoardFeatures(board).promptForResolutionOnDone) {
      return false;
    }
    const sourceStage = board.columns.find((c) => c.id === sourceColumnId)?.stage;
    const targetStage = board.columns.find((c) => c.id === targetColumnId)?.stage;
    return sourceStage !== ColumnStages.Done && targetStage === ColumnStages.Done;
  }

  private openCardResolutionDialog(
    board: BoardDetailDto,
    targetColumnTitle: string,
    options: {
      card?: CardSummaryDto;
      bulkCount?: number;
    },
  ) {
    return this.dialog
      .open<
        CardResolutionDialogComponent,
        CardResolutionDialogData,
        CardResolutionDialogResult | undefined
      >(CardResolutionDialogComponent, {
        width: '480px',
        maxWidth: '94vw',
        data: {
          cardKey: options.card?.cardKey,
          cardTitle: options.card?.title,
          bulkCount: options.bulkCount,
          targetColumnTitle,
          resolutionOptions: resolveResolutionOptions(board),
          candidateCards: board.cards,
          currentCardId: options.card?.id,
          initialResolution: options.card?.resolution ?? null,
        },
      })
      .afterClosed();
  }

  protected cardFlaggedTooltip(card: CardSummaryDto): string {
    return card.flagNote ? `Flagged: ${card.flagNote}` : 'Flagged';
  }

  private openCardFlagDialog(card: CardSummaryDto, targetIsFlagged: boolean) {
    return this.dialog
      .open<CardFlagDialogComponent, CardFlagDialogData, CardFlagDialogResult | undefined>(
        CardFlagDialogComponent,
        {
          width: '460px',
          maxWidth: '94vw',
          data: {
            mode: targetIsFlagged ? 'flag' : 'unflag',
            cardKey: card.cardKey,
            cardTitle: card.title,
            existingFlagNote: card.flagNote ?? null,
          },
        },
      )
      .afterClosed();
  }

  protected toggleCardFlagFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const nextIsFlagged = !card.isFlagged;
    this.openCardFlagDialog(card, nextIsFlagged).subscribe((result) => {
      if (result === undefined) {
        return;
      }

      this.cardService
        .setCardFlag(current.id, card.id, {
          isFlagged: nextIsFlagged,
          noteMarkdown: result.noteMarkdown,
        })
        .subscribe({
          next: (updated) => {
            if (this.activeCard()?.id === updated.id) {
              this.activeCard.set(updated);
            }
            this.loadBoard(current.id, this.loadedCardKey, true);
            this.snackBar.open(
              nextIsFlagged ? `Flagged ${card.cardKey}` : `Removed flag from ${card.cardKey}`,
              'Close',
              { duration: 2500 },
            );
          },
          error: (err) =>
            this.snackBar.open(apiErrorMessage(err, 'Unable to update card flag.'), 'Close', {
              duration: 4000,
            }),
        });
    });
  }

  protected requeueCardFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService.requeueCard(current.id, card.id).subscribe({
      next: (created) => {
        this.loadBoard(current.id);
        this.snackBar.open(`Requeued ${card.cardKey} as ${created.cardKey}`, 'Close', {
          duration: 3000,
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to requeue card.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  private preserveCardRecurrence(detail: CardDetailDto) {
    return {
      recurrenceFrequency: detail.recurrenceFrequency ?? CardRecurrenceFrequencies.None,
      recurrenceIntervalDays: detail.recurrenceIntervalDays ?? 7,
      recurrenceIntervalUnit: detail.recurrenceIntervalUnit ?? 0,
      recurrenceIntervalValue: detail.recurrenceIntervalValue ?? 1,
      recurrenceDaysOfWeek: detail.recurrenceDaysOfWeek ?? 0,
      recurrenceDayOfMonth: detail.recurrenceDayOfMonth ?? null,
      recurrenceMonthlyPattern: detail.recurrenceMonthlyPattern ?? 0,
      recurrenceMonthlyOrdinal: detail.recurrenceMonthlyOrdinal ?? null,
      recurrenceMonthlyDayType: detail.recurrenceMonthlyDayType ?? null,
      recurrenceMode: detail.recurrenceMode ?? CardRecurrenceModes.AfterCompletion,
      recurrenceRequeueImmediately: detail.recurrenceRequeueImmediately ?? false,
      recurrenceTargetColumnId: detail.recurrenceTargetColumnId ?? null,
      recurrenceResetChecklists: detail.recurrenceResetChecklists ?? true,
    };
  }

  protected archiveCardFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.markLocalMutation();
    this.cardService.archiveCard(current.id, card.id).subscribe({
      next: () => {
        this.loadBoard(current.id);
        const ref = this.snackBar.open(`Archived ${card.cardKey}`, 'Undo', { duration: 5000 });
        ref.onAction().subscribe(() => {
          this.cardService
            .restoreCard(current.id, card.id)
            .subscribe(() => this.loadBoard(current.id));
        });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to archive card.'), 'Close', {
          duration: 3500,
        }),
    });
  }

  protected restoreArchivedCard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    this.cardService.restoreCard(current.id, card.id).subscribe({
      next: () => {
        this.archivedCards.update((items) => items.filter((c) => c.id !== card.id));
        this.loadBoard(current.id);
        this.snackBar.open(`Restored ${card.cardKey}`, 'Close', { duration: 2500 });
      },
      error: (err) =>
        this.snackBar.open(apiErrorMessage(err, 'Unable to restore card.'), 'Close', {
          duration: 4000,
        }),
    });
  }

  protected deleteCardFromBoard(card: CardSummaryDto): void {
    const current = this.board();
    if (!current || !this.canEdit()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${card.cardKey}?`,
        message: `Permanently delete "${card.title}"? This cannot be undone.`,
        confirmText: 'Delete Permanently',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.markLocalMutation();
      this.cardService.deleteCardPermanently(current.id, card.id).subscribe({
        next: () => {
          this.archivedCards.update((items) => items.filter((c) => c.id !== card.id));
          this.loadBoard(current.id);
        },
        error: (err) =>
          this.snackBar.open(apiErrorMessage(err, 'Unable to delete card.'), 'Close', {
            duration: 3500,
          }),
      });
    });
  }

  protected closeCardDrawer(): void {
    const current = this.board();
    this.cardLoadSeq++;
    this.loadedCardKey = null;
    this.activeCard.set(null);
    if (current) {
      void this.router.navigate(['/boards', current.id], { queryParamsHandling: 'preserve' });
    }
  }

  protected onDrawerCardUpdated(updated: CardDetailDto): void {
    this.activeCard.set(updated);
    const current = this.board();
    if (current) {
      if (this.loadedCardKey && this.loadedCardKey !== updated.cardKey) {
        this.loadedCardKey = updated.cardKey;
        void this.router.navigate(['/boards', current.id, 'cards', updated.cardKey], {
          queryParamsHandling: 'preserve',
          replaceUrl: true,
        });
      }
      this.loadBoard(current.id, null, true);
    }
  }

  protected onDrawerCardArchived(archived: CardSummaryDto): void {
    this.closeCardDrawer();
    const current = this.board();
    if (current) {
      this.loadBoard(current.id);
      const ref = this.snackBar.open(`Archived ${archived.cardKey}`, 'Undo', { duration: 5000 });
      ref.onAction().subscribe(() => {
        this.cardService
          .restoreCard(current.id, archived.id)
          .subscribe(() => this.loadBoard(current.id));
      });
    }
  }

  protected onDrawerCardDeleted(_cardId: string): void {
    this.closeCardDrawer();
    const current = this.board();
    if (current) {
      this.loadBoard(current.id);
    }
  }

  protected onDrawerCardMoved(_moved: CardSummaryDto): void {
    const current = this.board();
    if (current) {
      this.loadBoard(current.id, this.loadedCardKey, true);
    }
  }

  private loadCoverThumbnails(detail: BoardDetailDto): void {
    const existing = this.coverThumbUrls();
    for (const card of detail.cards) {
      if (card.coverAttachmentId) {
        const cacheKey = `${card.id}:${card.coverAttachmentId}`;
        if (!existing[cacheKey]) {
          this.cardCollaborationService
            .getThumbnailObjectUrl(detail.id, card.id, card.coverAttachmentId)
            .subscribe({
              next: (url) => {
                this.coverThumbUrls.update((prev) => ({ ...prev, [cacheKey]: url }));
              },
              error: () => {
                // Non-fatal thumbnail error
              },
            });
        }
      }
    }
  }

  private loadCardByKey(boardId: string, cardKey: string): void {
    const seq = ++this.cardLoadSeq;
    this.cardService.getCardByKey(boardId, cardKey).subscribe({
      next: (detail) => {
        if (seq === this.cardLoadSeq) {
          this.activeCard.set(detail);
        }
      },
      error: (err) => {
        if (seq !== this.cardLoadSeq) {
          return;
        }
        this.snackBar.open(apiErrorMessage(err, `Unable to open card ${cardKey}.`), 'Close', {
          duration: 3500,
        });
        void this.router.navigate(['/boards', boardId], {
          queryParamsHandling: 'preserve',
          replaceUrl: true,
        });
      },
    });
  }

  private isViewModeAllowed(
    mode: string | null | undefined,
    features: ReturnType<typeof resolveBoardFeatures>,
  ): mode is BoardViewMode {
    if (mode === 'board' || mode === 'list') {
      return true;
    }
    if (mode === 'tree') {
      return features.treeView;
    }
    if (mode === 'calendar') {
      return features.calendarView;
    }
    if (mode === 'timeline') {
      return features.timelineView !== false;
    }
    if (mode === 'analytics') {
      return features.analyticsView;
    }
    return false;
  }

  private resolveEffectiveDefaultViewMode(detail: BoardDetailDto | null): BoardViewMode {
    if (!detail) {
      return 'board';
    }
    const features = resolveBoardFeatures(detail);
    const defaultSaved = detail.savedViews.find((v) => v.isShared && v.isDefault);
    if (defaultSaved && this.isViewModeAllowed(defaultSaved.viewMode, features)) {
      return defaultSaved.viewMode;
    }
    if (features.defaultViewMode && this.isViewModeAllowed(features.defaultViewMode, features)) {
      return features.defaultViewMode;
    }
    return 'board';
  }

  private collapsedLanesStorageKey(boardId: string, groupBy: GroupByMode): string {
    return `slide.board.${boardId}.collapsedLanes.${groupBy}`;
  }

  private readStoredCollapsedLaneIds(
    boardId: string | null,
    groupBy: GroupByMode,
  ): ReadonlySet<string> | null {
    if (!boardId || typeof localStorage === 'undefined') {
      return null;
    }
    try {
      const raw = localStorage.getItem(this.collapsedLanesStorageKey(boardId, groupBy));
      if (raw === null) {
        return null;
      }
      const parsed: unknown = JSON.parse(raw);
      if (!Array.isArray(parsed)) {
        return null;
      }
      return new Set(parsed.filter((item): item is string => typeof item === 'string'));
    } catch {
      return null;
    }
  }

  private writeStoredCollapsedLaneIds(
    boardId: string | null,
    groupBy: GroupByMode,
    ids: ReadonlySet<string>,
  ): void {
    if (!boardId || typeof localStorage === 'undefined') {
      return;
    }
    try {
      localStorage.setItem(
        this.collapsedLanesStorageKey(boardId, groupBy),
        JSON.stringify([...ids]),
      );
    } catch {
      // Ignore storage errors
    }
  }

  private hydrateCollapsedSwimlaneRows(
    boardId: string | null,
    group: GroupByMode,
    detail?: BoardDetailDto | null,
  ): void {
    this.manuallyExpandedEmptySwimlaneRowIds.set(new Set());
    if (group === 'none') {
      this.collapsedSwimlaneRowIds.set(new Set());
      return;
    }
    const stored = this.readStoredCollapsedLaneIds(boardId, group);
    if (stored !== null) {
      this.collapsedSwimlaneRowIds.set(stored);
      return;
    }
    if (group === 'custom' && detail) {
      this.collapsedSwimlaneRowIds.set(
        new Set(detail.swimlanes.filter((lane) => lane.isCollapsed).map((lane) => lane.id)),
      );
      return;
    }
    this.collapsedSwimlaneRowIds.set(new Set());
  }

  private currentNavKey(): string {
    const subBoard = this.board() ? this.activeSubBoard() : null;
    const subBoardKey = subBoard
      ? subBoard.isDefault
        ? ''
        : subBoard.id
      : (this.activeSubBoardId() ?? '');
    return `${this.viewMode()}|${subBoardKey}`;
  }

  private hydrateStateFromQueryParams(
    qMap: ParamMap | null | undefined,
    boardId: string | null = this.loadedBoardId,
  ): void {
    this.isHydratingFromRoute = true;
    try {
      this.hasExplicitViewParam = Boolean(qMap?.has('view'));
      this.hasAnyExplicitViewOrFilterParam = Boolean(
        qMap &&
        [
          'view',
          'group',
          'q',
          'priority',
          'label',
          'assignee',
          'type',
          'epic',
          'due',
          'sort',
          'f',
        ].some((key) => qMap.has(key)),
      );
      if (boardId && boardId !== this.loadedBoardId) {
        this.listVisibleColumns.set(readStoredListColumns(boardId));
      }
      const view = readEnumParam(qMap, 'view', VIEW_MODES, 'board');
      const loadedBoard = this.board();
      const effectiveView =
        loadedBoard &&
        loadedBoard.id === boardId &&
        !this.isViewModeAllowed(view, resolveBoardFeatures(loadedBoard))
          ? 'board'
          : view;
      this.viewMode.set(effectiveView);
      this.activeSubBoardId.set(qMap?.get('board') || null);
      if (qMap?.has('backlog')) {
        this.hasExplicitBacklogParam = true;
        const rawBacklog = qMap.get('backlog');
        const visible = rawBacklog !== '0' && rawBacklog !== 'false';
        this.showBacklogColumn.set(visible);
        if (boardId) {
          writeStoredBacklogPreference(boardId, visible);
        }
      } else {
        this.hasExplicitBacklogParam = false;
        this.showBacklogColumn.set(readStoredBacklogPreference(boardId));
      }
      this.searchQuery.set(qMap?.get('q') ?? '');
      this.filterWorkTypeId.set(qMap?.get('type') || null);
      this.filterPriority.set(readIntParam(qMap, 'priority', PRIORITY_PARAM_VALUES));
      this.filterLabelId.set(qMap?.get('label') || null);
      this.filterAssigneeId.set(qMap?.get('assignee') || null);
      this.filterParentCardId.set(qMap?.get('epic') || null);
      this.filterDueState.set(readEnumParam(qMap, 'due', DUE_FILTER_STATES, 'all'));
      this.filterGroup.set(decodeFilterGroupParam(qMap?.get('f')));

      const rawGroup = qMap?.get('group');
      if (rawGroup && (GROUP_BY_MODES as readonly string[]).includes(rawGroup)) {
        this.hasExplicitGroupParam = true;
        this.groupBy.set(rawGroup as GroupByMode);
      } else {
        this.hasExplicitGroupParam = false;
        const hasSwimlanes = (this.board()?.swimlanes.length ?? 0) > 0;
        this.groupBy.set(hasSwimlanes ? 'custom' : 'none');
      }

      const rawDensity = qMap?.get('density');
      if (rawDensity && rawDensity in DENSITY_BY_PARAM) {
        this.hasExplicitDensityParam = true;
        this.density.set(DENSITY_BY_PARAM[rawDensity as keyof typeof DENSITY_BY_PARAM]);
      } else {
        this.hasExplicitDensityParam = false;
        this.density.set(this.board()?.defaultCardDensity ?? CardDensities.Comfortable);
      }

      this.mobileActiveColumnId.set(qMap?.get('col') || null);
      this.showArchivePanel.set(parseBooleanFlagParam(qMap?.get('archive')));

      if (view === 'list') {
        const sortField = readEnumParam(qMap, 'sort', LIST_SORT_FIELDS, 'column');
        this.listSortField.set(sortField);
        const rawDir = qMap?.get('dir');
        this.listSortAscending.set(
          rawDir === 'asc' ? true : rawDir === 'desc' ? false : defaultListSortAscending(sortField),
        );
        if (boardId && boardId !== this.loadedBoardId) {
          this.hasExplicitBoardSortParam = false;
          const stored = readStoredBoardSort(boardId);
          if (stored) {
            this.hasStoredBoardSort = true;
            this.boardSortField.set(stored.field);
            this.boardSortDirection.set(stored.direction);
          } else {
            this.hasStoredBoardSort = false;
            const def = resolveBoardDefaultSort(this.board()?.id === boardId ? this.board() : null);
            this.boardSortField.set(def.field);
            this.boardSortDirection.set(def.direction);
          }
        }
      } else {
        this.listSortField.set('column');
        this.listSortAscending.set(defaultListSortAscending('column'));
        const rawSort = qMap?.get('sort');
        if (
          rawSort &&
          (BOARD_CARD_SORT_FIELDS as readonly string[]).some(
            (f) => f.toLowerCase() === rawSort.trim().toLowerCase(),
          )
        ) {
          const parsedField = normalizeBoardSortField(rawSort);
          const parsedDir = normalizeBoardSortDirection(parsedField, qMap?.get('dir'));
          this.hasExplicitBoardSortParam = true;
          this.boardSortField.set(parsedField);
          this.boardSortDirection.set(parsedDir);
          if (boardId) {
            this.persistCurrentBoardSort(boardId);
          }
        } else {
          this.hasExplicitBoardSortParam = false;
          const stored = readStoredBoardSort(boardId);
          if (stored) {
            this.hasStoredBoardSort = true;
            this.boardSortField.set(stored.field);
            this.boardSortDirection.set(stored.direction);
          } else {
            this.hasStoredBoardSort = false;
            const def = resolveBoardDefaultSort(this.board()?.id === boardId ? this.board() : null);
            this.boardSortField.set(def.field);
            this.boardSortDirection.set(def.direction);
          }
        }
      }

      this.calendarMode.set(readEnumParam(qMap, 'calMode', CALENDAR_MODES, 'month'));
      this.calendarDateIso.set(readIsoDateParam(qMap, 'date'));
      this.calendarShowCompleted.set(parseBooleanFlagParam(qMap?.get('calCompleted')));
      this.analyticsWindowDays.set(readIntParam(qMap, 'days', ANALYTICS_WINDOWS, 30));
      this.analyticsWeightMode.set(readEnumParam(qMap, 'weight', ANALYTICS_WEIGHTS, 'cards'));
    } finally {
      this.isHydratingFromRoute = false;
    }
  }

  private buildUrlQueryParams(): Record<string, string> {
    const params: Record<string, string> = {};
    const currentBoard = this.board();
    const view = this.viewMode();
    const defaultView = this.resolveEffectiveDefaultViewMode(currentBoard);
    if (view !== defaultView) {
      params['view'] = view;
    }

    const chosenSubBoardId = this.activeSubBoardId();
    if (currentBoard) {
      const resolved = this.activeSubBoard();
      if (resolved && !resolved.isDefault) {
        params['board'] = resolved.id;
      }
    } else if (chosenSubBoardId) {
      params['board'] = chosenSubBoardId;
    }

    if (
      !this.showBacklogColumn() &&
      (this.hasToggleableBacklogColumn() || this.hasExplicitBacklogParam)
    ) {
      params['backlog'] = '0';
    }

    const query = this.searchQuery().trim();
    if (query) {
      params['q'] = query;
    }
    const workTypeId = this.filterWorkTypeId();
    if (workTypeId) {
      params['type'] = workTypeId;
    }
    const prio = this.filterPriority();
    if (prio !== null) {
      params['priority'] = String(prio);
    }
    const labelId = this.filterLabelId();
    if (labelId) {
      params['label'] = labelId;
    }
    const assigneeId = this.filterAssigneeId();
    if (assigneeId) {
      params['assignee'] = assigneeId;
    }
    const parentCardId = this.filterParentCardId();
    if (parentCardId) {
      params['epic'] = parentCardId;
    }
    const due = this.filterDueState();
    if (due !== 'all') {
      params['due'] = due;
    }
    const encodedFilter = encodeFilterGroupParam(this.filterGroup());
    if (encodedFilter) {
      params['f'] = encodedFilter;
    }

    const group = this.groupBy();
    if (currentBoard) {
      const defaultGroup: GroupByMode = currentBoard.swimlanes.length > 0 ? 'custom' : 'none';
      if (group !== defaultGroup) {
        params['group'] = group;
      }
    } else if (this.hasExplicitGroupParam) {
      params['group'] = group;
    }

    const dens = this.density();
    if (currentBoard) {
      if (dens !== currentBoard.defaultCardDensity) {
        params['density'] = DENSITY_TO_PARAM[dens];
      }
    } else if (this.hasExplicitDensityParam) {
      params['density'] = DENSITY_TO_PARAM[dens];
    }

    const mobileColId = this.mobileActiveColumnId();
    if (currentBoard) {
      const cols = this.visibleBoardColumns();
      const firstColId = cols[0]?.id ?? null;
      if (mobileColId && mobileColId !== firstColId && cols.some((c) => c.id === mobileColId)) {
        params['col'] = mobileColId;
      }
    } else if (mobileColId) {
      params['col'] = mobileColId;
    }

    if (this.showArchivePanel()) {
      params['archive'] = '1';
    }

    if (view === 'board') {
      const sort = this.boardSortField();
      const dir = this.boardSortDirection();
      const boardDefault = currentBoard
        ? resolveBoardDefaultSort(currentBoard)
        : ({ field: 'manual', direction: 'asc' } as const);
      if (sort !== boardDefault.field || (sort !== 'manual' && dir !== boardDefault.direction)) {
        params['sort'] = sort;
        if (sort !== 'manual' && dir !== defaultBoardSortDirection(sort)) {
          params['dir'] = dir;
        }
      }
    } else if (view === 'list') {
      const sort = this.listSortField();
      const asc = this.listSortAscending();
      if (sort !== 'column') {
        params['sort'] = sort;
      }
      if (asc !== defaultListSortAscending(sort)) {
        params['dir'] = asc ? 'asc' : 'desc';
      }
    } else if (view === 'calendar') {
      const calMode = this.calendarMode();
      const dateIso = this.calendarDateIso();
      if (calMode !== 'month') {
        params['calMode'] = calMode;
      }
      if (dateIso) {
        params['date'] = dateIso;
      }
      if (this.calendarShowCompleted()) {
        params['calCompleted'] = '1';
      }
    } else if (view === 'analytics') {
      const days = this.analyticsWindowDays();
      const weight = this.analyticsWeightMode();
      if (days !== 30) {
        params['days'] = String(days);
      }
      if (weight !== 'cards') {
        params['weight'] = weight;
      }
    }

    return params;
  }
}
