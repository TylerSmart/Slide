import { A11yModule } from '@angular/cdk/a11y';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatRippleModule, provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import {
  MAT_DIALOG_DATA,
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import { toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardCustomFieldDto,
  BoardDetailDto,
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
} from '../../../core/models/board.models';
import {
  BulkEditCardsRequest,
  CardSummaryDto,
  SetCardCustomFieldValueItem,
} from '../../../core/models/card.models';
import { CardService } from '../../../core/services/card/card.service';
import {
  CARD_RECURRENCE_MODE_OPTIONS,
  formatRecurrenceCadence,
  formatRecurrencePreviewDetails,
  resolveBoardFeatures,
  resolveResolutionOptions,
} from '../../../core/utils/board-features';
import {
  BULK_MIXED_SENTINEL,
  CustomFieldAnalysis,
  TriStateItemAnalysis,
  TriStateValue,
  analyzeCustomField,
  analyzeDateField,
  analyzeRecurrenceField,
  analyzeScalarField,
  analyzeTriStateCollection,
} from '../../../core/utils/bulk-edit-state';
import { compareOrdinal } from '../../../core/utils/ordinal';
import { RecurrenceRuleValue } from '../../../core/utils/recurrence-presets';
import { RecurrencePickerComponent } from '../../../shared/components/recurrence-picker/recurrence-picker.component';

export interface BulkEditDialogData {
  readonly board: BoardDetailDto;
  readonly cards: readonly CardSummaryDto[];
}

export interface BulkEditDialogResult {
  readonly affectedCount: number;
}

const COVER_COLORS = ['#2563eb', '#0ea5e9', '#16a34a', '#d97706', '#dc2626', '#9333ea'];

const PRIORITY_OPTIONS: readonly {
  readonly value: CardPriority;
  readonly label: string;
  readonly icon: string;
  readonly color: string;
}[] = [
  { value: CardPriorities.None, label: 'None', icon: 'remove', color: '#94a3b8' },
  { value: CardPriorities.Low, label: 'Low', icon: 'keyboard_arrow_down', color: '#0ea5e9' },
  { value: CardPriorities.Medium, label: 'Medium', icon: 'drag_handle', color: '#d97706' },
  { value: CardPriorities.High, label: 'High', icon: 'keyboard_arrow_up', color: '#ea580c' },
  {
    value: CardPriorities.Urgent,
    label: 'Urgent',
    icon: 'keyboard_double_arrow_up',
    color: '#dc2626',
  },
];

type FieldDraftMode = 'untouched' | 'set' | 'clear';

interface CustomFieldBulkState {
  readonly field: BoardCustomFieldDto;
  readonly analysis: CustomFieldAnalysis;
  readonly mode: FieldDraftMode;
  readonly textValue: string;
  readonly numberValue: string;
  readonly dateValue: Date | null;
  readonly boolValue: boolean | null;
}

@Component({
  selector: 'app-bulk-edit-dialog',
  providers: [provideNativeDateAdapter()],
  imports: [
    A11yModule,
    FormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatCheckboxModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatRippleModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatTooltipModule,
    RecurrencePickerComponent,
  ],
  templateUrl: './bulk-edit-dialog.component.html',
  styleUrl: './bulk-edit-dialog.component.scss',
})
export class BulkEditDialogComponent {
  private readonly cardService = inject(CardService);
  private readonly dialogRef = inject(
    MatDialogRef<BulkEditDialogComponent, BulkEditDialogResult | undefined>,
  );
  protected readonly data = inject<BulkEditDialogData>(MAT_DIALOG_DATA);

  protected readonly mixedSentinel = BULK_MIXED_SENTINEL;
  protected readonly coverColors = COVER_COLORS;
  protected readonly priorityOptions = PRIORITY_OPTIONS;
  protected readonly recurrenceModeOptions = CARD_RECURRENCE_MODE_OPTIONS;
  protected readonly recurrenceFreqConstants = CardRecurrenceFrequencies;
  protected readonly recurrenceModeConstants = CardRecurrenceModes;
  protected readonly customFieldTypeConstants = CustomFieldTypes;

  protected readonly features = resolveBoardFeatures(this.data.board);
  protected readonly cards = this.data.cards;
  protected readonly selectedCardIds = this.cards.map((c) => c.id);
  private readonly selectedCardIdSet = new Set(this.selectedCardIds);

  protected readonly activeColumns = this.data.board.columns
    .filter((c) => !c.isArchived)
    .sort((a, b) => compareOrdinal(a.position, b.position));
  protected readonly requeueTargetColumns = this.activeColumns.filter(
    (c) => c.stage !== ColumnStages.Done,
  );
  protected readonly activeSwimlanes = this.data.board.swimlanes
    .filter((s) => !s.isArchived)
    .sort((a, b) => compareOrdinal(a.position, b.position));
  protected readonly workItemTypes = [...(this.data.board.workItemTypes ?? [])].sort((a, b) =>
    compareOrdinal(a.position, b.position),
  );
  protected readonly candidateParents = this.data.board.cards
    .filter((c) => !c.isArchived && !this.selectedCardIdSet.has(c.id))
    .sort((a, b) => a.cardNumber - b.cardNumber);
  protected readonly resolutionOptions = resolveResolutionOptions(this.data.board);
  protected readonly boardLabels = this.data.board.labels;
  protected readonly boardMembers = this.data.board.members;

  // Common vs Mixed analyses
  protected readonly columnAnalysis = analyzeScalarField(this.cards, (c) => c.columnId);
  protected readonly swimlaneAnalysis = analyzeScalarField(this.cards, (c) => c.swimlaneId ?? null);
  protected readonly workItemTypeAnalysis = analyzeScalarField(
    this.cards,
    (c) => c.workItemTypeId ?? null,
  );
  protected readonly parentAnalysis = analyzeScalarField(this.cards, (c) => c.parentCardId ?? null);
  protected readonly priorityAnalysis = analyzeScalarField(this.cards, (c) => c.priority);
  protected readonly startDateAnalysis = analyzeDateField(this.cards, (c) => c.startDate);
  protected readonly dueDateAnalysis = analyzeDateField(this.cards, (c) => c.dueDate);
  protected readonly storyPointsAnalysis = analyzeScalarField(
    this.cards,
    (c) => c.storyPoints ?? null,
  );
  protected readonly coverColorAnalysis = analyzeScalarField(this.cards, (c) => c.coverColor ?? '');
  protected readonly resolutionAnalysis = analyzeScalarField(this.cards, (c) => c.resolution ?? '');
  protected readonly recurrenceAnalysis = analyzeRecurrenceField(this.cards);

  protected readonly labelAnalyses: ReadonlyMap<string, TriStateItemAnalysis> =
    analyzeTriStateCollection(
      this.cards,
      this.boardLabels.map((l) => l.id),
      (c) => c.labelIds,
    );
  protected readonly assigneeAnalyses: ReadonlyMap<string, TriStateItemAnalysis> =
    analyzeTriStateCollection(
      this.cards,
      this.boardMembers.map((m) => m.userId),
      (c) => c.assignees.map((a) => a.userId),
    );

  // Editable draft signals
  protected readonly columnValue = signal<string>(
    this.columnAnalysis.isMixed ? BULK_MIXED_SENTINEL : (this.columnAnalysis.commonValue ?? ''),
  );
  protected readonly columnDirty = signal(false);

  protected readonly swimlaneValue = signal<string>(
    this.swimlaneAnalysis.isMixed ? BULK_MIXED_SENTINEL : (this.swimlaneAnalysis.commonValue ?? ''),
  );
  protected readonly swimlaneDirty = signal(false);

  protected readonly workItemTypeValue = signal<string>(
    this.workItemTypeAnalysis.isMixed
      ? BULK_MIXED_SENTINEL
      : (this.workItemTypeAnalysis.commonValue ?? ''),
  );
  protected readonly workItemTypeDirty = signal(false);

  protected readonly parentValue = signal<string>(
    this.parentAnalysis.isMixed ? BULK_MIXED_SENTINEL : (this.parentAnalysis.commonValue ?? ''),
  );
  protected readonly parentDirty = signal(false);

  protected readonly priorityValue = signal<CardPriority | typeof BULK_MIXED_SENTINEL>(
    this.priorityAnalysis.isMixed
      ? BULK_MIXED_SENTINEL
      : (this.priorityAnalysis.commonValue ?? CardPriorities.None),
  );
  protected readonly priorityDirty = signal(false);

  protected readonly startDateMode = signal<FieldDraftMode>('untouched');
  protected readonly startDateValue = signal<Date | null>(this.startDateAnalysis.commonDate);

  protected readonly dueDateMode = signal<FieldDraftMode>('untouched');
  protected readonly dueDateValue = signal<Date | null>(this.dueDateAnalysis.commonDate);

  protected readonly storyPointsMode = signal<FieldDraftMode>('untouched');
  protected readonly storyPointsValue = signal<string>(
    this.storyPointsAnalysis.isMixed || this.storyPointsAnalysis.commonValue === null
      ? ''
      : String(this.storyPointsAnalysis.commonValue),
  );

  protected readonly coverColorMode = signal<FieldDraftMode>('untouched');
  protected readonly coverColorValue = signal<string>(
    this.coverColorAnalysis.isMixed ? '' : (this.coverColorAnalysis.commonValue ?? ''),
  );

  protected readonly resolutionValue = signal<string>(
    this.resolutionAnalysis.isMixed
      ? BULK_MIXED_SENTINEL
      : (this.resolutionAnalysis.commonValue ?? ''),
  );
  protected readonly resolutionDirty = signal(false);

  protected readonly labelStates = signal<Record<string, TriStateValue>>(
    this.buildInitialTriStates(this.labelAnalyses),
  );
  protected readonly assigneeStates = signal<Record<string, TriStateValue>>(
    this.buildInitialTriStates(this.assigneeAnalyses),
  );

  // Recurrence draft
  protected readonly recurrenceDirty = signal(false);
  protected readonly recurrenceFrequency = signal<
    CardRecurrenceFrequency | typeof BULK_MIXED_SENTINEL
  >(
    this.recurrenceAnalysis.isMixed
      ? BULK_MIXED_SENTINEL
      : (this.recurrenceAnalysis.common?.frequency ?? CardRecurrenceFrequencies.None),
  );
  protected readonly recurrenceIntervalUnit = signal<RecurrenceIntervalUnit>(
    this.recurrenceAnalysis.common?.intervalUnit ?? RecurrenceIntervalUnits.Weeks,
  );
  protected readonly recurrenceIntervalValue = signal<number>(
    this.recurrenceAnalysis.common?.intervalValue ?? 1,
  );
  protected readonly recurrenceDaysOfWeek = signal<number>(
    this.recurrenceAnalysis.common?.daysOfWeek ?? 0,
  );
  protected readonly recurrenceDayOfMonth = signal<number | null>(
    this.recurrenceAnalysis.common?.dayOfMonth ?? null,
  );
  protected readonly recurrenceMonthlyPattern = signal<RecurrenceMonthlyPattern>(
    this.recurrenceAnalysis.common?.monthlyPattern ?? RecurrenceMonthlyPatterns.DayOfMonth,
  );
  protected readonly recurrenceMonthlyOrdinal = signal<RecurrenceMonthlyOrdinal>(
    this.recurrenceAnalysis.common?.monthlyOrdinal ?? RecurrenceMonthlyOrdinals.First,
  );
  protected readonly recurrenceMonthlyDayType = signal<RecurrenceMonthlyDayType>(
    this.recurrenceAnalysis.common?.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
  );
  protected readonly recurrenceMode = signal<CardRecurrenceMode>(
    this.recurrenceAnalysis.common?.mode ?? CardRecurrenceModes.AfterCompletion,
  );
  protected readonly recurrenceRequeueImmediately = signal<boolean>(
    this.recurrenceAnalysis.common?.requeueImmediately ?? true,
  );
  protected readonly recurrenceTargetColumnId = signal<string | null>(
    this.recurrenceAnalysis.common?.targetColumnId ?? null,
  );
  protected readonly recurrenceResetChecklists = signal<boolean>(
    this.recurrenceAnalysis.common?.resetChecklists ?? true,
  );

  // Custom fields
  protected readonly customFieldStates = signal<readonly CustomFieldBulkState[]>(
    this.data.board.customFields.map((field) => {
      const analysis = analyzeCustomField(this.cards, field);
      return {
        field,
        analysis,
        mode: 'untouched',
        textValue: analysis.commonText,
        numberValue: analysis.commonNumber,
        dateValue: analysis.commonDate,
        boolValue: analysis.commonBool,
      };
    }),
  );

  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly showResolutionField = computed(() => {
    if (!this.features.promptForResolutionOnDone) {
      return false;
    }
    const doneColIds = new Set(
      this.activeColumns.filter((c) => c.stage === ColumnStages.Done).map((c) => c.id),
    );
    if (this.columnDirty() && this.columnValue() !== BULK_MIXED_SENTINEL) {
      return doneColIds.has(this.columnValue());
    }
    return this.cards.every((c) => doneColIds.has(c.columnId));
  });

  protected readonly dueDateAnchor = computed<Date | null>(() => {
    if (this.dueDateMode() === 'set') {
      return this.dueDateValue();
    }
    if (this.dueDateMode() === 'clear') {
      return null;
    }
    return this.dueDateAnalysis.isMixed ? null : this.dueDateAnalysis.commonDate;
  });

  protected readonly recurrencePickerValue = computed<RecurrenceRuleValue>(() => {
    const freq = this.recurrenceFrequency();
    return {
      frequency:
        freq === BULK_MIXED_SENTINEL
          ? CardRecurrenceFrequencies.None
          : (freq as CardRecurrenceFrequency),
      intervalDays: 7,
      intervalUnit: this.recurrenceIntervalUnit(),
      intervalValue: this.recurrenceIntervalValue(),
      daysOfWeek: this.recurrenceDaysOfWeek(),
      dayOfMonth: this.recurrenceDayOfMonth(),
      monthlyPattern: this.recurrenceMonthlyPattern(),
      monthlyOrdinal: this.recurrenceMonthlyOrdinal(),
      monthlyDayType: this.recurrenceMonthlyDayType(),
    };
  });

  protected readonly isRecurringDraft = computed(() => {
    const freq = this.recurrenceFrequency();
    return freq !== BULK_MIXED_SENTINEL && freq !== CardRecurrenceFrequencies.None;
  });

  protected readonly recurrencePreviewLabel = computed(() => {
    const freq = this.recurrenceFrequency();
    if (freq === BULK_MIXED_SENTINEL || freq === CardRecurrenceFrequencies.None) {
      return '';
    }
    return formatRecurrenceCadence(
      freq,
      7,
      this.recurrenceIntervalUnit(),
      this.recurrenceIntervalValue(),
      this.recurrenceDaysOfWeek(),
      this.recurrenceDayOfMonth(),
      this.recurrenceMonthlyPattern(),
      this.recurrenceMonthlyOrdinal(),
      this.recurrenceMonthlyDayType(),
    );
  });

  protected readonly recurrencePreviewDetails = computed(() => {
    const freq = this.recurrenceFrequency();
    if (freq === BULK_MIXED_SENTINEL || freq === CardRecurrenceFrequencies.None) {
      return '';
    }
    return formatRecurrencePreviewDetails({
      frequency: freq,
      intervalDays: 7,
      unit: this.recurrenceIntervalUnit(),
      intervalValue: this.recurrenceIntervalValue(),
      daysOfWeekMask: this.recurrenceDaysOfWeek(),
      dayOfMonth: this.recurrenceDayOfMonth(),
      monthlyPattern: this.recurrenceMonthlyPattern(),
      monthlyOrdinal: this.recurrenceMonthlyOrdinal(),
      monthlyDayType: this.recurrenceMonthlyDayType(),
      dueDate:
        this.dueDateMode() === 'set'
          ? this.dueDateValue()
          : this.dueDateMode() === 'clear'
            ? null
            : this.dueDateAnalysis.isMixed
              ? null
              : this.dueDateAnalysis.commonDate,
      mode: this.recurrenceMode(),
      requeueImmediately: this.recurrenceRequeueImmediately(),
    });
  });

  protected readonly labelChanges = computed(() =>
    this.computeTriStateDelta(this.labelAnalyses, this.labelStates()),
  );
  protected readonly assigneeChanges = computed(() =>
    this.computeTriStateDelta(this.assigneeAnalyses, this.assigneeStates()),
  );

  protected readonly changedFieldCount = computed(() => {
    let count = 0;
    if (this.columnDirty() && this.columnValue() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    if (this.swimlaneDirty() && this.swimlaneValue() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    if (this.workItemTypeDirty() && this.workItemTypeValue() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    if (this.parentDirty() && this.parentValue() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    if (this.priorityDirty() && this.priorityValue() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    if (this.startDateMode() !== 'untouched') {
      count++;
    }
    if (this.dueDateMode() !== 'untouched') {
      count++;
    }
    if (this.storyPointsMode() !== 'untouched') {
      count++;
    }
    if (this.coverColorMode() !== 'untouched') {
      count++;
    }
    if (
      this.showResolutionField() &&
      this.resolutionDirty() &&
      this.resolutionValue() !== BULK_MIXED_SENTINEL
    ) {
      count++;
    }
    if (this.labelChanges().add.length > 0 || this.labelChanges().remove.length > 0) {
      count++;
    }
    if (this.assigneeChanges().add.length > 0 || this.assigneeChanges().remove.length > 0) {
      count++;
    }
    if (this.recurrenceDirty() && this.recurrenceFrequency() !== BULK_MIXED_SENTINEL) {
      count++;
    }
    count += this.customFieldStates().filter((s) => s.mode !== 'untouched').length;
    return count;
  });

  protected canSelectColumn(columnId: string): boolean {
    if (this.workItemTypeDirty() && this.workItemTypeValue() !== BULK_MIXED_SENTINEL) {
      const targetType = this.workItemTypes.find((t) => t.id === this.workItemTypeValue());
      if (targetType && targetType.allowedStatusIds.length > 0) {
        return targetType.allowedStatusIds.includes(columnId);
      }
      return true;
    }

    for (const card of this.cards) {
      if (card.columnId === columnId) {
        continue;
      }
      const wit = card.workItemTypeId
        ? this.workItemTypes.find((t) => t.id === card.workItemTypeId)
        : null;
      if (wit && wit.allowedStatusIds.length > 0 && !wit.allowedStatusIds.includes(columnId)) {
        return false;
      }
    }
    return true;
  }

  protected onColumnChange(value: string): void {
    this.columnValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.columnDirty.set(false);
    } else {
      this.columnDirty.set(
        this.columnAnalysis.isMixed || value !== this.columnAnalysis.commonValue,
      );
    }
  }

  protected onSwimlaneChange(value: string): void {
    this.swimlaneValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.swimlaneDirty.set(false);
    } else {
      const common = this.swimlaneAnalysis.commonValue ?? '';
      this.swimlaneDirty.set(this.swimlaneAnalysis.isMixed || value !== common);
    }
  }

  protected onWorkItemTypeChange(value: string): void {
    this.workItemTypeValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.workItemTypeDirty.set(false);
    } else {
      const common = this.workItemTypeAnalysis.commonValue ?? '';
      this.workItemTypeDirty.set(this.workItemTypeAnalysis.isMixed || value !== common);
    }
  }

  protected onParentChange(value: string): void {
    this.parentValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.parentDirty.set(false);
    } else {
      const common = this.parentAnalysis.commonValue ?? '';
      this.parentDirty.set(this.parentAnalysis.isMixed || value !== common);
    }
  }

  protected onPriorityChange(value: CardPriority | typeof BULK_MIXED_SENTINEL): void {
    this.priorityValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.priorityDirty.set(false);
    } else {
      this.priorityDirty.set(
        this.priorityAnalysis.isMixed || value !== this.priorityAnalysis.commonValue,
      );
    }
  }

  protected onStartDateChange(date: Date | null): void {
    this.startDateValue.set(date);
    this.startDateMode.set(date ? 'set' : 'clear');
  }

  protected clearStartDate(): void {
    this.startDateValue.set(null);
    this.startDateMode.set('clear');
  }

  protected resetStartDate(): void {
    this.startDateValue.set(this.startDateAnalysis.commonDate);
    this.startDateMode.set('untouched');
  }

  protected onDueDateChange(date: Date | null): void {
    this.dueDateValue.set(date);
    this.dueDateMode.set(date ? 'set' : 'clear');
  }

  protected clearDueDate(): void {
    this.dueDateValue.set(null);
    this.dueDateMode.set('clear');
  }

  protected resetDueDate(): void {
    this.dueDateValue.set(this.dueDateAnalysis.commonDate);
    this.dueDateMode.set('untouched');
  }

  protected onStoryPointsInput(value: string): void {
    this.storyPointsValue.set(value);
    this.storyPointsMode.set(value.trim().length === 0 ? 'clear' : 'set');
  }

  protected clearStoryPoints(): void {
    this.storyPointsValue.set('');
    this.storyPointsMode.set('clear');
  }

  protected resetStoryPoints(): void {
    this.storyPointsValue.set(
      this.storyPointsAnalysis.isMixed || this.storyPointsAnalysis.commonValue === null
        ? ''
        : String(this.storyPointsAnalysis.commonValue),
    );
    this.storyPointsMode.set('untouched');
  }

  protected selectCoverColor(color: string): void {
    this.coverColorValue.set(color);
    this.coverColorMode.set(color ? 'set' : 'clear');
  }

  protected resetCoverColor(): void {
    this.coverColorValue.set(
      this.coverColorAnalysis.isMixed ? '' : (this.coverColorAnalysis.commonValue ?? ''),
    );
    this.coverColorMode.set('untouched');
  }

  protected onResolutionChange(value: string): void {
    this.resolutionValue.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.resolutionDirty.set(false);
    } else {
      const common = this.resolutionAnalysis.commonValue ?? '';
      this.resolutionDirty.set(this.resolutionAnalysis.isMixed || value !== common);
    }
  }

  protected cycleLabelState(labelId: string): void {
    const analysis = this.labelAnalyses.get(labelId);
    if (!analysis) {
      return;
    }
    this.labelStates.update((prev) => ({
      ...prev,
      [labelId]: this.nextTriState(prev[labelId] ?? analysis.initial, analysis.initial),
    }));
  }

  protected cycleAssigneeState(userId: string): void {
    const analysis = this.assigneeAnalyses.get(userId);
    if (!analysis) {
      return;
    }
    this.assigneeStates.update((prev) => ({
      ...prev,
      [userId]: this.nextTriState(prev[userId] ?? analysis.initial, analysis.initial),
    }));
  }

  protected triStateHint(analysis: TriStateItemAnalysis, current: TriStateValue): string {
    if (current === 'mixed') {
      return `Mixed (${analysis.selectedCount}/${analysis.totalCount})`;
    }
    if (current === 'all' && analysis.initial !== 'all') {
      return 'Add to all';
    }
    if (current === 'none' && analysis.initial !== 'none') {
      return 'Remove from all';
    }
    return current === 'all' ? 'All selected' : 'None';
  }

  protected onRecurrencePickerChange(next: RecurrenceRuleValue): void {
    const wasMixedOrNone =
      this.recurrenceFrequency() === BULK_MIXED_SENTINEL ||
      this.recurrenceAnalysis.isMixed ||
      this.recurrenceAnalysis.common?.frequency === CardRecurrenceFrequencies.None;

    this.recurrenceFrequency.set(next.frequency);
    this.recurrenceIntervalUnit.set(next.intervalUnit);
    this.recurrenceIntervalValue.set(next.intervalValue);
    this.recurrenceDaysOfWeek.set(next.daysOfWeek);
    this.recurrenceDayOfMonth.set(next.dayOfMonth);
    this.recurrenceMonthlyPattern.set(next.monthlyPattern);
    this.recurrenceMonthlyOrdinal.set(next.monthlyOrdinal ?? RecurrenceMonthlyOrdinals.First);
    this.recurrenceMonthlyDayType.set(next.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday);
    this.recurrenceDirty.set(true);

    if (wasMixedOrNone && next.frequency !== CardRecurrenceFrequencies.None) {
      this.recurrenceRequeueImmediately.set(true);
    }
  }

  protected onRecurrenceMixedSelected(): void {
    this.recurrenceFrequency.set(BULK_MIXED_SENTINEL);
    this.recurrenceDirty.set(false);
  }

  protected onRecurrenceFrequencyChange(
    value: CardRecurrenceFrequency | typeof BULK_MIXED_SENTINEL,
  ): void {
    this.recurrenceFrequency.set(value);
    if (value === BULK_MIXED_SENTINEL) {
      this.recurrenceDirty.set(false);
      return;
    }
    this.recurrenceDirty.set(true);
    if (
      this.recurrenceAnalysis.isMixed ||
      this.recurrenceAnalysis.common?.frequency === CardRecurrenceFrequencies.None
    ) {
      this.recurrenceRequeueImmediately.set(true);
    }
  }

  protected onRecurrenceMonthlyPatternChange(value: RecurrenceMonthlyPattern): void {
    this.recurrenceMonthlyPattern.set(value);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceMonthlyOrdinalChange(value: RecurrenceMonthlyOrdinal): void {
    this.recurrenceMonthlyOrdinal.set(value);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceMonthlyDayTypeChange(value: RecurrenceMonthlyDayType): void {
    this.recurrenceMonthlyDayType.set(value);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceModeChange(value: CardRecurrenceMode): void {
    this.recurrenceMode.set(value);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceImmediateChange(checked: boolean): void {
    this.recurrenceRequeueImmediately.set(checked);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceTargetChange(value: string | null): void {
    this.recurrenceTargetColumnId.set(value);
    this.recurrenceDirty.set(true);
  }

  protected onRecurrenceResetChecklistsChange(checked: boolean): void {
    this.recurrenceResetChecklists.set(checked);
    this.recurrenceDirty.set(true);
  }

  protected updateCustomFieldText(fieldId: string, value: string): void {
    this.customFieldStates.update((list) =>
      list.map((s) =>
        s.field.id === fieldId
          ? {
              ...s,
              textValue: value,
              mode: value.trim().length === 0 ? 'clear' : 'set',
            }
          : s,
      ),
    );
  }

  protected updateCustomFieldDropdown(fieldId: string, value: string): void {
    this.customFieldStates.update((list) =>
      list.map((s) => {
        if (s.field.id !== fieldId) {
          return s;
        }
        if (value === BULK_MIXED_SENTINEL) {
          return { ...s, textValue: s.analysis.commonText, mode: 'untouched' };
        }
        return { ...s, textValue: value, mode: value.length === 0 ? 'clear' : 'set' };
      }),
    );
  }

  protected updateCustomFieldNumber(fieldId: string, value: string): void {
    this.customFieldStates.update((list) =>
      list.map((s) =>
        s.field.id === fieldId
          ? {
              ...s,
              numberValue: value,
              mode: value.trim().length === 0 ? 'clear' : 'set',
            }
          : s,
      ),
    );
  }

  protected updateCustomFieldDate(fieldId: string, date: Date | null): void {
    this.customFieldStates.update((list) =>
      list.map((s) =>
        s.field.id === fieldId
          ? {
              ...s,
              dateValue: date,
              mode: date ? 'set' : 'clear',
            }
          : s,
      ),
    );
  }

  protected updateCustomFieldBool(
    fieldId: string,
    value: boolean | null | typeof BULK_MIXED_SENTINEL,
  ): void {
    this.customFieldStates.update((list) =>
      list.map((s) => {
        if (s.field.id !== fieldId) {
          return s;
        }
        if (value === BULK_MIXED_SENTINEL) {
          return { ...s, boolValue: s.analysis.commonBool, mode: 'untouched' };
        }
        return { ...s, boolValue: value, mode: value === null ? 'clear' : 'set' };
      }),
    );
  }

  protected resetCustomField(fieldId: string): void {
    this.customFieldStates.update((list) =>
      list.map((s) =>
        s.field.id === fieldId
          ? {
              ...s,
              mode: 'untouched',
              textValue: s.analysis.commonText,
              numberValue: s.analysis.commonNumber,
              dateValue: s.analysis.commonDate,
              boolValue: s.analysis.commonBool,
            }
          : s,
      ),
    );
  }

  protected clearCustomField(fieldId: string): void {
    this.customFieldStates.update((list) =>
      list.map((s) =>
        s.field.id === fieldId
          ? {
              ...s,
              mode: 'clear',
              textValue: '',
              numberValue: '',
              dateValue: null,
              boolValue: null,
            }
          : s,
      ),
    );
  }

  protected close(): void {
    this.dialogRef.close();
  }

  protected submit(): void {
    if (this.saving() || this.changedFieldCount() === 0) {
      return;
    }

    let storyPoints: number | null = null;
    if (this.storyPointsMode() === 'set') {
      const parsed = Number(this.storyPointsValue().trim());
      if (!Number.isFinite(parsed) || parsed < 0 || parsed > 9999) {
        this.errorMessage.set('Story points must be a number between 0 and 9999.');
        return;
      }
      storyPoints = parsed;
    }

    const customFieldUpdates: SetCardCustomFieldValueItem[] = [];
    for (const cf of this.customFieldStates()) {
      if (cf.mode === 'untouched') {
        continue;
      }
      if (cf.mode === 'clear') {
        customFieldUpdates.push({ customFieldId: cf.field.id });
        continue;
      }
      switch (cf.field.fieldType) {
        case CustomFieldTypes.Number: {
          const parsed = Number(cf.numberValue.trim());
          if (!Number.isFinite(parsed)) {
            this.errorMessage.set(`Field "${cf.field.name}" must be a valid number.`);
            return;
          }
          customFieldUpdates.push({ customFieldId: cf.field.id, numberValue: parsed });
          break;
        }
        case CustomFieldTypes.Date:
          customFieldUpdates.push({
            customFieldId: cf.field.id,
            dateValue: toMiddayUtcIso(cf.dateValue),
          });
          break;
        case CustomFieldTypes.Checkbox:
          customFieldUpdates.push({ customFieldId: cf.field.id, boolValue: cf.boolValue });
          break;
        default:
          customFieldUpdates.push({
            customFieldId: cf.field.id,
            textValue: cf.textValue.trim() || null,
          });
          break;
      }
    }

    const payload: BulkEditCardsRequest = {
      cardIds: this.selectedCardIds,
      ...(this.columnDirty() && this.columnValue() !== BULK_MIXED_SENTINEL
        ? { updateColumn: true, targetColumnId: this.columnValue() }
        : {}),
      ...(this.swimlaneDirty() && this.swimlaneValue() !== BULK_MIXED_SENTINEL
        ? { updateSwimlane: true, targetSwimlaneId: this.swimlaneValue() || null }
        : {}),
      ...(this.workItemTypeDirty() && this.workItemTypeValue() !== BULK_MIXED_SENTINEL
        ? { updateWorkItemType: true, workItemTypeId: this.workItemTypeValue() || null }
        : {}),
      ...(this.parentDirty() && this.parentValue() !== BULK_MIXED_SENTINEL
        ? { updateParentCard: true, parentCardId: this.parentValue() || null }
        : {}),
      ...(this.priorityDirty() && this.priorityValue() !== BULK_MIXED_SENTINEL
        ? { updatePriority: true, priority: this.priorityValue() as CardPriority }
        : {}),
      ...(this.startDateMode() !== 'untouched'
        ? {
            updateStartDate: true,
            startDate:
              this.startDateMode() === 'set' ? toMiddayUtcIso(this.startDateValue()) : null,
          }
        : {}),
      ...(this.dueDateMode() !== 'untouched'
        ? {
            updateDueDate: true,
            dueDate: this.dueDateMode() === 'set' ? toMiddayUtcIso(this.dueDateValue()) : null,
          }
        : {}),
      ...(this.storyPointsMode() !== 'untouched'
        ? {
            updateStoryPoints: true,
            storyPoints: this.storyPointsMode() === 'set' ? storyPoints : null,
          }
        : {}),
      ...(this.coverColorMode() !== 'untouched'
        ? {
            updateCoverColor: true,
            coverColor: this.coverColorMode() === 'set' ? this.coverColorValue() || null : null,
          }
        : {}),
      ...(this.showResolutionField() &&
      this.resolutionDirty() &&
      this.resolutionValue() !== BULK_MIXED_SENTINEL
        ? { updateResolution: true, resolution: this.resolutionValue() || null }
        : {}),
      ...(this.labelChanges().add.length > 0 ? { addLabelIds: this.labelChanges().add } : {}),
      ...(this.labelChanges().remove.length > 0
        ? { removeLabelIds: this.labelChanges().remove }
        : {}),
      ...(this.assigneeChanges().add.length > 0
        ? { addAssigneeIds: this.assigneeChanges().add }
        : {}),
      ...(this.assigneeChanges().remove.length > 0
        ? { removeAssigneeIds: this.assigneeChanges().remove }
        : {}),
      ...(this.recurrenceDirty() && this.recurrenceFrequency() !== BULK_MIXED_SENTINEL
        ? {
            updateRecurrence: true,
            recurrenceFrequency: this.recurrenceFrequency() as CardRecurrenceFrequency,
            recurrenceIntervalDays: 7,
            recurrenceIntervalUnit: this.recurrenceIntervalUnit(),
            recurrenceIntervalValue: this.recurrenceIntervalValue(),
            recurrenceDaysOfWeek: this.recurrenceDaysOfWeek(),
            recurrenceDayOfMonth:
              this.recurrenceMonthlyPattern() === RecurrenceMonthlyPatterns.DayOfMonth
                ? this.recurrenceDayOfMonth()
                : null,
            recurrenceMonthlyPattern: this.recurrenceMonthlyPattern(),
            recurrenceMonthlyOrdinal:
              this.recurrenceMonthlyPattern() === RecurrenceMonthlyPatterns.OrdinalWeekday
                ? this.recurrenceMonthlyOrdinal()
                : null,
            recurrenceMonthlyDayType:
              this.recurrenceMonthlyPattern() === RecurrenceMonthlyPatterns.OrdinalWeekday
                ? this.recurrenceMonthlyDayType()
                : null,
            recurrenceMode: this.recurrenceMode(),
            recurrenceRequeueImmediately: this.recurrenceRequeueImmediately(),
            recurrenceTargetColumnId: this.recurrenceTargetColumnId(),
            recurrenceResetChecklists: this.recurrenceResetChecklists(),
          }
        : {}),
      ...(customFieldUpdates.length > 0 ? { customFieldUpdates } : {}),
    };

    this.saving.set(true);
    this.errorMessage.set(null);

    this.cardService.bulkEditCards(this.data.board.id, payload).subscribe({
      next: (res) => {
        this.saving.set(false);
        this.dialogRef.close({ affectedCount: res.affectedCount });
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to apply bulk edits.'));
      },
    });
  }

  private buildInitialTriStates(
    analyses: ReadonlyMap<string, TriStateItemAnalysis>,
  ): Record<string, TriStateValue> {
    const out: Record<string, TriStateValue> = {};
    for (const [id, entry] of analyses.entries()) {
      out[id] = entry.initial;
    }
    return out;
  }

  private nextTriState(current: TriStateValue, initial: TriStateValue): TriStateValue {
    if (initial === 'mixed') {
      if (current === 'mixed') {
        return 'all';
      }
      if (current === 'all') {
        return 'none';
      }
      return 'mixed';
    }
    return current === 'all' ? 'none' : 'all';
  }

  private computeTriStateDelta(
    analyses: ReadonlyMap<string, TriStateItemAnalysis>,
    states: Record<string, TriStateValue>,
  ): { add: string[]; remove: string[] } {
    const add: string[] = [];
    const remove: string[] = [];
    for (const [id, entry] of analyses.entries()) {
      const current = states[id] ?? entry.initial;
      if (current === entry.initial) {
        continue;
      }
      if (current === 'all') {
        add.push(id);
      } else if (current === 'none') {
        remove.push(id);
      }
    }
    return { add, remove };
  }
}
