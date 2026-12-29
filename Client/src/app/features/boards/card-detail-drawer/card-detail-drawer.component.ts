import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
import { MatRippleModule, provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelect, MatSelectModule } from '@angular/material/select';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { APP_STORAGE_PREFIX } from '../../../app.branding';
import { apiErrorMessage } from '../../../core/api/api-error';
import { fromIsoDateString, isIsoDateOverdue, toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardDetailDto,
  BoardRoles,
  CardActivityType,
  CardActivityTypes,
  CardLinkDirection,
  CardLinkDirections,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  CardRecurrenceModes,
  ColumnStages,
  CustomFieldTypes,
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPattern,
  RecurrenceMonthlyPatterns,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import {
  CardActivityChangeDto,
  CardActivityDto,
  CardAttachmentDto,
  CardChecklistDto,
  CardChecklistItemDto,
  CardCommentDto,
  CardDetailDto,
  CardLinkViewDto,
  CardSummaryDto,
  CardTimeEntryDto,
} from '../../../core/models/card.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { CustomFieldService } from '../../../core/services/custom-field/custom-field.service';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { getAvatarColors, getAvatarInitials } from '../../../core/utils/avatar';
import {
  CARD_RECURRENCE_MODE_OPTIONS,
  calculateNextRecurrenceDate,
  formatRecurrenceCadence,
  formatRecurrenceDateShort,
  formatRecurrencePreviewDetails,
  formatRequeueCountdown,
  resolveBoardFeatures,
  resolveResolutionOptions,
  resolutionTone,
} from '../../../core/utils/board-features';
import {
  formatColumnAgeLong,
  formatColumnAgeTooltip,
  getColumnAgeSeverity,
} from '../../../core/utils/column-age';
import { renderMarkdownPreview } from '../../../core/utils/markdown-preview';
import { compareOrdinal } from '../../../core/utils/ordinal';
import { RecurrenceRuleValue } from '../../../core/utils/recurrence-presets';
import { pickDefaultWorkItemTypeForParent } from '../../../core/utils/work-item-type-defaults';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import {
  MarkdownCardRefCandidate,
  MarkdownEditorComponent,
  MarkdownMentionCandidate,
} from '../../../shared/components/markdown-editor/markdown-editor.component';
import { RecurrencePickerComponent } from '../../../shared/components/recurrence-picker/recurrence-picker.component';
import {
  SearchableSelectComponent,
  SearchableSelectOption,
} from '../../../shared/components/searchable-select/searchable-select.component';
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

const COVER_COLORS = ['#2563eb', '#0ea5e9', '#16a34a', '#d97706', '#dc2626', '#9333ea'];
const DRAWER_EXPANDED_STORAGE_KEY = 'slide.cardDetail.expanded';

function readStoredExpandedPreference(): boolean {
  if (typeof localStorage === 'undefined') {
    return false;
  }
  try {
    return localStorage.getItem(DRAWER_EXPANDED_STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}

function writeStoredExpandedPreference(expanded: boolean): void {
  if (typeof localStorage === 'undefined') {
    return;
  }
  try {
    localStorage.setItem(DRAWER_EXPANDED_STORAGE_KEY, String(expanded));
  } catch {
    // Ignore storage errors
  }
}

const PRIORITY_META: Record<CardPriority, { label: string; color: string; icon: string }> = {
  0: { label: 'None', color: '#94a3b8', icon: 'remove' },
  1: { label: 'Low', color: '#0ea5e9', icon: 'keyboard_arrow_down' },
  2: { label: 'Medium', color: '#d97706', icon: 'drag_handle' },
  3: { label: 'High', color: '#ea580c', icon: 'keyboard_arrow_up' },
  4: { label: 'Urgent', color: '#dc2626', icon: 'keyboard_double_arrow_up' },
};

function isSafeHttpUrl(url: string): boolean {
  return /^https?:\/\//i.test(url.trim());
}

interface CustomFieldDraft {
  readonly textValue: string;
  readonly numberValue: string;
  readonly dateValue: Date | null;
  readonly boolValue: boolean | null;
}

interface CardLocalDraft {
  readonly title: string;
  readonly descriptionMarkdown: string;
  readonly newCommentBody: string;
  readonly savedAt: number;
}

function sameStringSet(a: readonly string[], b: readonly string[]): boolean {
  if (a.length !== b.length) {
    return false;
  }
  const setA = new Set(a);
  if (setA.size !== new Set(b).size) {
    return false;
  }
  for (const item of b) {
    if (!setA.has(item)) {
      return false;
    }
  }
  return true;
}

function cardDraftStorageKey(cardId: string): string {
  return `${APP_STORAGE_PREFIX}.cardDraft.${cardId}`;
}

function readCardLocalDraft(cardId: string): CardLocalDraft | null {
  if (typeof localStorage === 'undefined' || !cardId) {
    return null;
  }
  try {
    const raw = localStorage.getItem(cardDraftStorageKey(cardId));
    if (!raw) {
      return null;
    }
    const parsed = JSON.parse(raw) as Partial<CardLocalDraft>;
    if (
      typeof parsed.title !== 'string' ||
      typeof parsed.descriptionMarkdown !== 'string' ||
      typeof parsed.newCommentBody !== 'string'
    ) {
      return null;
    }
    return {
      title: parsed.title,
      descriptionMarkdown: parsed.descriptionMarkdown,
      newCommentBody: parsed.newCommentBody,
      savedAt: typeof parsed.savedAt === 'number' ? parsed.savedAt : Date.now(),
    };
  } catch {
    return null;
  }
}

function writeCardLocalDraft(cardId: string, draft: CardLocalDraft): void {
  if (typeof localStorage === 'undefined' || !cardId) {
    return;
  }
  try {
    localStorage.setItem(cardDraftStorageKey(cardId), JSON.stringify(draft));
  } catch {
    // Ignore storage quota errors
  }
}

function clearCardLocalDraft(cardId: string): void {
  if (typeof localStorage === 'undefined' || !cardId) {
    return;
  }
  try {
    localStorage.removeItem(cardDraftStorageKey(cardId));
  } catch {
    // Ignore storage errors
  }
}

@Component({
  selector: 'app-card-detail-drawer',
  providers: [provideNativeDateAdapter()],
  imports: [
    DatePipe,
    FormsModule,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatChipsModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule,
    MatRippleModule,
    MatSelectModule,
    MatSidenavModule,
    MatSlideToggleModule,
    MatTooltipModule,
    MarkdownEditorComponent,
    RecurrencePickerComponent,
    SearchableSelectComponent,
  ],
  host: {
    '(document:keydown.escape)': 'onEscapeKey($event)',
    '(click)': 'onHostClick($event)',
  },
  templateUrl: './card-detail-drawer.component.html',
  styleUrl: './card-detail-drawer.component.scss',
})
export class CardDetailDrawerComponent {
  private readonly fb = inject(FormBuilder);
  private readonly cardService = inject(CardService);
  private readonly collaborationService = inject(CardCollaborationService);
  private readonly customFieldService = inject(CustomFieldService);
  private readonly timeTrackingService = inject(TimeTrackingService);
  private readonly authService = inject(AuthService);
  private readonly workspaceQueryService = inject(WorkspaceQueryService, { optional: true });
  private readonly router = inject(Router, { optional: true });
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  readonly board = input.required<BoardDetailDto>();
  readonly card = input.required<CardDetailDto>();
  readonly boardCards = input<readonly CardSummaryDto[]>([]);
  readonly canEdit = input<boolean>(true);

  readonly closed = output<void>();
  readonly cardUpdated = output<CardDetailDto>();

  private readonly expandedDiffKeys = signal<ReadonlySet<string>>(new Set());
  readonly cardArchived = output<CardSummaryDto>();
  readonly cardRestored = output<CardSummaryDto>();
  readonly cardDeleted = output<string>();
  readonly cardMoved = output<CardSummaryDto>();
  readonly openLinkedCard = output<string>();

  protected readonly coverColors = COVER_COLORS;
  protected readonly avatarInitials = getAvatarInitials;
  protected readonly avatarColors = getAvatarColors;
  protected readonly isExpanded = signal<boolean>(readStoredExpandedPreference());
  protected readonly editModeEnabled = signal(false);
  protected readonly isEditMode = computed(() => this.canEdit() && this.editModeEnabled());
  protected readonly saving = signal(false);
  protected readonly busySubAction = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly remoteUpdatePending = signal(false);
  protected readonly restoredDraft = signal<CardLocalDraft | null>(null);
  protected readonly extraActivities = signal<CardActivityDto[]>([]);
  protected readonly loadingOlderActivities = signal(false);
  protected readonly visibleActivities = computed(() => {
    const base = this.card().activities;
    const extra = this.extraActivities();
    if (extra.length === 0) {
      return base;
    }
    const seen = new Set(base.map((a) => a.id));
    return [...base, ...extra.filter((a) => !seen.has(a.id))];
  });
  protected readonly hasMoreActivities = computed(() => {
    const total = this.card().totalActivityCount ?? this.card().activities.length;
    return this.visibleActivities().length < total;
  });
  private readonly formDirty = signal(false);
  private lastCardId: string | null = null;
  private allowNextCardSync = false;
  private suppressNextRemoteBanner = false;
  private draftSaveTimerId: ReturnType<typeof setTimeout> | null = null;
  private previouslyFocusedEl: HTMLElement | null =
    typeof document !== 'undefined' && document.activeElement instanceof HTMLElement
      ? document.activeElement
      : null;

  protected readonly attachmentThumbUrls = signal<Record<string, string>>({});
  protected readonly dragOverAttachments = signal(false);
  protected readonly newLinkDirection = signal<CardLinkDirection>(CardLinkDirections.Blocks);
  protected readonly newLinkTargetId = signal('');

  protected readonly linkDirectionOptions: readonly {
    value: CardLinkDirection;
    label: string;
  }[] = [
    { value: CardLinkDirections.Blocks, label: 'Blocks' },
    { value: CardLinkDirections.BlockedBy, label: 'Blocked by' },
    { value: CardLinkDirections.RelatedTo, label: 'Related to' },
    { value: CardLinkDirections.ParentOf, label: 'Parent of' },
    { value: CardLinkDirections.SubCardOf, label: 'Sub-card of' },
    { value: CardLinkDirections.Duplicates, label: 'Duplicates' },
    { value: CardLinkDirections.DuplicatedBy, label: 'Duplicated by' },
  ];

  protected readonly selectedLabelIds = signal<string[]>([]);
  protected readonly selectedAssigneeIds = signal<string[]>([]);
  protected readonly selectedWorkItemTypeId = signal<string | null>(null);
  protected readonly selectedParentCardId = signal<string | null>(null);
  private readonly syncedLabelIds = signal<string[]>([]);
  private readonly syncedAssigneeIds = signal<string[]>([]);
  private readonly syncedWorkItemTypeId = signal<string | null>(null);
  private readonly syncedParentCardId = signal<string | null>(null);
  private readonly syncedFieldDrafts = signal<Record<string, CustomFieldDraft>>({});
  protected readonly newChildTitle = signal('');
  protected readonly newChildWorkItemTypeId = signal<string | null>(null);
  protected readonly newChecklistTitle = signal('');
  protected readonly newItemDrafts = signal<Record<string, string>>({});
  protected readonly newCommentBody = signal('');
  protected readonly editingCommentId = signal<string | null>(null);
  protected readonly editingCommentBody = signal('');
  protected readonly customFieldTypeConstants = CustomFieldTypes;
  protected readonly fieldDrafts = signal<Record<string, CustomFieldDraft>>({});
  protected readonly manualMinutesDraft = signal('');
  protected readonly manualNoteDraft = signal('');
  protected readonly editingTimeEntryId = signal<string | null>(null);
  protected readonly editTimeEntryMinutes = signal('');
  protected readonly editTimeEntryNote = signal('');
  protected readonly editingChecklistItemId = signal<string | null>(null);
  protected readonly editingChecklistItemTitle = signal('');
  protected readonly editingChecklistItemDueDate = signal<Date | null>(null);
  protected readonly editingChecklistItemAssigneeId = signal<string | null>(null);
  protected readonly nowTickMs = signal(Date.now());

  private readonly descEditor = viewChild<MarkdownEditorComponent>('descEditor');
  private readonly commentEditor = viewChild<MarkdownEditorComponent>('commentEditor');

  protected readonly availableLinkTargets = computed(() =>
    this.boardCards()
      .filter((c) => !c.isArchived && c.id !== this.card().id)
      .sort((a, b) => a.cardKey.localeCompare(b.cardKey)),
  );

  protected readonly parentCardSelectOptions = computed<SearchableSelectOption<string>[]>(() => [
    { value: '', label: 'None (top-level)' },
    ...this.availableParentCards().map((p) => ({
      value: p.id,
      label: `${p.cardKey} · ${p.title}`,
      sublabel: p.workItemTypeName || 'Item',
    })),
  ]);

  protected readonly canLinkCrossBoard = computed(() => {
    const dir = this.newLinkDirection();
    return dir !== CardLinkDirections.ParentOf && dir !== CardLinkDirections.SubCardOf;
  });

  protected readonly linkTargetSelectOptions = computed<SearchableSelectOption<string>[]>(() =>
    this.availableLinkTargets().map((t) => ({
      value: t.id,
      label: `${t.cardKey} · ${t.title}`,
      group: this.board().title,
    })),
  );

  protected readonly searchLinkTargetsFn = (query: string) => {
    const trimmed = query.trim();
    const localOptions = this.linkTargetSelectOptions();
    if (!trimmed) {
      return of(localOptions);
    }

    const lowered = trimmed.toLowerCase();
    const localMatches = localOptions.filter((o) => o.label.toLowerCase().includes(lowered));
    if (!this.canLinkCrossBoard() || trimmed.length < 2 || !this.workspaceQueryService) {
      return of(localMatches);
    }

    const boardId = this.board().id;
    const currentCardId = this.card().id;
    const seenIds = new Set(localOptions.map((o) => o.value));
    seenIds.add(currentCardId);

    return this.workspaceQueryService.search(trimmed, undefined, 20).pipe(
      map((res) => {
        const remote = res.cards
          .filter((c) => c.boardId !== boardId && !seenIds.has(c.cardId))
          .map<SearchableSelectOption<string>>((c) => ({
            value: c.cardId,
            label: `${c.cardKey} · ${c.title}`,
            sublabel: c.boardTitle,
            group: 'Other Projects',
          }));
        return [...localMatches, ...remote];
      }),
      catchError(() => of(localMatches)),
    );
  };

  protected readonly mentionCandidates = computed<readonly MarkdownMentionCandidate[]>(() =>
    (this.board().members ?? []).map((m) => ({
      username: m.username,
      label:
        m.role === BoardRoles.Owner ? 'Owner' : m.role === BoardRoles.Editor ? 'Editor' : 'Viewer',
    })),
  );

  protected readonly cardRefCandidates = computed<readonly MarkdownCardRefCandidate[]>(() => {
    const map = new Map<string, MarkdownCardRefCandidate>();
    for (const c of this.board().cards) {
      if (!c.isArchived && c.id !== this.card().id) {
        map.set(c.cardKey, { cardKey: c.cardKey, title: c.title });
      }
    }
    for (const c of this.boardCards()) {
      if (!c.isArchived && c.id !== this.card().id && !map.has(c.cardKey)) {
        map.set(c.cardKey, { cardKey: c.cardKey, title: c.title });
      }
    }
    return Array.from(map.values()).sort((a, b) => a.cardKey.localeCompare(b.cardKey));
  });

  protected readonly resolvedImageUrlMap = computed<ReadonlyMap<string, string>>(() => {
    const thumbs = this.attachmentThumbUrls();
    const boardId = this.board().id;
    const cardId = this.card().id;
    const map = new Map<string, string>();
    for (const [attId, objUrl] of Object.entries(thumbs)) {
      if (objUrl) {
        map.set(`/api/boards/${boardId}/cards/${cardId}/attachments/${attId}/download`, objUrl);
      }
    }
    return map;
  });

  protected readonly features = computed(() => resolveBoardFeatures(this.board()));
  protected readonly recurrenceModeOptions = CARD_RECURRENCE_MODE_OPTIONS;
  protected readonly recurrenceFreqConstants = CardRecurrenceFrequencies;
  protected readonly recurrenceModeConstants = CardRecurrenceModes;
  protected readonly columnStageConstants = ColumnStages;

  protected readonly workItemTypes = computed<readonly WorkItemTypeDto[]>(
    () => this.board().workItemTypes ?? [],
  );

  protected readonly requeueTargetColumns = computed(() =>
    [...this.board().columns]
      .filter((c) => !c.isArchived && c.stage !== ColumnStages.Done)
      .sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly activeWorkType = computed<WorkItemTypeDto | null>(() => {
    const typeId = this.selectedWorkItemTypeId() ?? this.card().workItemTypeId;
    return this.workItemTypes().find((t) => t.id === typeId) ?? null;
  });

  protected readonly allowedColumns = computed(() => {
    const cols = [...this.board().columns]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position));
    const wit = this.activeWorkType();
    if (!wit || wit.allowedStatusIds.length === 0) {
      return cols;
    }
    const allowedSet = new Set(wit.allowedStatusIds);
    return cols.filter((c) => allowedSet.has(c.id));
  });

  protected readonly needsStatusTransitionForType = computed(() => {
    const allowed = this.allowedColumns();
    if (allowed.length === 0) {
      return false;
    }
    return !allowed.some((c) => c.id === this.card().columnId);
  });

  protected readonly descendantCardIds = computed<ReadonlySet<string>>(() => {
    const rootId = this.card().id;
    const cards = this.boardCards();
    const childrenByParent = new Map<string, string[]>();
    for (const c of cards) {
      if (c.isArchived || !c.parentCardId) {
        continue;
      }
      const list = childrenByParent.get(c.parentCardId) ?? [];
      list.push(c.id);
      childrenByParent.set(c.parentCardId, list);
    }

    const descendants = new Set<string>();
    const queue: string[] = [rootId];
    while (queue.length > 0) {
      const currentId = queue.shift()!;
      for (const childId of childrenByParent.get(currentId) ?? []) {
        if (!descendants.has(childId) && childId !== rootId) {
          descendants.add(childId);
          queue.push(childId);
        }
      }
    }
    return descendants;
  });

  protected readonly availableParentCards = computed(() => {
    const currentId = this.card().id;
    const descendants = this.descendantCardIds();
    return this.boardCards()
      .filter((c) => !c.isArchived && c.id !== currentId && !descendants.has(c.id))
      .sort((a, b) => {
        const levelDiff = (b.workItemTypeHierarchyLevel ?? 0) - (a.workItemTypeHierarchyLevel ?? 0);
        if (levelDiff !== 0) {
          return levelDiff;
        }
        return a.cardNumber - b.cardNumber;
      });
  });

  protected readonly showChildItemsSection = computed(
    () =>
      this.features().hierarchy && (this.isEditMode() || (this.card().childCards?.length ?? 0) > 0),
  );

  protected readonly completedChildrenCount = computed(
    () => (this.card().childCards ?? []).filter((c) => c.stage === ColumnStages.Done).length,
  );

  protected readonly priorityOptions: readonly { value: CardPriority; label: string }[] = [
    { value: CardPriorities.None, label: 'None' },
    { value: CardPriorities.Low, label: 'Low' },
    { value: CardPriorities.Medium, label: 'Medium' },
    { value: CardPriorities.High, label: 'High' },
    { value: CardPriorities.Urgent, label: 'Urgent' },
  ];

  protected readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(300)]],
    descriptionMarkdown: ['', [Validators.maxLength(20000)]],
    priority: [CardPriorities.None],
    startDate: [null as Date | null],
    dueDate: [null as Date | null],
    storyPoints: ['' as string | number | null],
    estimatedMinutes: ['' as string | number | null],
    coverColor: [''],
    recurrenceFrequency: [CardRecurrenceFrequencies.None as CardRecurrenceFrequency],
    recurrenceIntervalDays: [7, [Validators.min(1), Validators.max(3650)]],
    recurrenceIntervalUnit: [RecurrenceIntervalUnits.Weeks as RecurrenceIntervalUnit],
    recurrenceIntervalValue: [1, [Validators.min(1), Validators.max(3650)]],
    recurrenceDaysOfWeek: [0],
    recurrenceDayOfMonth: [null as number | null, [Validators.min(1), Validators.max(31)]],
    recurrenceMonthlyPattern: [RecurrenceMonthlyPatterns.DayOfMonth as RecurrenceMonthlyPattern],
    recurrenceMonthlyOrdinal: [RecurrenceMonthlyOrdinals.First as RecurrenceMonthlyOrdinal],
    recurrenceMonthlyDayType: [RecurrenceMonthlyDayTypes.Sunday as RecurrenceMonthlyDayType],
    recurrenceMode: [CardRecurrenceModes.AfterCompletion as CardRecurrenceMode],
    recurrenceRequeueImmediately: [true],
    recurrenceTargetColumnId: [null as string | null],
    recurrenceResetChecklists: [true],
    resolution: ['' as string | null],
  });

  protected readonly dueDateAnchor = toSignal(
    this.form.controls.dueDate.valueChanges.pipe(startWith(this.form.controls.dueDate.value)),
    { initialValue: this.form.controls.dueDate.value },
  );
  private readonly formValueSignal = toSignal(
    this.form.valueChanges.pipe(startWith(this.form.getRawValue())),
    { initialValue: this.form.getRawValue() },
  );

  protected readonly recurrenceValue = computed<RecurrenceRuleValue>(() => {
    this.formValueSignal();
    const raw = this.form.getRawValue();
    return {
      frequency: raw.recurrenceFrequency,
      intervalDays: raw.recurrenceIntervalDays,
      intervalUnit: raw.recurrenceIntervalUnit,
      intervalValue: raw.recurrenceIntervalValue,
      daysOfWeek: raw.recurrenceDaysOfWeek,
      dayOfMonth: raw.recurrenceDayOfMonth,
      monthlyPattern: raw.recurrenceMonthlyPattern,
      monthlyOrdinal: raw.recurrenceMonthlyOrdinal,
      monthlyDayType: raw.recurrenceMonthlyDayType,
    };
  });

  protected onRecurrenceChange(next: RecurrenceRuleValue): void {
    const wasNone =
      (this.card().recurrenceFrequency ?? CardRecurrenceFrequencies.None) ===
      CardRecurrenceFrequencies.None;
    const prevFormFreq = this.form.controls.recurrenceFrequency.value;
    this.form.patchValue({
      recurrenceFrequency: next.frequency,
      recurrenceIntervalDays: next.intervalDays,
      recurrenceIntervalUnit: next.intervalUnit,
      recurrenceIntervalValue: next.intervalValue,
      recurrenceDaysOfWeek: next.daysOfWeek,
      recurrenceDayOfMonth: next.dayOfMonth,
      recurrenceMonthlyPattern: next.monthlyPattern,
      recurrenceMonthlyOrdinal: next.monthlyOrdinal ?? RecurrenceMonthlyOrdinals.First,
      recurrenceMonthlyDayType: next.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
    });
    if (
      wasNone &&
      prevFormFreq === CardRecurrenceFrequencies.None &&
      next.frequency !== CardRecurrenceFrequencies.None
    ) {
      this.form.controls.recurrenceRequeueImmediately.setValue(true);
    }
  }

  protected get isRecurringDraft(): boolean {
    return this.form.controls.recurrenceFrequency.value !== CardRecurrenceFrequencies.None;
  }

  protected get isFixedScheduleDraft(): boolean {
    return (
      this.isRecurringDraft &&
      this.form.controls.recurrenceMode.value === CardRecurrenceModes.FixedSchedule
    );
  }

  protected recurrenceDraftPreviewLabel(): string {
    const raw = this.form.getRawValue();
    return formatRecurrenceCadence(
      raw.recurrenceFrequency,
      raw.recurrenceIntervalDays,
      raw.recurrenceIntervalUnit,
      raw.recurrenceIntervalValue,
      raw.recurrenceDaysOfWeek,
      raw.recurrenceDayOfMonth,
      raw.recurrenceMonthlyPattern,
      raw.recurrenceMonthlyOrdinal,
      raw.recurrenceMonthlyDayType,
    );
  }

  protected recurrenceDraftPreviewDetails(): string {
    const raw = this.form.getRawValue();
    return formatRecurrencePreviewDetails({
      frequency: raw.recurrenceFrequency,
      intervalDays: raw.recurrenceIntervalDays,
      unit: raw.recurrenceIntervalUnit,
      intervalValue: raw.recurrenceIntervalValue,
      daysOfWeekMask: raw.recurrenceDaysOfWeek,
      dayOfMonth: raw.recurrenceDayOfMonth,
      monthlyPattern: raw.recurrenceMonthlyPattern,
      monthlyOrdinal: raw.recurrenceMonthlyOrdinal,
      monthlyDayType: raw.recurrenceMonthlyDayType,
      dueDate: raw.dueDate,
      mode: raw.recurrenceMode,
      requeueImmediately: raw.recurrenceRequeueImmediately,
    });
  }

  protected readonly resolutionSelectOptions = computed<readonly string[]>(() => {
    const base = resolveResolutionOptions(this.board());
    const currentRes = this.card().resolution?.trim();
    if (currentRes && !base.some((o) => o.toLowerCase() === currentRes.toLowerCase())) {
      return [currentRes, ...base];
    }
    return base;
  });

  protected readonly showResolutionField = computed(
    () =>
      this.currentColumnStage() === ColumnStages.Done &&
      (this.features().promptForResolutionOnDone || Boolean(this.card().resolution)),
  );

  protected readonly resolutionBadgeTone = computed<'done' | 'warn' | 'muted'>(() =>
    resolutionTone(this.card().resolution),
  );

  protected readonly showRecurrenceSection = computed(
    () =>
      this.features().recurrence ||
      (this.card().recurrenceFrequency ?? CardRecurrenceFrequencies.None) !==
        CardRecurrenceFrequencies.None,
  );

  protected readonly recurrenceCadenceSummary = computed(() =>
    formatRecurrenceCadence(
      this.card().recurrenceFrequency ?? CardRecurrenceFrequencies.None,
      this.card().recurrenceIntervalDays,
      this.card().recurrenceIntervalUnit,
      this.card().recurrenceIntervalValue,
      this.card().recurrenceDaysOfWeek,
      this.card().recurrenceDayOfMonth,
      this.card().recurrenceMonthlyPattern,
      this.card().recurrenceMonthlyOrdinal,
      this.card().recurrenceMonthlyDayType,
    ),
  );

  protected readonly nextRequeueSummary = computed(() =>
    formatRequeueCountdown(this.card().nextRequeueAt, this.nowTickMs()),
  );

  protected readonly viewNextRecurrenceLabel = computed(() => {
    const current = this.card();
    if (
      !current.recurrenceFrequency ||
      current.recurrenceFrequency === CardRecurrenceFrequencies.None ||
      this.nextRequeueSummary() ||
      this.currentColumnStage() === ColumnStages.Done
    ) {
      return '';
    }
    const nextDate = calculateNextRecurrenceDate({
      frequency: current.recurrenceFrequency,
      intervalDays: current.recurrenceIntervalDays,
      unit: current.recurrenceIntervalUnit,
      intervalValue: current.recurrenceIntervalValue,
      daysOfWeekMask: current.recurrenceDaysOfWeek,
      dayOfMonth: current.recurrenceDayOfMonth,
      monthlyPattern: current.recurrenceMonthlyPattern,
      monthlyOrdinal: current.recurrenceMonthlyOrdinal,
      monthlyDayType: current.recurrenceMonthlyDayType,
      dueDate: current.dueDate,
      referenceDate: new Date(this.nowTickMs()),
      mode: current.recurrenceMode ?? CardRecurrenceModes.AfterCompletion,
      requeueImmediately: current.recurrenceRequeueImmediately ?? false,
    });
    return nextDate ? formatRecurrenceDateShort(nextDate) : '';
  });

  protected readonly viewDescriptionHtml = computed(() =>
    renderMarkdownPreview(this.card().descriptionMarkdown ?? '', {
      resolvedUrls: this.resolvedImageUrlMap(),
    }),
  );

  protected readonly currentColumnTitle = computed(() => {
    const colId = this.card().columnId;
    return this.board().columns.find((c) => c.id === colId)?.title ?? 'Unknown';
  });

  protected readonly currentColumnStage = computed(() => {
    const colId = this.card().columnId;
    return this.board().columns.find((c) => c.id === colId)?.stage ?? null;
  });

  protected readonly columnAgeLabel = computed(() =>
    formatColumnAgeLong(this.card(), this.nowTickMs()),
  );

  protected readonly columnAgeTooltip = computed(() =>
    formatColumnAgeTooltip(this.card(), this.currentColumnTitle(), this.nowTickMs()),
  );

  protected readonly columnAgeSeverity = computed(() =>
    getColumnAgeSeverity(this.card(), this.currentColumnStage(), this.nowTickMs()),
  );

  protected readonly assignedLabels = computed(() => {
    const idSet = new Set(this.card().labelIds);
    return this.board().labels.filter((l) => idSet.has(l.id));
  });

  protected readonly isOverdue = computed(() => {
    const card = this.card();
    if (!card.dueDate) {
      return false;
    }
    const col = this.board().columns.find((c) => c.id === card.columnId);
    if (col?.stage === 2) {
      return false;
    }
    return isIsoDateOverdue(card.dueDate, this.nowTickMs());
  });

  protected readonly customFieldViewItems = computed(() => {
    const fields = this.board().customFields;
    const values = this.card().customFieldValues;
    const items: {
      id: string;
      name: string;
      display: string;
      isUrl: boolean;
      isCheckbox: boolean;
      boolValue: boolean | null;
      isDate: boolean;
      rawDate: string | null;
    }[] = [];

    for (const field of fields) {
      const existing = values.find((v) => v.customFieldId === field.id);
      if (!existing) {
        continue;
      }
      switch (field.fieldType) {
        case CustomFieldTypes.Number:
          if (existing.numberValue !== null) {
            items.push({
              id: field.id,
              name: field.name,
              display: String(existing.numberValue),
              isUrl: false,
              isCheckbox: false,
              boolValue: null,
              isDate: false,
              rawDate: null,
            });
          }
          break;
        case CustomFieldTypes.Date:
          if (existing.dateValue) {
            items.push({
              id: field.id,
              name: field.name,
              display: existing.dateValue.slice(0, 10),
              isUrl: false,
              isCheckbox: false,
              boolValue: null,
              isDate: true,
              rawDate: existing.dateValue,
            });
          }
          break;
        case CustomFieldTypes.Checkbox:
          if (existing.boolValue !== null) {
            items.push({
              id: field.id,
              name: field.name,
              display: existing.boolValue ? 'Yes' : 'No',
              isUrl: false,
              isCheckbox: true,
              boolValue: existing.boolValue,
              isDate: false,
              rawDate: null,
            });
          }
          break;
        case CustomFieldTypes.Url:
          if (existing.textValue?.trim()) {
            const url = existing.textValue.trim();
            items.push({
              id: field.id,
              name: field.name,
              display: url,
              isUrl: isSafeHttpUrl(url),
              isCheckbox: false,
              boolValue: null,
              isDate: false,
              rawDate: null,
            });
          }
          break;
        default:
          if (existing.textValue?.trim()) {
            items.push({
              id: field.id,
              name: field.name,
              display: existing.textValue.trim(),
              isUrl: false,
              isCheckbox: false,
              boolValue: null,
              isDate: false,
              rawDate: null,
            });
          }
          break;
      }
    }

    return items;
  });

  protected readonly currentUserId = computed(() => this.authService.currentUser()?.id ?? '');
  protected readonly isBoardOwner = computed(() => this.board().role === BoardRoles.Owner);

  protected readonly runningEntry = computed(
    () =>
      this.card().timeEntries.find((t) => !t.endedAt && t.userId === this.currentUserId()) ?? null,
  );

  protected readonly runningElapsedFormatted = computed(() => {
    const running = this.runningEntry();
    if (!running) {
      return '';
    }
    const elapsed = Math.max(
      0,
      Math.floor((this.nowTickMs() - new Date(running.startedAt).getTime()) / 1000),
    );
    return formatDurationSeconds(elapsed);
  });

  protected readonly totalTrackedSecondsLive = computed(() => {
    const current = this.card();
    let total = current.totalTrackedSeconds;
    const running = this.runningEntry();
    if (running) {
      const serverElapsed = Math.max(0, running.durationSeconds);
      const clientElapsed = Math.max(
        0,
        Math.floor((this.nowTickMs() - new Date(running.startedAt).getTime()) / 1000),
      );
      total = Math.max(0, total - serverElapsed + clientElapsed);
    }
    return total;
  });

  protected readonly totalTrackedFormatted = computed(() =>
    formatDurationSeconds(this.totalTrackedSecondsLive()),
  );

  protected readonly estimateBurnPercent = computed<number | null>(() => {
    const est = this.card().estimatedMinutes;
    if (est === null || est === undefined || est <= 0) {
      return null;
    }
    return Math.round((this.totalTrackedSecondsLive() / (est * 60)) * 100);
  });

  protected readonly navigableCards = computed<readonly CardSummaryDto[]>(() => {
    const source = this.boardCards().length > 0 ? this.boardCards() : this.board().cards;
    return source.filter((c) => !c.isArchived);
  });

  protected readonly currentNavIndex = computed(() =>
    this.navigableCards().findIndex((c) => c.id === this.card().id),
  );

  protected readonly previousNavCard = computed<CardSummaryDto | null>(() => {
    const idx = this.currentNavIndex();
    if (idx <= 0) {
      return null;
    }
    return this.navigableCards()[idx - 1] ?? null;
  });

  protected readonly nextNavCard = computed<CardSummaryDto | null>(() => {
    const idx = this.currentNavIndex();
    const list = this.navigableCards();
    if (idx < 0 || idx + 1 >= list.length) {
      return null;
    }
    return list[idx + 1] ?? null;
  });

  protected readonly customFieldsDirty = computed(() => {
    const fields = this.board().customFields;
    if (fields.length === 0) {
      return false;
    }
    const drafts = this.fieldDrafts();
    const baseline = this.syncedFieldDrafts();
    for (const field of fields) {
      const d = drafts[field.id];
      if (!d) {
        continue;
      }
      const b = baseline[field.id];
      switch (field.fieldType) {
        case CustomFieldTypes.Number: {
          const dTrim = d.numberValue.trim();
          const bTrim = (b?.numberValue ?? '').trim();
          const dNum = dTrim === '' ? null : Number(dTrim);
          const bNum = bTrim === '' ? null : Number(bTrim);
          const normalizedDraft = dNum !== null && !Number.isNaN(dNum) ? dNum : null;
          const normalizedBase = bNum !== null && !Number.isNaN(bNum) ? bNum : null;
          if (normalizedDraft !== normalizedBase) {
            return true;
          }
          break;
        }
        case CustomFieldTypes.Date: {
          const draftDate = toMiddayUtcIso(d.dateValue);
          const baseDate = toMiddayUtcIso(b?.dateValue ?? null);
          if (draftDate !== baseDate) {
            return true;
          }
          break;
        }
        case CustomFieldTypes.Checkbox: {
          if ((d.boolValue ?? null) !== (b?.boolValue ?? null)) {
            return true;
          }
          break;
        }
        default: {
          const draftText = d.textValue.trim() || null;
          const baseText = b?.textValue?.trim() || null;
          if (draftText !== baseText) {
            return true;
          }
          break;
        }
      }
    }
    return false;
  });

  protected readonly hasUnsavedDetails = computed(() => {
    if (!this.isEditMode()) {
      return false;
    }
    return (
      this.formDirty() ||
      !sameStringSet(this.selectedLabelIds(), this.syncedLabelIds()) ||
      !sameStringSet(this.selectedAssigneeIds(), this.syncedAssigneeIds()) ||
      (this.selectedWorkItemTypeId() ?? null) !== (this.syncedWorkItemTypeId() ?? null) ||
      (this.selectedParentCardId() ?? null) !== (this.syncedParentCardId() ?? null) ||
      this.customFieldsDirty()
    );
  });

  protected readonly hasUnsavedChanges = computed(
    () =>
      this.hasUnsavedDetails() ||
      this.newCommentBody().trim().length > 0 ||
      (this.editingCommentId() !== null && this.editingCommentBody().trim().length > 0),
  );

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.formDirty.set(this.form.dirty);
    });

    effect((onCleanup) => {
      const intervalMs = this.runningEntry() ? 1000 : 60000;
      this.nowTickMs.set(Date.now());
      const tickId = setInterval(() => {
        this.nowTickMs.set(Date.now());
      }, intervalMs);
      onCleanup(() => clearInterval(tickId));
    });

    this.destroyRef.onDestroy(() => {
      if (this.draftSaveTimerId !== null) {
        clearTimeout(this.draftSaveTimerId);
        this.draftSaveTimerId = null;
      }
      if (this.previouslyFocusedEl && this.previouslyFocusedEl.isConnected) {
        try {
          this.previouslyFocusedEl.focus();
        } catch {
          // Ignore focus restore errors
        }
      }
    });

    effect(() => {
      const current = this.card();
      const customFields = untracked(() => this.board().customFields);
      const isNewCard = current.id !== this.lastCardId;
      if (isNewCard) {
        this.lastCardId = current.id;
        this.extraActivities.set([]);
        this.loadingOlderActivities.set(false);
        this.editModeEnabled.set(false);
        this.remoteUpdatePending.set(false);
        this.allowNextCardSync = false;
        this.suppressNextRemoteBanner = false;
        this.newChildTitle.set('');
        this.newChildWorkItemTypeId.set(untracked(() => this.pickDefaultChildWorkTypeId(current)));
        this.newCommentBody.set('');
        this.editingCommentId.set(null);
        this.editingCommentBody.set('');
        this.editingTimeEntryId.set(null);
        this.editTimeEntryMinutes.set('');
        this.editTimeEntryNote.set('');
        this.editingChecklistItemId.set(null);
        this.syncFormFromCard(current, customFields);
        const saved = readCardLocalDraft(current.id);
        const hasDiff =
          saved !== null &&
          (saved.title !== current.title ||
            saved.descriptionMarkdown !== (current.descriptionMarkdown ?? '') ||
            saved.newCommentBody.trim().length > 0);
        this.restoredDraft.set(hasDiff ? saved : null);
      } else {
        const editing = untracked(() => this.isEditMode());
        const dirty = untracked(() => this.hasUnsavedDetails());
        if (!this.allowNextCardSync && editing && dirty) {
          if (!this.suppressNextRemoteBanner) {
            this.remoteUpdatePending.set(true);
          }
          this.suppressNextRemoteBanner = false;
        } else {
          this.allowNextCardSync = false;
          this.suppressNextRemoteBanner = false;
          this.remoteUpdatePending.set(false);
          this.extraActivities.set([]);
          this.syncFormFromCard(current, customFields);
        }
      }
      this.errorMessage.set(null);
      this.loadImageThumbnails(current);
    });

    effect(() => {
      if (!this.canEdit()) {
        return;
      }
      const cardId = this.card().id;
      const editing = this.isEditMode();
      const formDirty = this.formDirty();
      this.formValueSignal();
      const comment = this.newCommentBody();
      if (this.draftSaveTimerId !== null) {
        clearTimeout(this.draftSaveTimerId);
        this.draftSaveTimerId = null;
      }
      if (!cardId) {
        return;
      }
      const hasDraftContent = (editing && formDirty) || comment.trim().length > 0;
      if (!hasDraftContent) {
        return;
      }
      const raw = this.form.getRawValue();
      this.draftSaveTimerId = setTimeout(() => {
        writeCardLocalDraft(cardId, {
          title: raw.title,
          descriptionMarkdown: raw.descriptionMarkdown,
          newCommentBody: comment,
          savedAt: Date.now(),
        });
      }, 250);
    });
  }

  private syncFormFromCard(
    current: CardDetailDto,
    customFields: BoardDetailDto['customFields'],
  ): void {
    const rawFreq = current.recurrenceFrequency ?? CardRecurrenceFrequencies.None;
    const isLegacyCustomDays = rawFreq === CardRecurrenceFrequencies.CustomDays;
    this.form.reset(
      {
        title: current.title,
        descriptionMarkdown: current.descriptionMarkdown ?? '',
        priority: current.priority,
        startDate: fromIsoDateString(current.startDate),
        dueDate: fromIsoDateString(current.dueDate),
        storyPoints: current.storyPoints !== null ? String(current.storyPoints) : '',
        estimatedMinutes:
          current.estimatedMinutes !== null && current.estimatedMinutes !== undefined
            ? String(current.estimatedMinutes)
            : '',
        coverColor: current.coverColor ?? '',
        recurrenceFrequency: isLegacyCustomDays ? CardRecurrenceFrequencies.Custom : rawFreq,
        recurrenceIntervalDays: current.recurrenceIntervalDays ?? 7,
        recurrenceIntervalUnit: isLegacyCustomDays
          ? RecurrenceIntervalUnits.Days
          : (current.recurrenceIntervalUnit ?? RecurrenceIntervalUnits.Weeks),
        recurrenceIntervalValue: isLegacyCustomDays
          ? (current.recurrenceIntervalDays ?? 7)
          : (current.recurrenceIntervalValue ?? 1),
        recurrenceDaysOfWeek: current.recurrenceDaysOfWeek ?? 0,
        recurrenceDayOfMonth: current.recurrenceDayOfMonth ?? null,
        recurrenceMonthlyPattern:
          current.recurrenceMonthlyPattern ?? RecurrenceMonthlyPatterns.DayOfMonth,
        recurrenceMonthlyOrdinal:
          current.recurrenceMonthlyOrdinal ?? RecurrenceMonthlyOrdinals.First,
        recurrenceMonthlyDayType:
          current.recurrenceMonthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
        recurrenceMode:
          rawFreq === CardRecurrenceFrequencies.None
            ? CardRecurrenceModes.AfterCompletion
            : (current.recurrenceMode ?? CardRecurrenceModes.AfterCompletion),
        recurrenceRequeueImmediately:
          rawFreq === CardRecurrenceFrequencies.None
            ? true
            : (current.recurrenceRequeueImmediately ?? false),
        recurrenceTargetColumnId: current.recurrenceTargetColumnId ?? null,
        recurrenceResetChecklists: current.recurrenceResetChecklists ?? true,
        resolution: current.resolution ?? '',
      },
      { emitEvent: false },
    );
    if (this.canEdit()) {
      this.form.enable({ emitEvent: false });
    } else {
      this.form.disable({ emitEvent: false });
    }
    this.formDirty.set(false);
    const labelIds = [...current.labelIds];
    const assigneeIds = current.assignees.map((a) => a.userId);
    const witId = current.workItemTypeId ?? null;
    const parentId = current.parentCardId ?? null;
    this.selectedLabelIds.set(labelIds);
    this.syncedLabelIds.set([...labelIds]);
    this.selectedAssigneeIds.set(assigneeIds);
    this.syncedAssigneeIds.set([...assigneeIds]);
    this.selectedWorkItemTypeId.set(witId);
    this.syncedWorkItemTypeId.set(witId);
    this.selectedParentCardId.set(parentId);
    this.syncedParentCardId.set(parentId);
    const drafts: Record<string, CustomFieldDraft> = {};
    const baselineDrafts: Record<string, CustomFieldDraft> = {};
    for (const field of customFields) {
      const existing = current.customFieldValues.find((v) => v.customFieldId === field.id);
      const snapshot: CustomFieldDraft = {
        textValue: existing?.textValue ?? '',
        numberValue: existing && existing.numberValue !== null ? String(existing.numberValue) : '',
        dateValue: fromIsoDateString(existing?.dateValue),
        boolValue: existing?.boolValue ?? null,
      };
      drafts[field.id] = { ...snapshot };
      baselineDrafts[field.id] = { ...snapshot };
    }
    this.fieldDrafts.set(drafts);
    this.syncedFieldDrafts.set(baselineDrafts);
  }

  protected onEscapeKey(event?: Event): void {
    if (
      event?.defaultPrevented ||
      this.dialog.openDialogs.length > 0 ||
      document.querySelector(
        '.mat-datepicker-popup, .mat-datepicker-dialog, .mat-mdc-select-panel, .mat-mdc-menu-panel, .mat-mdc-autocomplete-panel',
      )
    ) {
      return;
    }
    this.requestClose();
  }

  protected requestClose(onConfirmed?: () => void): void {
    const proceed = () => {
      clearCardLocalDraft(this.card().id);
      this.restoredDraft.set(null);
      if (onConfirmed) {
        onConfirmed();
      } else {
        this.closed.emit();
      }
    };

    if (!this.hasUnsavedChanges()) {
      proceed();
      return;
    }

    const ref = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Discard unsaved changes?`,
        message: `You have unsaved edits on ${this.card().cardKey}. Discard them and leave?`,
        confirmText: 'Discard',
        isDestructive: true,
      },
    });
    if (!ref) {
      proceed();
      return;
    }
    ref.afterClosed().subscribe((confirmed) => {
      if (confirmed) {
        proceed();
      }
    });
  }

  protected navigateToAdjacentCard(target: CardSummaryDto | null): void {
    if (!target) {
      return;
    }
    this.requestClose(() => {
      this.openLinkedCard.emit(target.cardKey);
    });
  }

  protected restoreLocalDraft(): void {
    const draft = this.restoredDraft();
    if (!draft || !this.canEdit()) {
      return;
    }
    const current = this.card();
    const hasDetailsDiff =
      draft.title !== current.title ||
      draft.descriptionMarkdown !== (current.descriptionMarkdown ?? '');
    if (hasDetailsDiff) {
      this.editModeEnabled.set(true);
      this.form.patchValue({
        title: draft.title,
        descriptionMarkdown: draft.descriptionMarkdown,
      });
      this.form.markAsDirty();
      this.formDirty.set(true);
    }
    if (draft.newCommentBody.trim().length > 0) {
      this.newCommentBody.set(draft.newCommentBody);
    }
    this.restoredDraft.set(null);
  }

  protected discardLocalDraft(): void {
    clearCardLocalDraft(this.card().id);
    this.restoredDraft.set(null);
  }

  protected reloadLatestFromRemote(): void {
    this.allowNextCardSync = true;
    this.remoteUpdatePending.set(false);
    this.syncFormFromCard(this.card(), this.board().customFields);
    clearCardLocalDraft(this.card().id);
  }

  protected dismissRemoteUpdateBanner(): void {
    this.remoteUpdatePending.set(false);
  }

  protected toggleExpanded(): void {
    const next = !this.isExpanded();
    this.isExpanded.set(next);
    writeStoredExpandedPreference(next);
  }

  protected toggleEditMode(): void {
    if (!this.canEdit()) {
      return;
    }
    this.editModeEnabled.update((v) => !v);
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_META[priority]?.label ?? 'None';
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_META[priority]?.color ?? '#94a3b8';
  }

  protected priorityIcon(priority: CardPriority): string {
    return PRIORITY_META[priority]?.icon ?? 'remove';
  }

  protected activityVisual(type: CardActivityType): {
    icon: string;
    label: string;
    tone: 'primary' | 'success' | 'warning' | 'tertiary' | 'neutral';
  } {
    switch (type) {
      case CardActivityTypes.Created:
        return { icon: 'add_circle', label: 'Created', tone: 'primary' };
      case CardActivityTypes.Updated:
        return { icon: 'edit', label: 'Updated', tone: 'neutral' };
      case CardActivityTypes.Moved:
        return { icon: 'swap_horiz', label: 'Moved', tone: 'primary' };
      case CardActivityTypes.Archived:
        return { icon: 'archive', label: 'Archived', tone: 'warning' };
      case CardActivityTypes.Restored:
        return { icon: 'unarchive', label: 'Restored', tone: 'success' };
      case CardActivityTypes.Commented:
        return { icon: 'chat_bubble', label: 'Commented', tone: 'tertiary' };
      case CardActivityTypes.Assigned:
        return { icon: 'person_add', label: 'Assigned', tone: 'primary' };
      case CardActivityTypes.Unassigned:
        return { icon: 'person_remove', label: 'Unassigned', tone: 'neutral' };
      case CardActivityTypes.ChecklistCompleted:
        return { icon: 'task_alt', label: 'Checklist', tone: 'success' };
      case CardActivityTypes.LabelChanged:
        return { icon: 'label', label: 'Labels', tone: 'tertiary' };
      case CardActivityTypes.AttachmentAdded:
        return { icon: 'attach_file', label: 'Attached', tone: 'primary' };
      case CardActivityTypes.AttachmentDeleted:
        return { icon: 'delete_outline', label: 'Removed file', tone: 'warning' };
      case CardActivityTypes.LinkAdded:
        return { icon: 'link', label: 'Linked', tone: 'primary' };
      case CardActivityTypes.LinkRemoved:
        return { icon: 'link_off', label: 'Unlinked', tone: 'warning' };
      case CardActivityTypes.MemberAdded:
        return { icon: 'group_add', label: 'Member', tone: 'primary' };
      case CardActivityTypes.MemberRemoved:
        return { icon: 'person_off', label: 'Removed', tone: 'neutral' };
      case CardActivityTypes.CustomFieldUpdated:
        return { icon: 'tune', label: 'Field updated', tone: 'neutral' };
      case CardActivityTypes.TimeLogged:
        return { icon: 'schedule', label: 'Time logged', tone: 'success' };
      case CardActivityTypes.AutomationApplied:
        return { icon: 'bolt', label: 'Automation', tone: 'warning' };
      case CardActivityTypes.RecurringCreated:
        return { icon: 'repeat', label: 'Recurring', tone: 'tertiary' };
      case CardActivityTypes.Requeued:
        return { icon: 'autorenew', label: 'Requeued', tone: 'primary' };
      case CardActivityTypes.Flagged:
        return { icon: 'flag', label: 'Flagged', tone: 'warning' };
      case CardActivityTypes.Unflagged:
        return { icon: 'outlined_flag', label: 'Unflagged', tone: 'neutral' };
      default:
        return { icon: 'history', label: 'Activity', tone: 'neutral' };
    }
  }

  protected activitySummaryLines(summary: string): string[] {
    return summary
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter((line) => line.length > 0);
  }

  protected isDiffExpanded(activityId: string, idx: number): boolean {
    return this.expandedDiffKeys().has(`${activityId}:${idx}`);
  }

  protected toggleDiffExpanded(activityId: string, idx: number): void {
    const key = `${activityId}:${idx}`;
    this.expandedDiffKeys.update((prev) => {
      const next = new Set(prev);
      if (next.has(key)) {
        next.delete(key);
      } else {
        next.add(key);
      }
      return next;
    });
  }

  protected isLongTextChange(change: CardActivityChangeDto): boolean {
    return (
      (change.oldValue?.length ?? 0) > 180 ||
      (change.newValue?.length ?? 0) > 180 ||
      (change.oldValue?.split('\n').length ?? 0) > 4 ||
      (change.newValue?.split('\n').length ?? 0) > 4
    );
  }

  protected copyPermalink(): void {
    if (typeof window === 'undefined') {
      return;
    }
    const url = `${window.location.origin}/boards/${this.board().id}/cards/${this.card().cardKey}`;
    void navigator.clipboard?.writeText(url);
    this.snackBar.open(`Copied permalink for ${this.card().cardKey}`, 'Close', {
      duration: 2500,
    });
  }

  protected onColumnChange(targetColumnId: string, selectRef?: MatSelect): void {
    const current = this.card();
    if (!this.canEdit() || targetColumnId === current.columnId) {
      return;
    }

    const currentBoard = this.board();
    const targetCol = currentBoard.columns.find((c) => c.id === targetColumnId);
    const shouldPrompt =
      this.features().promptForResolutionOnDone &&
      this.currentColumnStage() !== ColumnStages.Done &&
      targetCol?.stage === ColumnStages.Done;

    if (shouldPrompt) {
      if (selectRef) {
        selectRef.value = current.columnId;
      }
      const candidates = this.boardCards().length > 0 ? this.boardCards() : currentBoard.cards;
      const dialogRef = this.dialog.open<
        CardResolutionDialogComponent,
        CardResolutionDialogData,
        CardResolutionDialogResult | undefined
      >(CardResolutionDialogComponent, {
        width: '480px',
        maxWidth: '94vw',
        data: {
          cardKey: current.cardKey,
          cardTitle: current.title,
          targetColumnTitle: targetCol?.title ?? 'Done',
          resolutionOptions: resolveResolutionOptions(currentBoard),
          candidateCards: candidates,
          currentCardId: current.id,
          initialResolution: current.resolution ?? null,
        },
      });
      dialogRef.afterClosed().subscribe((res) => {
        if (!res) {
          return;
        }
        this.executeMoveToColumn(targetColumnId, res);
      });
      return;
    }

    this.executeMoveToColumn(targetColumnId);
  }

  private executeMoveToColumn(
    targetColumnId: string,
    resolutionResult?: CardResolutionDialogResult,
  ): void {
    const current = this.card();
    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.cardService
      .moveCard(this.board().id, current.id, {
        targetColumnId,
        targetSwimlaneId: current.swimlaneId,
        ...(resolutionResult
          ? {
              resolution: resolutionResult.resolution,
              closingCommentMarkdown: resolutionResult.closingCommentMarkdown,
              duplicateOfCardId: resolutionResult.duplicateOfCardId,
            }
          : {}),
      })
      .subscribe({
        next: (moved) => {
          this.busySubAction.set(false);
          this.cardMoved.emit(moved);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to move card.'));
        },
      });
  }

  protected toggleLabel(labelId: string): void {
    this.setLabelSelected(labelId, !this.selectedLabelIds().includes(labelId));
  }

  protected setLabelSelected(labelId: string, selected: boolean): void {
    if (!this.canEdit()) {
      return;
    }
    this.selectedLabelIds.update((ids) => {
      const exists = ids.includes(labelId);
      if (selected && !exists) {
        return [...ids, labelId];
      }
      if (!selected && exists) {
        return ids.filter((id) => id !== labelId);
      }
      return ids;
    });
  }

  protected toggleAssignee(userId: string): void {
    this.setAssigneeSelected(userId, !this.selectedAssigneeIds().includes(userId));
  }

  protected setAssigneeSelected(userId: string, selected: boolean): void {
    if (!this.canEdit()) {
      return;
    }
    this.selectedAssigneeIds.update((ids) => {
      const exists = ids.includes(userId);
      if (selected && !exists) {
        return [...ids, userId];
      }
      if (!selected && exists) {
        return ids.filter((id) => id !== userId);
      }
      return ids;
    });
  }

  protected selectCoverColor(color: string): void {
    if (!this.canEdit()) {
      return;
    }
    const current = this.form.controls.coverColor.value;
    this.form.controls.coverColor.setValue(current === color ? '' : color);
  }

  protected saveCard(): void {
    if (!this.canEdit() || this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const storyRaw =
      raw.storyPoints === null || raw.storyPoints === undefined
        ? ''
        : String(raw.storyPoints).trim();
    const storyPoints = storyRaw ? Number(storyRaw) : null;
    if (storyPoints !== null && (Number.isNaN(storyPoints) || storyPoints < 0)) {
      this.errorMessage.set('Effort / story points must be 0 or greater.');
      return;
    }

    const estRaw =
      raw.estimatedMinutes === null || raw.estimatedMinutes === undefined
        ? ''
        : String(raw.estimatedMinutes).trim();
    const estimatedMinutes = estRaw ? Number(estRaw) : null;
    if (
      estimatedMinutes !== null &&
      (Number.isNaN(estimatedMinutes) ||
        estimatedMinutes < 0 ||
        !Number.isInteger(estimatedMinutes))
    ) {
      this.errorMessage.set('Estimated minutes must be a whole number 0 or greater.');
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    const current = this.card();
    const estChanged = estimatedMinutes !== (current.estimatedMinutes ?? null);
    const chosenTypeId = this.selectedWorkItemTypeId();
    const chosenParentId = this.selectedParentCardId();
    const typeChanged = Boolean(chosenTypeId && chosenTypeId !== current.workItemTypeId);
    const parentChanged = chosenParentId !== (current.parentCardId ?? null);

    const rawInterval = Number(raw.recurrenceIntervalDays);
    const intervalDays =
      Number.isFinite(rawInterval) && rawInterval >= 1
        ? Math.min(3650, Math.round(rawInterval))
        : 7;

    const rawUnitVal = Number(raw.recurrenceIntervalValue);
    const intervalValue =
      Number.isFinite(rawUnitVal) && rawUnitVal >= 1 ? Math.min(3650, Math.round(rawUnitVal)) : 1;

    const rawDom =
      raw.recurrenceDayOfMonth === null || raw.recurrenceDayOfMonth === undefined
        ? null
        : Number(raw.recurrenceDayOfMonth);
    const dayOfMonth =
      rawDom !== null && Number.isFinite(rawDom)
        ? Math.min(31, Math.max(1, Math.round(rawDom)))
        : null;

    const updatePayload = {
      title: raw.title.trim(),
      descriptionMarkdown: raw.descriptionMarkdown.trim() || null,
      priority: raw.priority,
      startDate: toMiddayUtcIso(raw.startDate),
      dueDate: toMiddayUtcIso(raw.dueDate),
      storyPoints,
      coverColor: raw.coverColor || null,
      labelIds: this.selectedLabelIds(),
      assigneeIds: this.selectedAssigneeIds(),
      recurrenceFrequency: raw.recurrenceFrequency,
      recurrenceIntervalDays: intervalDays,
      recurrenceIntervalUnit: raw.recurrenceIntervalUnit,
      recurrenceIntervalValue: intervalValue,
      recurrenceDaysOfWeek: raw.recurrenceDaysOfWeek,
      recurrenceDayOfMonth:
        raw.recurrenceMonthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth ? dayOfMonth : null,
      recurrenceMonthlyPattern: raw.recurrenceMonthlyPattern,
      recurrenceMonthlyOrdinal:
        raw.recurrenceMonthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
          ? raw.recurrenceMonthlyOrdinal
          : null,
      recurrenceMonthlyDayType:
        raw.recurrenceMonthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
          ? raw.recurrenceMonthlyDayType
          : null,
      recurrenceMode: raw.recurrenceMode,
      recurrenceRequeueImmediately: raw.recurrenceRequeueImmediately,
      recurrenceTargetColumnId: raw.recurrenceTargetColumnId || null,
      recurrenceResetChecklists: raw.recurrenceResetChecklists,
      ...(this.showResolutionField()
        ? { resolution: raw.resolution?.trim() || null, updateResolution: true }
        : {}),
      ...(estChanged ? { estimatedMinutes, updateEstimatedMinutes: true } : {}),
      ...(typeChanged ? { workItemTypeId: chosenTypeId } : {}),
      ...(parentChanged
        ? chosenParentId
          ? { parentCardId: chosenParentId }
          : { clearParentCard: true }
        : {}),
    };

    const allowedCols = this.allowedColumns();
    const transitionCol =
      typeChanged && allowedCols.length > 0 && !allowedCols.some((c) => c.id === current.columnId)
        ? allowedCols[0]
        : null;

    const baseSave$ = transitionCol
      ? this.cardService
          .moveCard(this.board().id, current.id, {
            targetColumnId: transitionCol.id,
            targetSwimlaneId: current.swimlaneId,
          })
          .pipe(
            switchMap(() =>
              this.cardService.updateCard(this.board().id, current.id, updatePayload),
            ),
          )
      : this.cardService.updateCard(this.board().id, current.id, updatePayload);

    const shouldPersistFields = this.customFieldsDirty() && this.board().customFields.length > 0;
    const save$ = shouldPersistFields
      ? baseSave$.pipe(
          switchMap((updated) =>
            this.customFieldService
              .setCardValues(this.board().id, updated.id, {
                values: this.buildCustomFieldValuesPayload(),
              })
              .pipe(switchMap(() => this.cardService.getCard(this.board().id, updated.id))),
          ),
        )
      : baseSave$;

    save$.subscribe({
      next: (updated) => {
        this.allowNextCardSync = true;
        this.saving.set(false);
        this.remoteUpdatePending.set(false);
        this.restoredDraft.set(null);
        clearCardLocalDraft(updated.id);
        this.cardUpdated.emit(updated);
        this.snackBar.open(`Saved ${updated.cardKey}`, 'Close', { duration: 2000 });
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to update card.'));
      },
    });
  }

  protected toggleFlag(): void {
    const current = this.card();
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const nextIsFlagged = !current.isFlagged;
    const ref = this.dialog.open<
      CardFlagDialogComponent,
      CardFlagDialogData,
      CardFlagDialogResult | undefined
    >(CardFlagDialogComponent, {
      width: '460px',
      maxWidth: '94vw',
      data: {
        mode: nextIsFlagged ? 'flag' : 'unflag',
        cardKey: current.cardKey,
        cardTitle: current.title,
        existingFlagNote: current.flagNote ?? null,
      },
    });

    ref.afterClosed().subscribe((result) => {
      if (result === undefined) {
        return;
      }

      this.busySubAction.set(true);
      this.errorMessage.set(null);
      this.cardService
        .setCardFlag(this.board().id, current.id, {
          isFlagged: nextIsFlagged,
          noteMarkdown: result.noteMarkdown,
        })
        .subscribe({
          next: (updated) => {
            this.busySubAction.set(false);
            this.cardUpdated.emit(updated);
            this.snackBar.open(
              nextIsFlagged ? `Flagged ${current.cardKey}` : `Removed flag from ${current.cardKey}`,
              'Close',
              { duration: 2500 },
            );
          },
          error: (err) => {
            this.busySubAction.set(false);
            this.errorMessage.set(apiErrorMessage(err, 'Unable to update card flag.'));
          },
        });
    });
  }

  protected requeueNow(): void {
    const current = this.card();
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.cardService.requeueCard(this.board().id, current.id).subscribe({
      next: (created) => {
        this.busySubAction.set(false);
        this.cardUpdated.emit(created);
        this.snackBar.open(`Requeued ${current.cardKey} as ${created.cardKey}`, 'Close', {
          duration: 3000,
        });
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to requeue card.'));
      },
    });
  }

  protected addChildWorkItem(): void {
    const title = this.newChildTitle().trim();
    if (!this.canEdit() || !title || this.busySubAction()) {
      return;
    }

    const types = this.workItemTypes();
    const chosenTypeId =
      this.newChildWorkItemTypeId() ?? this.pickDefaultChildWorkTypeId(this.card());
    const childType = types.find((t) => t.id === chosenTypeId) ?? types[0] ?? null;
    const orderedCols = [...this.board().columns]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position));
    const openCols = orderedCols.filter((c) => c.stage !== ColumnStages.Done);
    const candidateCols = openCols.length > 0 ? openCols : orderedCols;
    const targetCol =
      candidateCols.find(
        (c) =>
          !childType ||
          childType.allowedStatusIds.length === 0 ||
          childType.allowedStatusIds.includes(c.id),
      ) ?? candidateCols[0];
    if (!targetCol) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .createCard(this.board().id, {
        columnId: targetCol.id,
        title,
        workItemTypeId: childType?.id ?? null,
        parentCardId: this.card().id,
      })
      .subscribe({
        next: () => {
          this.newChildTitle.set('');
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create child work item.'));
        },
      });
  }

  private pickDefaultChildWorkTypeId(current: CardDetailDto): string | null {
    return pickDefaultWorkItemTypeForParent(this.workItemTypes(), current)?.id ?? null;
  }

  protected addChecklist(): void {
    const title = this.newChecklistTitle().trim();
    if (!this.canEdit() || !title || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.createChecklist(this.board().id, this.card().id, { title }).subscribe({
      next: () => {
        this.newChecklistTitle.set('');
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to create checklist.'));
      },
    });
  }

  protected deleteChecklist(checklist: CardChecklistDto): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.deleteChecklist(this.board().id, this.card().id, checklist.id).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete checklist.'));
      },
    });
  }

  protected setItemDraft(checklistId: string, value: string): void {
    this.newItemDrafts.update((drafts) => ({ ...drafts, [checklistId]: value }));
  }

  protected addChecklistItem(checklistId: string): void {
    const title = (this.newItemDrafts()[checklistId] ?? '').trim();
    if (!this.canEdit() || !title || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .createChecklistItem(this.board().id, this.card().id, checklistId, { title })
      .subscribe({
        next: () => {
          this.setItemDraft(checklistId, '');
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to add checklist item.'));
        },
      });
  }

  protected toggleChecklistItem(checklistId: string, item: CardChecklistItemDto): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .updateChecklistItem(this.board().id, this.card().id, checklistId, item.id, {
        title: item.title,
        isCompleted: !item.isCompleted,
        dueDate: item.dueDate,
        assigneeId: item.assigneeId,
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update checklist item.'));
        },
      });
  }

  protected deleteChecklistItem(checklistId: string, itemId: string): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .deleteChecklistItem(this.board().id, this.card().id, checklistId, itemId)
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete checklist item.'));
        },
      });
  }

  protected startEditChecklistItem(item: CardChecklistItemDto): void {
    if (!this.isEditMode()) {
      return;
    }
    this.editingChecklistItemId.set(item.id);
    this.editingChecklistItemTitle.set(item.title);
    this.editingChecklistItemDueDate.set(fromIsoDateString(item.dueDate));
    this.editingChecklistItemAssigneeId.set(item.assigneeId);
  }

  protected cancelEditChecklistItem(): void {
    this.editingChecklistItemId.set(null);
    this.editingChecklistItemTitle.set('');
    this.editingChecklistItemDueDate.set(null);
    this.editingChecklistItemAssigneeId.set(null);
  }

  protected saveEditChecklistItem(checklistId: string, item: CardChecklistItemDto): void {
    const title = this.editingChecklistItemTitle().trim();
    if (!this.isEditMode() || !title || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.cardService
      .updateChecklistItem(this.board().id, this.card().id, checklistId, item.id, {
        title,
        isCompleted: item.isCompleted,
        dueDate: toMiddayUtcIso(this.editingChecklistItemDueDate()),
        assigneeId: this.editingChecklistItemAssigneeId() || null,
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.cancelEditChecklistItem();
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update checklist item.'));
        },
      });
  }

  protected checklistProgress(checklist: CardChecklistDto): number {
    if (checklist.items.length === 0) {
      return 0;
    }
    const done = checklist.items.filter((i) => i.isCompleted).length;
    return Math.round((done / checklist.items.length) * 100);
  }

  protected checklistCompletedCount(checklist: CardChecklistDto): number {
    return checklist.items.filter((i) => i.isCompleted).length;
  }

  protected postComment(): void {
    const bodyMarkdown = this.newCommentBody().trim();
    if (!this.canEdit() || !bodyMarkdown || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.createComment(this.board().id, this.card().id, { bodyMarkdown }).subscribe({
      next: () => {
        this.newCommentBody.set('');
        if (!this.hasUnsavedDetails()) {
          clearCardLocalDraft(this.card().id);
        }
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to post comment.'));
      },
    });
  }

  protected canManageComment(comment: CardCommentDto): boolean {
    return this.canEdit() && (comment.authorId === this.currentUserId() || this.isBoardOwner());
  }

  protected startEditComment(comment: CardCommentDto): void {
    this.editingCommentId.set(comment.id);
    this.editingCommentBody.set(comment.bodyMarkdown);
  }

  protected cancelEditComment(): void {
    this.editingCommentId.set(null);
    this.editingCommentBody.set('');
  }

  protected saveCommentEdit(commentId: string): void {
    const bodyMarkdown = this.editingCommentBody().trim();
    if (!bodyMarkdown || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .updateComment(this.board().id, this.card().id, commentId, { bodyMarkdown })
      .subscribe({
        next: () => {
          this.cancelEditComment();
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update comment.'));
        },
      });
  }

  protected deleteComment(commentId: string): void {
    if (this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.deleteComment(this.board().id, this.card().id, commentId).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete comment.'));
      },
    });
  }

  protected renderCommentHtml(markdown: string): string {
    return renderMarkdownPreview(markdown, { resolvedUrls: this.resolvedImageUrlMap() });
  }

  protected onHostClick(event: MouseEvent): void {
    const target = event.target instanceof Element ? event.target : null;
    if (!target) {
      return;
    }

    const refEl = target.closest('a.md-card-ref, .md-card-ref') as HTMLElement | null;
    if (refEl) {
      event.preventDefault();
      event.stopPropagation();
      const href = refEl.getAttribute('href') ?? '';
      const key =
        refEl.getAttribute('data-card-key')?.trim() ||
        (href.startsWith('#card-') ? href.slice(6).trim() : '') ||
        (refEl.textContent ?? '').replace(/^#/, '').trim();
      if (key) {
        this.openLinkedCard.emit(key);
      }
      return;
    }

    const inlineImg = target.closest('img.md-inline-image') as HTMLImageElement | null;
    if (inlineImg) {
      const mdSrc = inlineImg.getAttribute('data-md-src') ?? '';
      const src = inlineImg.getAttribute('src') ?? '';
      const thumbs = this.attachmentThumbUrls();
      const matched = this.card().attachments.find(
        (a) =>
          a.isImage && ((mdSrc && mdSrc.includes(a.id)) || (thumbs[a.id] && thumbs[a.id] === src)),
      );
      if (matched) {
        this.openAttachmentLightbox(matched);
      }
    }
  }

  protected onMarkdownImagePaste(file: File, target: 'description' | 'comment'): void {
    if (!this.canEdit() || !this.features().attachments || this.busySubAction()) {
      return;
    }
    const boardId = this.board().id;
    const cardId = this.card().id;
    this.busySubAction.set(true);
    this.errorMessage.set(null);

    this.collaborationService.uploadAttachment(boardId, cardId, file).subscribe({
      next: (att) => {
        const downloadPath = `/api/boards/${boardId}/cards/${cardId}/attachments/${att.id}/download`;
        const snippet = `![${att.originalFileName}](${downloadPath})`;
        const insertSnippet = () => {
          const editor = target === 'description' ? this.descEditor() : this.commentEditor();
          editor?.insertMarkdownAtCursor(snippet);
          if (target === 'description') {
            this.form.controls.descriptionMarkdown.markAsDirty();
          }
          this.busySubAction.set(false);
          this.reloadCard();
        };

        if (att.isImage || att.hasThumbnail) {
          this.collaborationService.getThumbnailObjectUrl(boardId, cardId, att.id).subscribe({
            next: (objUrl) => {
              this.attachmentThumbUrls.update((prev) => ({ ...prev, [att.id]: objUrl }));
              insertSnippet();
            },
            error: () => insertSnippet(),
          });
        } else {
          insertSnippet();
        }
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, `Unable to upload "${file.name}".`));
      },
    });
  }

  protected openAttachmentLightbox(clicked: CardAttachmentDto): void {
    const imageAtts = this.card().attachments.filter((a) => a.isImage);
    if (imageAtts.length === 0) {
      return;
    }
    const initialIndex = Math.max(
      0,
      imageAtts.findIndex((a) => a.id === clicked.id),
    );
    const boardId = this.board().id;
    const cardId = this.card().id;
    const thumbs = this.attachmentThumbUrls();

    void import('../../../shared/components/image-lightbox-dialog/image-lightbox-dialog.component').then(
      ({ ImageLightboxDialogComponent }) => {
        this.dialog.open(ImageLightboxDialogComponent, {
          maxWidth: '95vw',
          maxHeight: '95vh',
          panelClass: 'image-lightbox-panel',
          data: {
            initialIndex,
            images: imageAtts.map((att) => ({
              id: att.id,
              fileName: att.originalFileName,
              subtitle: `${this.formatBytes(att.byteSize)} · ${att.uploadedByUsername}`,
              initialUrl: thumbs[att.id] ?? null,
              loadFullImage: () =>
                this.collaborationService.downloadAttachment(boardId, cardId, att.id),
              onDownload: () => this.downloadAttachment(att),
            })),
          },
        });
      },
    );
  }

  protected archiveOrRestore(): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const current = this.card();
    this.busySubAction.set(true);
    const req$ = current.isArchived
      ? this.cardService.restoreCard(this.board().id, current.id)
      : this.cardService.archiveCard(this.board().id, current.id);

    req$.subscribe({
      next: (summary) => {
        this.busySubAction.set(false);
        if (current.isArchived) {
          this.cardRestored.emit(summary);
          this.reloadCard();
        } else {
          this.cardArchived.emit(summary);
        }
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to update archive status.'));
      },
    });
  }

  protected deletePermanently(): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const current = this.card();
    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${current.cardKey}?`,
        message: `Permanently delete "${current.title}" and all checklists, comments, and history? This cannot be undone.`,
        confirmText: 'Delete Permanently',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.busySubAction.set(true);
      this.cardService.deleteCardPermanently(this.board().id, current.id).subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.cardDeleted.emit(current.id);
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete card.'));
        },
      });
    });
  }

  protected onAttachmentFilesSelected(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    if (!inputEl.files?.length) {
      return;
    }
    const files = Array.from(inputEl.files);
    inputEl.value = '';
    this.uploadFiles(files);
  }

  protected onAttachmentDragOver(event: DragEvent): void {
    if (!this.canEdit()) {
      return;
    }
    event.preventDefault();
    this.dragOverAttachments.set(true);
  }

  protected onAttachmentDragLeave(): void {
    this.dragOverAttachments.set(false);
  }

  protected onAttachmentDrop(event: DragEvent): void {
    if (!this.canEdit()) {
      return;
    }
    event.preventDefault();
    this.dragOverAttachments.set(false);
    const files = Array.from(event.dataTransfer?.files ?? []);
    if (files.length > 0) {
      this.uploadFiles(files);
    }
  }

  protected onDrawerPaste(event: ClipboardEvent): void {
    if (!this.isEditMode() || !event.clipboardData) {
      return;
    }
    const files = Array.from(event.clipboardData.files ?? []);
    if (files.length > 0) {
      event.preventDefault();
      this.uploadFiles(files);
    }
  }

  protected downloadAttachment(att: CardAttachmentDto): void {
    this.collaborationService
      .downloadAttachment(this.board().id, this.card().id, att.id)
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const anchor = document.createElement('a');
          anchor.href = url;
          anchor.download = att.originalFileName;
          anchor.click();
          URL.revokeObjectURL(url);
        },
        error: (err) =>
          this.errorMessage.set(apiErrorMessage(err, 'Unable to download attachment.')),
      });
  }

  protected toggleCoverAttachment(att: CardAttachmentDto): void {
    if (!this.canEdit() || this.busySubAction() || !att.isImage) {
      return;
    }
    this.busySubAction.set(true);
    const req$ = att.isCover
      ? this.collaborationService.clearCardCover(this.board().id, this.card().id)
      : this.collaborationService.setCardCover(this.board().id, this.card().id, att.id);

    req$.subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to update card cover.'));
      },
    });
  }

  protected deleteAttachment(att: CardAttachmentDto): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }
    this.busySubAction.set(true);
    this.collaborationService.deleteAttachment(this.board().id, this.card().id, att.id).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete attachment.'));
      },
    });
  }

  protected createLink(): void {
    const targetCardId = this.newLinkTargetId();
    if (!this.canEdit() || !targetCardId || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.collaborationService
      .createLink(this.board().id, this.card().id, {
        targetCardId,
        direction: this.newLinkDirection(),
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.newLinkTargetId.set('');
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create card link.'));
        },
      });
  }

  protected deleteLink(linkId: string): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }
    this.busySubAction.set(true);
    this.collaborationService.deleteLink(this.board().id, this.card().id, linkId).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to remove card link.'));
      },
    });
  }

  protected linkDirectionLabel(direction: CardLinkDirection): string {
    return this.linkDirectionOptions.find((o) => o.value === direction)?.label ?? 'Related';
  }

  protected onLinkCardClicked(link: CardLinkViewDto): void {
    if (link.isRestricted) {
      return;
    }

    if (link.otherBoardId && link.otherBoardId !== this.board().id && this.router) {
      this.requestClose(() => {
        void this.router?.navigate(['/boards', link.otherBoardId, 'cards', link.otherCardKey]);
      });
      return;
    }

    this.openLinkedCard.emit(link.otherCardKey);
  }

  protected formatBytes(bytes: number): string {
    if (bytes < 1024) {
      return `${bytes} B`;
    }
    if (bytes < 1024 * 1024) {
      return `${(bytes / 1024).toFixed(1)} KB`;
    }
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  protected formatDuration(seconds: number): string {
    return formatDurationSeconds(seconds);
  }

  protected setFieldText(fieldId: string, textValue: string): void {
    this.fieldDrafts.update((prev) => ({
      ...prev,
      [fieldId]: {
        ...(prev[fieldId] ?? { textValue: '', numberValue: '', dateValue: null, boolValue: null }),
        textValue,
      },
    }));
  }

  protected setFieldNumber(fieldId: string, numberValue: string): void {
    this.fieldDrafts.update((prev) => ({
      ...prev,
      [fieldId]: {
        ...(prev[fieldId] ?? { textValue: '', numberValue: '', dateValue: null, boolValue: null }),
        numberValue,
      },
    }));
  }

  protected setFieldDate(fieldId: string, dateValue: Date | null): void {
    this.fieldDrafts.update((prev) => ({
      ...prev,
      [fieldId]: {
        ...(prev[fieldId] ?? { textValue: '', numberValue: '', dateValue: null, boolValue: null }),
        dateValue,
      },
    }));
  }

  protected setFieldBool(fieldId: string, boolValue: boolean): void {
    this.fieldDrafts.update((prev) => ({
      ...prev,
      [fieldId]: {
        ...(prev[fieldId] ?? { textValue: '', numberValue: '', dateValue: null, boolValue: null }),
        boolValue,
      },
    }));
  }

  private buildCustomFieldValuesPayload() {
    const fields = this.board().customFields;
    const drafts = this.fieldDrafts();
    return fields.map((field) => {
      const d = drafts[field.id] ?? {
        textValue: '',
        numberValue: '',
        dateValue: null,
        boolValue: null,
      };
      switch (field.fieldType) {
        case CustomFieldTypes.Number: {
          const trimmed = d.numberValue.trim();
          const parsed = trimmed === '' ? null : Number(trimmed);
          return {
            customFieldId: field.id,
            numberValue: parsed !== null && !Number.isNaN(parsed) ? parsed : null,
          };
        }
        case CustomFieldTypes.Date:
          return {
            customFieldId: field.id,
            dateValue: toMiddayUtcIso(d.dateValue),
          };
        case CustomFieldTypes.Checkbox:
          return {
            customFieldId: field.id,
            boolValue: d.boolValue,
          };
        default:
          return {
            customFieldId: field.id,
            textValue: d.textValue.trim() ? d.textValue.trim() : null,
          };
      }
    });
  }

  protected saveCustomFields(): void {
    const fields = this.board().customFields;
    if (!this.canEdit() || fields.length === 0 || this.busySubAction()) {
      return;
    }

    const values = this.buildCustomFieldValuesPayload();

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.customFieldService.setCardValues(this.board().id, this.card().id, { values }).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.snackBar.open('Saved custom fields', 'Close', { duration: 2500 });
        if (!this.formDirty()) {
          this.allowNextCardSync = true;
        }
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to save custom fields.'));
      },
    });
  }

  protected toggleCardTimer(): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const board = this.board();
    const card = this.card();
    const running = this.runningEntry();
    this.busySubAction.set(true);
    this.errorMessage.set(null);

    if (running) {
      this.timeTrackingService.stopTimer(board.id, card.id, running.id).subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to stop timer.'));
        },
      });
      return;
    }

    this.timeTrackingService
      .startTimer(board.id, card.id, undefined, {
        boardTitle: board.title,
        cardKey: card.cardKey,
        cardTitle: card.title,
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to start timer.'));
        },
      });
  }

  protected logManualTime(): void {
    const mins = Number(this.manualMinutesDraft());
    if (!this.canEdit() || Number.isNaN(mins) || mins < 1 || this.busySubAction()) {
      return;
    }

    const durationSeconds = Math.round(mins * 60);
    const note = this.manualNoteDraft().trim() || null;

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.timeTrackingService
      .logManualTime(this.board().id, this.card().id, { durationSeconds, note })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.manualMinutesDraft.set('');
          this.manualNoteDraft.set('');
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to log manual time.'));
        },
      });
  }

  protected formatMinutesEstimate(minutes: number): string {
    const hrs = Math.floor(minutes / 60);
    const rem = minutes % 60;
    if (hrs > 0 && rem > 0) {
      return `${hrs}h ${rem}m`;
    }
    if (hrs > 0) {
      return `${hrs}h`;
    }
    return `${minutes}m`;
  }

  protected canDeleteTimeEntry(entry: CardTimeEntryDto): boolean {
    return this.isBoardOwner() || (this.canEdit() && entry.userId === this.currentUserId());
  }

  protected startEditTimeEntry(entry: CardTimeEntryDto): void {
    if (!this.isEditMode() || !this.canDeleteTimeEntry(entry) || !entry.endedAt) {
      return;
    }
    this.editingTimeEntryId.set(entry.id);
    this.editTimeEntryMinutes.set(String(Math.max(1, Math.round(entry.durationSeconds / 60))));
    this.editTimeEntryNote.set(entry.note ?? '');
  }

  protected cancelEditTimeEntry(): void {
    this.editingTimeEntryId.set(null);
    this.editTimeEntryMinutes.set('');
    this.editTimeEntryNote.set('');
  }

  protected saveEditTimeEntry(entry: CardTimeEntryDto): void {
    if (!this.isEditMode() || !this.canDeleteTimeEntry(entry) || this.busySubAction()) {
      return;
    }
    const mins = Number(this.editTimeEntryMinutes());
    if (Number.isNaN(mins) || mins < 1) {
      return;
    }
    const durationSeconds = Math.round(mins * 60);
    const note = this.editTimeEntryNote().trim() || null;

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.timeTrackingService
      .updateTimeEntry(this.board().id, this.card().id, entry.id, {
        durationSeconds,
        note,
        updateNote: true,
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.cancelEditTimeEntry();
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update time entry.'));
        },
      });
  }

  protected deleteTimeEntry(entryId: string): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.timeTrackingService.deleteTimeEntry(this.board().id, this.card().id, entryId).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete time entry.'));
      },
    });
  }

  private uploadFiles(files: readonly File[]): void {
    if (files.length === 0) {
      return;
    }
    const [first, ...rest] = files;
    this.busySubAction.set(true);
    this.errorMessage.set(null);

    this.collaborationService.uploadAttachment(this.board().id, this.card().id, first).subscribe({
      next: () => {
        if (rest.length > 0) {
          this.uploadFiles(rest);
        } else {
          this.busySubAction.set(false);
          this.reloadCard();
        }
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, `Unable to upload "${first.name}".`));
      },
    });
  }

  private loadImageThumbnails(card: CardDetailDto): void {
    const existing = this.attachmentThumbUrls();
    for (const att of card.attachments) {
      if ((att.isImage || att.hasThumbnail) && !existing[att.id]) {
        this.collaborationService
          .getThumbnailObjectUrl(this.board().id, card.id, att.id)
          .subscribe({
            next: (url) => {
              this.attachmentThumbUrls.update((prev) => ({ ...prev, [att.id]: url }));
            },
            error: () => {
              // Non-fatal preview error
            },
          });
      }
    }
  }

  private reloadCard(): void {
    this.suppressNextRemoteBanner = true;
    this.extraActivities.set([]);
    this.cardService
      .getCard(this.board().id, this.card().id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (fresh) => this.cardUpdated.emit(fresh),
        error: (err) => this.errorMessage.set(apiErrorMessage(err, 'Unable to refresh card.')),
      });
  }

  protected loadOlderActivities(): void {
    if (this.loadingOlderActivities() || !this.hasMoreActivities()) {
      return;
    }

    const skip = this.visibleActivities().length;
    this.loadingOlderActivities.set(true);
    this.cardService
      .listCardActivitiesPage(this.board().id, this.card().id, skip, 50)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.extraActivities.update((prev) => [...prev, ...page.items]);
          this.loadingOlderActivities.set(false);
        },
        error: (err) => {
          this.loadingOlderActivities.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load older activity.'));
        },
      });
  }
}
