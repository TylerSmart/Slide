import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
import { MatRippleModule } from '@angular/material/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardBackgroundType,
  BoardBackgroundTypes,
  BoardCardSortDirection,
  BoardCardSortField,
  BoardDetailDto,
  BoardFeatureSettingsDto,
  BoardFolderDto,
  BoardSummaryDto,
  CardDensities,
  CardDensity,
} from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import {
  DEFAULT_BOARD_FEATURES,
  DEFAULT_INITIAL_COLUMN_CARD_LIMIT,
  DEFAULT_RESOLUTION_OPTIONS,
  DONE_CARD_RETENTION_OPTIONS,
  INITIAL_COLUMN_CARD_LIMIT_OPTIONS,
  MINIMAL_CHORES_FEATURES,
  SIMPLE_TASKS_FEATURES,
  resolveBoardFeatures,
  resolveDoneCardRetentionDays,
  resolveResolutionOptions,
} from '../../../core/utils/board-features';
import {
  BOARD_CARD_SORT_OPTIONS,
  BoardCardSortOption,
  defaultBoardSortDirection,
  getBoardSortOption,
  normalizeBoardSortDirection,
  normalizeBoardSortField,
} from '../../../core/utils/board-sort';
import { buildTimeZoneOptions, detectBrowserTimeZone } from '../../../core/utils/timezone';

type BooleanBoardFeatureKey = Exclude<
  keyof BoardFeatureSettingsDto,
  | 'resolutionOptions'
  | 'initialColumnCardLimit'
  | 'doneCardRetentionDays'
  | 'defaultCardSortField'
  | 'defaultCardSortDirection'
  | 'defaultViewMode'
>;

type DefaultViewModeOption = 'board' | 'list' | 'tree' | 'calendar' | 'timeline' | 'analytics';

export interface BoardDialogData {
  readonly board?: BoardSummaryDto | BoardDetailDto | null;
  readonly folders?: readonly BoardFolderDto[];
  readonly defaultFolderId?: string | null;
}

const BOARD_ICONS = [
  'view_kanban',
  'rocket_launch',
  'home',
  'cleaning_services',
  'checklist',
  'dns',
  'bug_report',
  'work',
  'lightbulb',
  'palette',
];

const BOARD_ACCENTS = [
  '#2563eb',
  '#0ea5e9',
  '#16a34a',
  '#d97706',
  '#dc2626',
  '#9333ea',
  '#db2777',
  '#475569',
];

