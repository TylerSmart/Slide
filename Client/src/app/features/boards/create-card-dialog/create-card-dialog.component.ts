import { A11yModule } from '@angular/cdk/a11y';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
import { provideNativeDateAdapter } from '@angular/material/core';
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
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, forkJoin, of, startWith } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import { fromIsoDateString, toMiddayUtcIso } from '../../../core/api/iso-date';
import {
  BoardColumnDto,
  BoardDetailDto,
  BoardSwimlaneDto,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  CardRecurrenceMode,
  CardRecurrenceModes,
  ColumnStages,
  ProjectBoardDto,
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
import { CardDetailDto, CardSummaryDto } from '../../../core/models/card.models';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import {
  CARD_RECURRENCE_MODE_OPTIONS,
  formatRecurrenceCadence,
  formatRecurrencePreviewDetails,
  resolveBoardFeatures,
} from '../../../core/utils/board-features';
import { compareOrdinal } from '../../../core/utils/ordinal';
import { RecurrenceRuleValue } from '../../../core/utils/recurrence-presets';
import {
  MarkdownCardRefCandidate,
  MarkdownEditorComponent,
  MarkdownMentionCandidate,
} from '../../../shared/components/markdown-editor/markdown-editor.component';
import { RecurrencePickerComponent } from '../../../shared/components/recurrence-picker/recurrence-picker.component';

export interface CreateCardDialogData {
  readonly board: BoardDetailDto;
  readonly activeSubBoard?: ProjectBoardDto | null;
  readonly initialColumnId?: string | null;
  readonly initialSwimlaneId?: string | null;
  readonly initialWorkItemTypeId?: string | null;
  readonly initialPriority?: CardPriority | null;
  readonly initialLabelIds?: readonly string[];
  readonly initialAssigneeIds?: readonly string[];
  readonly initialParentCardId?: string | null;
  readonly initialDueDate?: string | null;
}

export interface CreateCardDialogResult {
  readonly createdCards: readonly CardDetailDto[];
}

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

@Component({
  selector: 'app-create-card-dialog',
  providers: [provideNativeDateAdapter()],
  imports: [
    A11yModule,
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatCheckboxModule,
    MatChipsModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    MarkdownEditorComponent,
    RecurrencePickerComponent,
  ],
  templateUrl: './create-card-dialog.component.html',
  styleUrl: './create-card-dialog.component.scss',
})
export class CreateCardDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly cardService = inject(CardService);
  private readonly collaborationService = inject(CardCollaborationService, { optional: true });
  private readonly snackBar = inject(MatSnackBar);
  protected readonly dialogRef =
    inject<MatDialogRef<CreateCardDialogComponent, CreateCardDialogResult | undefined>>(
      MatDialogRef,
    );
  protected readonly data = inject<CreateCardDialogData>(MAT_DIALOG_DATA);

  protected readonly features = resolveBoardFeatures(this.data.board);
  protected readonly priorityOptions = PRIORITY_OPTIONS;
  protected readonly recurrenceModeOptions = CARD_RECURRENCE_MODE_OPTIONS;
  protected readonly recurrenceFreqConstants = CardRecurrenceFrequencies;

  protected readonly nonDoneColumns: readonly BoardColumnDto[] = [...this.data.board.columns]
    .filter((c) => !c.isArchived && c.stage !== ColumnStages.Done)
    .sort((a, b) => compareOrdinal(a.position, b.position));

  protected readonly workItemTypes: readonly WorkItemTypeDto[] = (() => {
    const all = [...(this.data.board.workItemTypes ?? [])].sort((a, b) =>
      compareOrdinal(a.position, b.position),
    );
    const subFilter = this.data.activeSubBoard?.filteredWorkItemTypeIds ?? [];
    if (subFilter.length > 0) {
      const allowed = new Set(subFilter);
      const scoped = all.filter((t) => allowed.has(t.id));
      if (scoped.length > 0) {
        return scoped;
      }
    }
    return all;
  })();

  protected readonly activeSwimlanes: readonly BoardSwimlaneDto[] = [...this.data.board.swimlanes]
    .filter((s) => !s.isArchived)
    .sort((a, b) => compareOrdinal(a.position, b.position));

  protected readonly candidateParents: readonly CardSummaryDto[] = [...this.data.board.cards]
    .filter((c) => !c.isArchived)
    .sort((a, b) => {
      const levelDiff = (b.workItemTypeHierarchyLevel ?? 0) - (a.workItemTypeHierarchyLevel ?? 0);
      return levelDiff !== 0 ? levelDiff : a.cardNumber - b.cardNumber;
    });

  private readonly requestedInitialColId: string | null =
    this.data.initialColumnId && this.nonDoneColumns.some((c) => c.id === this.data.initialColumnId)
      ? this.data.initialColumnId
      : (this.nonDoneColumns[0]?.id ?? null);

  private readonly initialWorkType = this.resolveInitialWorkType(
    this.data.initialWorkItemTypeId ?? null,
    this.requestedInitialColId,
  );

  protected readonly selectedWorkItemTypeId = signal<string | null>(
    this.initialWorkType?.id ?? null,
  );

  protected readonly selectedWorkItemType = computed<WorkItemTypeDto | null>(() => {
    const id = this.selectedWorkItemTypeId();
    return this.workItemTypes.find((t) => t.id === id) ?? null;
  });

  protected readonly availableColumns = computed<readonly BoardColumnDto[]>(() => {
    const wit = this.selectedWorkItemType();
    if (!wit || wit.allowedStatusIds.length === 0) {
      return this.nonDoneColumns;
    }
    const allowedSet = new Set(wit.allowedStatusIds);
    return this.nonDoneColumns.filter((c) => allowedSet.has(c.id));
  });

  private readonly initialColumnId: string = (() => {
    const cols = this.availableColumns();
    if (this.requestedInitialColId && cols.some((c) => c.id === this.requestedInitialColId)) {
      return this.requestedInitialColId;
    }
    return cols[0]?.id ?? '';
  })();

  protected readonly isChoreDialog =
    !this.features.workItemTypes &&
    this.workItemTypes.length === 1 &&
    this.workItemTypes[0].name.toLowerCase() === 'chore';

  protected readonly dialogTitle = this.isChoreDialog ? 'Create Chore' : 'Create Work Item';

  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly createAnother = signal(false);
  protected readonly createdCount = signal(0);
  protected readonly pendingAttachments = signal<readonly File[]>([]);
  private readonly createdCards: CardDetailDto[] = [];

  protected readonly mentionCandidates: readonly MarkdownMentionCandidate[] = (
    this.data.board.members ?? []
  ).map((m) => ({
    username: m.username,
  }));

  protected readonly cardRefCandidates: readonly MarkdownCardRefCandidate[] = (
    this.data.board.cards ?? []
  )
    .filter((c) => !c.isArchived)
    .map((c) => ({ cardKey: c.cardKey, title: c.title }));

  protected readonly form = this.fb.nonNullable.group({
    workItemTypeId: [this.initialWorkType?.id ?? (null as string | null)],
    columnId: [this.initialColumnId, [Validators.required]],
    title: ['', [Validators.required, Validators.maxLength(300)]],
    descriptionMarkdown: ['', [Validators.maxLength(20000)]],
    priority: [(this.data.initialPriority ?? CardPriorities.None) as CardPriority],
    labelIds: [[...(this.data.initialLabelIds ?? [])] as string[]],
    assigneeIds: [[...(this.data.initialAssigneeIds ?? [])] as string[]],
    storyPoints: [null as number | string | null],
    startDate: [null as Date | null],
    dueDate: [fromIsoDateString(this.data.initialDueDate ?? null) as Date | null],
    parentCardId: [this.data.initialParentCardId ?? (null as string | null)],
    swimlaneId: [this.data.initialSwimlaneId ?? (null as string | null)],
    recurrenceFrequency: [CardRecurrenceFrequencies.None as CardRecurrenceFrequency],
    recurrenceIntervalDays: [7],
    recurrenceIntervalUnit: [RecurrenceIntervalUnits.Weeks as RecurrenceIntervalUnit],
    recurrenceIntervalValue: [1, [Validators.min(1), Validators.max(3650)]],
    recurrenceDaysOfWeek: [0],
    recurrenceDayOfMonth: [null as number | null, [Validators.min(1), Validators.max(31)]],
    recurrenceMonthlyPattern: [RecurrenceMonthlyPatterns.DayOfMonth as RecurrenceMonthlyPattern],
    recurrenceMonthlyOrdinal: [RecurrenceMonthlyOrdinals.First as RecurrenceMonthlyOrdinal],
    recurrenceMonthlyDayType: [RecurrenceMonthlyDayTypes.Sunday as RecurrenceMonthlyDayType],
    recurrenceMode: [CardRecurrenceModes.AfterCompletion as CardRecurrenceMode],
    recurrenceRequeueImmediately: [true],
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
  }

  protected get isRecurring(): boolean {
    return this.form.controls.recurrenceFrequency.value !== CardRecurrenceFrequencies.None;
  }

  protected get isFixedScheduleDraft(): boolean {
    return (
      this.isRecurring &&
      this.form.controls.recurrenceMode.value === CardRecurrenceModes.FixedSchedule
    );
  }

  protected recurrencePreviewLabel(): string {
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

  protected recurrencePreviewDetails(): string {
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

  protected onWorkItemTypeChange(typeId: string | null): void {
    this.selectedWorkItemTypeId.set(typeId);
    if (this.form.controls.workItemTypeId.value !== typeId) {
      this.form.controls.workItemTypeId.setValue(typeId);
    }
    const allowedCols = this.availableColumns();
    const currentColId = this.form.controls.columnId.value;
    if (!allowedCols.some((c) => c.id === currentColId)) {
      this.form.controls.columnId.setValue(allowedCols[0]?.id ?? '');
    }
  }

  protected selectedPriorityOption() {
    const val = this.form.controls.priority.value;
    return PRIORITY_OPTIONS.find((p) => p.value === val) ?? PRIORITY_OPTIONS[0];
  }

  protected onDescriptionImagePaste(file: File): void {
    if (!this.features.attachments) {
      return;
    }
    this.pendingAttachments.update((list) => [...list, file]);
  }

  protected removePendingAttachment(index: number): void {
    this.pendingAttachments.update((list) => list.filter((_, i) => i !== index));
  }

  protected submit(): void {
    const raw = this.form.getRawValue();
    const trimmedTitle = raw.title.trim();
    if (!trimmedTitle || !raw.columnId || this.saving()) {
      return;
    }

    if (raw.startDate && raw.dueDate && raw.dueDate.getTime() < raw.startDate.getTime()) {
      this.errorMessage.set('Due date cannot be earlier than start date.');
      return;
    }

    const rawPointsText =
      raw.storyPoints === null || raw.storyPoints === undefined
        ? ''
        : String(raw.storyPoints).trim();
    let storyPoints: number | null = null;
    if (this.features.storyPoints && rawPointsText.length > 0) {
      const parsed = Number(rawPointsText);
      if (!Number.isFinite(parsed) || parsed < 0 || parsed > 9999) {
        this.errorMessage.set('Story points must be a number between 0 and 9999.');
        return;
      }
      storyPoints = parsed;
    }

    const rawInterval = Number(raw.recurrenceIntervalDays);
    const recurrenceIntervalDays =
      Number.isFinite(rawInterval) && rawInterval >= 1
        ? Math.min(3650, Math.round(rawInterval))
        : 7;

    const rawUnitVal = Number(raw.recurrenceIntervalValue);
    const recurrenceIntervalValue =
      Number.isFinite(rawUnitVal) && rawUnitVal >= 1 ? Math.min(3650, Math.round(rawUnitVal)) : 1;

    const rawDom =
      raw.recurrenceDayOfMonth === null || raw.recurrenceDayOfMonth === undefined
        ? null
        : Number(raw.recurrenceDayOfMonth);
    const recurrenceDayOfMonth =
      rawDom !== null && Number.isFinite(rawDom)
        ? Math.min(31, Math.max(1, Math.round(rawDom)))
        : null;

    this.saving.set(true);
    this.errorMessage.set(null);

    this.cardService
      .createCard(this.data.board.id, {
        columnId: raw.columnId,
        swimlaneId: raw.swimlaneId || null,
        title: trimmedTitle,
        descriptionMarkdown: raw.descriptionMarkdown.trim() || null,
        priority: this.features.priority ? raw.priority : CardPriorities.None,
        startDate:
          this.features.dates && !this.isChoreDialog ? toMiddayUtcIso(raw.startDate) : null,
        dueDate:
          this.features.dates || this.features.recurrence ? toMiddayUtcIso(raw.dueDate) : null,
        storyPoints,
        labelIds: this.features.labels && raw.labelIds.length > 0 ? raw.labelIds : undefined,
        assigneeIds:
          this.features.assignees && raw.assigneeIds.length > 0 ? raw.assigneeIds : undefined,
        workItemTypeId: raw.workItemTypeId || null,
        parentCardId: this.features.hierarchy ? raw.parentCardId || null : null,
        ...(this.features.recurrence && raw.recurrenceFrequency !== CardRecurrenceFrequencies.None
          ? {
              recurrenceFrequency: raw.recurrenceFrequency,
              recurrenceIntervalDays,
              recurrenceIntervalUnit: raw.recurrenceIntervalUnit,
              recurrenceIntervalValue,
              recurrenceDaysOfWeek: raw.recurrenceDaysOfWeek,
              recurrenceDayOfMonth:
                raw.recurrenceMonthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth
                  ? recurrenceDayOfMonth
                  : null,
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
            }
          : {}),
      })
      .subscribe({
        next: (created) => {
          const queuedFiles = this.pendingAttachments();
          const finalize = () => {
            this.saving.set(false);
            this.pendingAttachments.set([]);
            this.createdCards.push(created);
            this.createdCount.set(this.createdCards.length);

            if (this.createAnother()) {
              this.form.patchValue({
                title: '',
                descriptionMarkdown: '',
              });
              this.form.controls.title.markAsPristine();
              this.form.controls.title.markAsUntouched();
              this.snackBar.open(`Created ${created.cardKey}`, 'Close', { duration: 2500 });
            } else {
              this.dialogRef.close({ createdCards: [...this.createdCards] });
            }
          };

          if (queuedFiles.length > 0 && this.collaborationService) {
            forkJoin(
              queuedFiles.map((file) =>
                this.collaborationService!.uploadAttachment(
                  this.data.board.id,
                  created.id,
                  file,
                ).pipe(catchError(() => of(null))),
              ),
            ).subscribe(() => finalize());
            return;
          }
          finalize();
        },
        error: (err) => {
          this.saving.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create work item.'));
        },
      });
  }

  protected close(): void {
    this.dialogRef.close(
      this.createdCards.length > 0 ? { createdCards: [...this.createdCards] } : undefined,
    );
  }

  private resolveInitialWorkType(
    requestedTypeId: string | null,
    targetColumnId: string | null,
  ): WorkItemTypeDto | null {
    if (this.workItemTypes.length === 0) {
      return null;
    }
    if (requestedTypeId) {
      const matched = this.workItemTypes.find((t) => t.id === requestedTypeId);
      if (matched) {
        return matched;
      }
    }
    const allowsCol = (t: WorkItemTypeDto) =>
      !targetColumnId ||
      t.allowedStatusIds.length === 0 ||
      t.allowedStatusIds.includes(targetColumnId);

    return (
      this.workItemTypes.find((t) => t.isDefault && allowsCol(t)) ??
      this.workItemTypes.find((t) => allowsCol(t)) ??
      this.workItemTypes[0]
    );
  }
}