@Component({
  selector: 'app-board-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatCheckboxModule,
    MatChipsModule,
    MatInputModule,
    MatRippleModule,
    MatSelectModule,
    MatIconModule,
  ],
  templateUrl: './board-dialog.component.html',
  styleUrl: './board-dialog.component.scss',
})
export class BoardDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly boardService = inject(BoardService);
  protected readonly dialogRef = inject(MatDialogRef<BoardDialogComponent>);
  protected readonly data = inject<BoardDialogData | null>(MAT_DIALOG_DATA, { optional: true });

  protected readonly iconOptions = BOARD_ICONS;
  protected readonly accentOptions = BOARD_ACCENTS;
  protected readonly isEdit = Boolean(this.data?.board);
  protected readonly folders = this.data?.folders ?? [];
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly newResolutionOption = signal('');
  protected readonly initialColumnLimitOptions = INITIAL_COLUMN_CARD_LIMIT_OPTIONS;
  protected readonly doneCardRetentionOptions = DONE_CARD_RETENTION_OPTIONS;
  protected readonly detectedTimeZone = detectBrowserTimeZone();
  protected readonly timeZoneOptions = buildTimeZoneOptions(this.data?.board?.timeZoneId);

  protected readonly backgroundTypes: readonly { value: BoardBackgroundType; label: string }[] = [
    { value: BoardBackgroundTypes.Default, label: 'Default Material Surface' },
    { value: BoardBackgroundTypes.Tint, label: 'Soft Accent Tint' },
    { value: BoardBackgroundTypes.Dots, label: 'Dot Matrix' },
    { value: BoardBackgroundTypes.Grid, label: 'Architectural Grid' },
    { value: BoardBackgroundTypes.CoverImage, label: 'Custom Cover URL' },
  ];

  protected readonly densityOptions: readonly { value: CardDensity; label: string }[] = [
    { value: CardDensities.Compact, label: 'Compact (Key + Title)' },
    { value: CardDensities.Comfortable, label: 'Comfortable (Balanced)' },
    { value: CardDensities.Detailed, label: 'Detailed (All Metadata)' },
  ];

  protected readonly featureFieldsList: readonly {
    key: BooleanBoardFeatureKey;
    label: string;
  }[] = [
    { key: 'promptForResolutionOnDone', label: 'Prompt for resolution on Done' },
    { key: 'recurrence', label: 'Repeat / Requeue chores' },
    { key: 'priority', label: 'Priority' },
    { key: 'dates', label: 'Start & due dates' },
    { key: 'storyPoints', label: 'Story points' },
    { key: 'coverBanner', label: 'Cover colors' },
    { key: 'labels', label: 'Labels' },
    { key: 'assignees', label: 'Assignees' },
    { key: 'workItemTypes', label: 'Work types & workflows' },
    { key: 'hierarchy', label: 'Parent / child items' },
    { key: 'checklists', label: 'Checklists' },
    { key: 'timeTracking', label: 'Time tracking' },
    { key: 'attachments', label: 'Attachments' },
    { key: 'links', label: 'Links & dependencies' },
    { key: 'comments', label: 'Comments' },
    { key: 'activity', label: 'Activity log' },
    { key: 'columnAge', label: 'Days in column badge' },
    { key: 'treeView', label: 'Backlog / Tree view' },
    { key: 'calendarView', label: 'Calendar view' },
    { key: 'timelineView', label: 'Timeline view' },
    { key: 'analyticsView', label: 'Analytics view' },
  ];

  private readonly initialFeatures = this.data?.board
    ? resolveBoardFeatures(this.data.board)
    : DEFAULT_BOARD_FEATURES;

  protected readonly featureSettings = signal<BoardFeatureSettingsDto>(this.initialFeatures);

  protected readonly form = this.fb.nonNullable.group({
    title: [this.data?.board?.title ?? '', [Validators.required, Validators.maxLength(160)]],
    keyPrefix: [
      this.data?.board?.keyPrefix ?? '',
      [Validators.maxLength(10), Validators.pattern(/^[A-Za-z0-9]{0,10}$/)],
    ],
    description: [this.data?.board?.description ?? '', [Validators.maxLength(2000)]],
    icon: [this.data?.board?.icon ?? 'view_kanban'],
    accentColor: [this.data?.board?.accentColor ?? '#2563eb'],
    backgroundType: [this.data?.board?.backgroundType ?? BoardBackgroundTypes.Default],
    backgroundValue: [this.data?.board?.backgroundValue ?? '', [Validators.maxLength(500)]],
    defaultCardDensity: [this.data?.board?.defaultCardDensity ?? CardDensities.Comfortable],
    folderId: [this.data?.board?.folderId ?? this.data?.defaultFolderId ?? ''],
    timeZoneId: [
      this.data?.board ? (this.data.board.timeZoneId ?? '') : this.detectedTimeZone,
      [Validators.maxLength(100)],
    ],
  });

  protected applyFeaturePreset(preset: 'full' | 'simple' | 'chores'): void {
    switch (preset) {
      case 'chores':
        this.featureSettings.set({ ...MINIMAL_CHORES_FEATURES });
        break;
      case 'simple':
        this.featureSettings.set({ ...SIMPLE_TASKS_FEATURES });
        break;
      default:
        this.featureSettings.set({ ...DEFAULT_BOARD_FEATURES });
        break;
    }
  }

  protected readonly defaultSortOptions = computed<readonly BoardCardSortOption[]>(() => {
    const settings = this.featureSettings();
    return BOARD_CARD_SORT_OPTIONS.filter((opt) => !opt.featureFlag || settings[opt.featureFlag]);
  });

  protected readonly defaultViewOptions = computed<
    readonly { value: DefaultViewModeOption; label: string }[]
  >(() => {
    const s = this.featureSettings();
    const opts: { value: DefaultViewModeOption; label: string }[] = [
      { value: 'board', label: 'Board (Kanban)' },
      { value: 'list', label: 'List / Issues' },
    ];
    if (s.treeView) {
      opts.push({ value: 'tree', label: 'Backlog / Tree' });
    }
    if (s.calendarView) {
      opts.push({ value: 'calendar', label: 'Calendar' });
    }
    if (s.timelineView) {
      opts.push({ value: 'timeline', label: 'Timeline' });
    }
    if (s.analyticsView) {
      opts.push({ value: 'analytics', label: 'Analytics' });
    }
    return opts;
  });

  protected toggleFeature(key: BooleanBoardFeatureKey, checked: boolean): void {
    this.featureSettings.update((current) => {
      const updated: BoardFeatureSettingsDto = {
        ...current,
        [key]: checked,
      };
      if (!checked) {
        let next = updated;
        if (
          (key === 'treeView' && next.defaultViewMode === 'tree') ||
          (key === 'calendarView' && next.defaultViewMode === 'calendar') ||
          (key === 'timelineView' && next.defaultViewMode === 'timeline') ||
          (key === 'analyticsView' && next.defaultViewMode === 'analytics')
        ) {
          next = { ...next, defaultViewMode: null };
        }
        const activeField = normalizeBoardSortField(next.defaultCardSortField);
        const activeOption = getBoardSortOption(activeField);
        if (activeOption.featureFlag === key) {
          next = {
            ...next,
            defaultCardSortField: null,
            defaultCardSortDirection: null,
          };
        }
        return next;
      }
      return updated;
    });
  }

  protected currentDefaultViewMode(): DefaultViewModeOption {
    return this.featureSettings().defaultViewMode ?? 'board';
  }

  protected setDefaultViewMode(mode: DefaultViewModeOption): void {
    this.featureSettings.update((current) => ({
      ...current,
      defaultViewMode: mode === 'board' ? null : mode,
    }));
  }

  protected currentDefaultSortField(): BoardCardSortField {
    return normalizeBoardSortField(this.featureSettings().defaultCardSortField);
  }

  protected currentDefaultSortOption(): BoardCardSortOption {
    return getBoardSortOption(this.currentDefaultSortField());
  }

  protected currentDefaultSortDirection(): BoardCardSortDirection {
    const field = this.currentDefaultSortField();
    return normalizeBoardSortDirection(field, this.featureSettings().defaultCardSortDirection);
  }

  protected setDefaultSortField(field: BoardCardSortField): void {
    if (field === 'manual') {
      this.featureSettings.update((current) => ({
        ...current,
        defaultCardSortField: null,
        defaultCardSortDirection: null,
      }));
      return;
    }
    this.featureSettings.update((current) => ({
      ...current,
      defaultCardSortField: field,
      defaultCardSortDirection: defaultBoardSortDirection(field),
    }));
  }

  protected setDefaultSortDirection(direction: BoardCardSortDirection): void {
    const field = this.currentDefaultSortField();
    if (field === 'manual') {
      return;
    }
    this.featureSettings.update((current) => ({
      ...current,
      defaultCardSortDirection: normalizeBoardSortDirection(field, direction),
    }));
  }

  protected currentInitialColumnLimit(): number {
    return this.featureSettings().initialColumnCardLimit ?? DEFAULT_INITIAL_COLUMN_CARD_LIMIT;
  }

  protected setInitialColumnLimit(limit: number): void {
    this.featureSettings.update((current) => ({
      ...current,
      initialColumnCardLimit: limit,
    }));
  }

  protected currentDoneCardRetentionDays(): number {
    return resolveDoneCardRetentionDays({ featureSettings: this.featureSettings() });
  }

  protected setDoneCardRetentionDays(days: number): void {
    this.featureSettings.update((current) => ({
      ...current,
      doneCardRetentionDays: days,
    }));
  }

  protected currentResolutionOptions(): readonly string[] {
    return resolveResolutionOptions({ featureSettings: this.featureSettings() });
  }

  protected addResolutionOption(): void {
    const trimmed = this.newResolutionOption().trim().slice(0, 80);
    if (!trimmed) {
      return;
    }
    const existing = this.currentResolutionOptions();
    if (existing.some((o) => o.toLowerCase() === trimmed.toLowerCase())) {
      this.newResolutionOption.set('');
      return;
    }
    if (existing.length >= 20) {
      return;
    }
    this.featureSettings.update((current) => ({
      ...current,
      resolutionOptions: [...existing, trimmed],
    }));
    this.newResolutionOption.set('');
  }

  protected removeResolutionOption(option: string): void {
    const existing = this.currentResolutionOptions();
    if (existing.length <= 1) {
      return;
    }
    this.featureSettings.update((current) => ({
      ...current,
      resolutionOptions: existing.filter((o) => o !== option),
    }));
  }

  protected resetResolutionOptions(): void {
    this.featureSettings.update((current) => ({
      ...current,
      resolutionOptions: [...DEFAULT_RESOLUTION_OPTIONS],
    }));
  }

  protected get showCoverUrlInput(): boolean {
    return this.form.controls.backgroundType.value === BoardBackgroundTypes.CoverImage;
  }

  protected selectIcon(icon: string): void {
    this.form.controls.icon.setValue(icon);
  }

  protected selectAccent(color: string): void {
    this.form.controls.accentColor.setValue(color);
  }

  protected submit(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    const raw = this.form.getRawValue();
    const keyPrefix = raw.keyPrefix.trim().toUpperCase();
    const description = raw.description.trim() || null;
    const backgroundValue =
      raw.backgroundType === BoardBackgroundTypes.CoverImage
        ? raw.backgroundValue.trim() || null
        : null;

    const features = this.featureSettings();

    if (this.data?.board) {
      this.boardService
        .updateBoard(this.data.board.id, {
          title: raw.title.trim(),
          description,
          keyPrefix: keyPrefix || null,
          icon: raw.icon,
          accentColor: raw.accentColor,
          backgroundType: raw.backgroundType,
          backgroundValue,
          defaultCardDensity: raw.defaultCardDensity,
          featureSettings: features,
          timeZoneId: raw.timeZoneId.trim(),
        })
        .subscribe({
          next: (updated) => {
            this.saving.set(false);
            this.dialogRef.close(updated);
          },
          error: (err) => {
            this.saving.set(false);
            this.errorMessage.set(apiErrorMessage(err, 'Unable to update project.'));
          },
        });
      return;
    }

    this.boardService
      .createBoard({
        title: raw.title.trim(),
        description,
        keyPrefix: keyPrefix || null,
        icon: raw.icon,
        accentColor: raw.accentColor,
        backgroundType: raw.backgroundType,
        backgroundValue,
        defaultCardDensity: raw.defaultCardDensity,
        folderId: raw.folderId || null,
        createDefaultColumns: true,
        featureSettings: features,
        timeZoneId: raw.timeZoneId.trim() || null,
      })
      .subscribe({
        next: (created) => {
          this.saving.set(false);
          this.dialogRef.close(created);
        },
        error: (err) => {
          this.saving.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create project.'));
        },
      });
  }
}
