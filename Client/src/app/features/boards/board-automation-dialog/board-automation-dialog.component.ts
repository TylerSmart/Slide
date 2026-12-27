import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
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
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { catchError, forkJoin, of, startWith } from 'rxjs';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  AutomationActionType,
  AutomationActionTypes,
  AutomationTriggerType,
  AutomationTriggerTypes,
  BoardAutomationRuleDto,
  BoardWebhookDto,
  RecurrenceFrequencies,
  RecurrenceFrequency,
  RecurringCardRuleDto,
  WebhookFormat,
  WebhookFormats,
} from '../../../core/models/automation.models';
import {
  BoardDetailDto,
  CardPriorities,
  CardPriority,
  CardRecurrenceFrequencies,
  CardRecurrenceFrequency,
  ColumnStage,
  ColumnStages,
  RecurrenceIntervalUnit,
  RecurrenceIntervalUnits,
  RecurrenceMonthlyDayType,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinal,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPattern,
  RecurrenceMonthlyPatterns,
} from '../../../core/models/board.models';
import type { CardTemplateDto } from '../../../core/models/template.models';
import { AutomationService } from '../../../core/services/automation/automation.service';
import { TemplateService } from '../../../core/services/template/template.service';
import { formatRecurrenceCadence } from '../../../core/utils/board-features';
import { RecurrenceRuleValue } from '../../../core/utils/recurrence-presets';
import { RecurrencePickerComponent } from '../../../shared/components/recurrence-picker/recurrence-picker.component';

export interface BoardAutomationDialogData {
  readonly board: BoardDetailDto;
  readonly isOwner: boolean;
  readonly canEdit: boolean;
}

export interface BoardAutomationDialogResult {
  readonly mutated: boolean;
}

@Component({
  selector: 'app-board-automation-dialog',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatTabsModule,
    RecurrencePickerComponent,
  ],
  templateUrl: './board-automation-dialog.component.html',
  styleUrl: './board-automation-dialog.component.scss',
})
export class BoardAutomationDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly templateService = inject(TemplateService);
  private readonly automationService = inject(AutomationService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialogRef =
    inject<MatDialogRef<BoardAutomationDialogComponent, BoardAutomationDialogResult>>(MatDialogRef);
  private readonly data = inject<BoardAutomationDialogData>(MAT_DIALOG_DATA);

  protected readonly board = this.data.board;
  protected readonly isOwner = this.data.isOwner;
  protected readonly canEdit = this.data.canEdit;

  protected readonly priorities = CardPriorities;
  protected readonly stages = ColumnStages;
  protected readonly frequencies = RecurrenceFrequencies;
  protected readonly triggers = AutomationTriggerTypes;
  protected readonly actions = AutomationActionTypes;
  protected readonly webhookFormats = WebhookFormats;
  protected readonly tokenHint = '{{date}}, {{weekday}}';
  protected readonly standupPlaceholder = 'Standup {{date}}';
  protected readonly weeklyPlaceholder = 'Weekly Audit {{date}}';

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly mutated = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly cardTemplates = signal<CardTemplateDto[]>([]);
  protected readonly recurringRules = signal<RecurringCardRuleDto[]>([]);
  protected readonly automationRules = signal<BoardAutomationRuleDto[]>([]);
  protected readonly webhooks = signal<BoardWebhookDto[]>([]);
  protected readonly instantiateColumnId = signal<string>(this.board.columns[0]?.id ?? '');

  readonly cardTemplateForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    titlePattern: ['', [Validators.required, Validators.maxLength(300)]],
    descriptionMarkdown: [''],
    priority: [CardPriorities.None as CardPriority],
    labelIds: [[] as string[]],
    checklistTitle: [''],
    checklistItemsText: [''],
  });

  readonly recurringForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    titlePattern: ['', [Validators.required, Validators.maxLength(300)]],
    targetColumnId: [this.board.columns[0]?.id ?? '', [Validators.required]],
    frequency: [RecurrenceFrequencies.Weekly as RecurrenceFrequency],
    intervalDays: [7],
    intervalUnit: [RecurrenceIntervalUnits.Weeks as RecurrenceIntervalUnit],
    intervalValue: [1, [Validators.min(1), Validators.max(3650)]],
    daysOfWeek: [1 << new Date().getDay()],
    monthlyPattern: [RecurrenceMonthlyPatterns.DayOfMonth as RecurrenceMonthlyPattern],
    dayOfMonth: [null as number | null, [Validators.min(1), Validators.max(31)]],
    monthlyOrdinal: [RecurrenceMonthlyOrdinals.First as RecurrenceMonthlyOrdinal],
    monthlyDayType: [RecurrenceMonthlyDayTypes.Sunday as RecurrenceMonthlyDayType],
    cardTemplateId: [null as string | null],
    priority: [CardPriorities.Medium as CardPriority],
  });

  private readonly recurringFormSignal = toSignal(
    this.recurringForm.valueChanges.pipe(startWith(this.recurringForm.getRawValue())),
    { initialValue: this.recurringForm.getRawValue() },
  );

  protected readonly recurringPickerValue = computed<RecurrenceRuleValue>(() => {
    this.recurringFormSignal();
    const raw = this.recurringForm.getRawValue();
    return {
      frequency: this.mapRuleFreqToCardFreq(raw.frequency),
      intervalDays: raw.intervalDays,
      intervalUnit: raw.intervalUnit,
      intervalValue: raw.intervalValue,
      daysOfWeek: raw.daysOfWeek,
      dayOfMonth: raw.dayOfMonth,
      monthlyPattern: raw.monthlyPattern,
      monthlyOrdinal: raw.monthlyOrdinal,
      monthlyDayType: raw.monthlyDayType,
    };
  });

  readonly automationForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    triggerType: [AutomationTriggerTypes.CardCreated as AutomationTriggerType],
    triggerColumnId: [this.board.columns[0]?.id ?? null],
    triggerStage: [ColumnStages.Done as ColumnStage | null],
    actionType: [AutomationActionTypes.SetPriority as AutomationActionType],
    actionColumnId: [this.board.columns[0]?.id ?? null],
    actionLabelId: [this.board.labels[0]?.id ?? null],
    actionUserId: [this.board.members[0]?.userId ?? null],
    actionPriority: [CardPriorities.Urgent as CardPriority | null],
    actionMessage: [''],
  });

  readonly webhookForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    url: ['', [Validators.required, Validators.maxLength(2048)]],
    format: [WebhookFormats.GenericJson as WebhookFormat],
    secret: [''],
    eventsText: ['*'],
  });

  ngOnInit(): void {
    this.loadAll();
  }

  protected loadAll(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    forkJoin({
      cardTemplates: this.templateService
        .listCardTemplates(this.board.id)
        .pipe(catchError(() => of([] as CardTemplateDto[]))),
      recurringRules: this.automationService
        .listRecurringRules(this.board.id)
        .pipe(catchError(() => of([] as RecurringCardRuleDto[]))),
      automationRules: this.automationService
        .listAutomationRules(this.board.id)
        .pipe(catchError(() => of([] as BoardAutomationRuleDto[]))),
      webhooks: this.isOwner
        ? this.automationService
            .listWebhooks(this.board.id)
            .pipe(catchError(() => of([] as BoardWebhookDto[])))
        : of([] as BoardWebhookDto[]),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.cardTemplates.set(result.cardTemplates);
          this.recurringRules.set(result.recurringRules);
          this.automationRules.set(result.automationRules);
          this.webhooks.set(result.webhooks);
          this.loading.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Failed to load board automations.'));
          this.loading.set(false);
        },
      });
  }

  protected createCardTemplate(): void {
    if (this.cardTemplateForm.invalid || this.busy() || !this.canEdit) {
      return;
    }

    const raw = this.cardTemplateForm.getRawValue();
    const items = raw.checklistItemsText
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter((line) => line.length > 0);

    const checklists =
      raw.checklistTitle.trim() && items.length > 0
        ? [{ title: raw.checklistTitle.trim(), items }]
        : items.length > 0
          ? [{ title: 'Checklist', items }]
          : [];

    this.busy.set(true);
    this.errorMessage.set(null);

    this.templateService
      .createCardTemplate(this.board.id, {
        name: raw.name.trim(),
        titlePattern: raw.titlePattern.trim(),
        descriptionMarkdown: raw.descriptionMarkdown.trim() || null,
        priority: raw.priority,
        labelIds: raw.labelIds,
        checklists,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.cardTemplates.update((list) => [...list, created]);
          this.cardTemplateForm.reset({
            name: '',
            titlePattern: '',
            descriptionMarkdown: '',
            priority: CardPriorities.None,
            labelIds: [],
            checklistTitle: '',
            checklistItemsText: '',
          });
          this.busy.set(false);
          this.snackBar.open('Card template created.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create card template.'));
          this.busy.set(false);
        },
      });
  }

  protected instantiateCardTemplate(template: CardTemplateDto): void {
    const columnId = this.instantiateColumnId() || this.board.columns[0]?.id;
    if (!columnId || this.busy() || !this.canEdit) {
      return;
    }

    this.busy.set(true);
    this.templateService
      .instantiateCardTemplate(this.board.id, template.id, { columnId })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (card) => {
          this.busy.set(false);
          this.mutated.set(true);
          this.snackBar.open(`Created ${card.cardKey}: ${card.title}`, 'Close', { duration: 3000 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to instantiate card template.'));
          this.busy.set(false);
        },
      });
  }

  protected deleteCardTemplate(template: CardTemplateDto): void {
    if (this.busy() || !this.canEdit) {
      return;
    }

    this.busy.set(true);
    this.templateService
      .deleteCardTemplate(this.board.id, template.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.cardTemplates.update((list) => list.filter((item) => item.id !== template.id));
          this.busy.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete card template.'));
          this.busy.set(false);
        },
      });
  }

  protected createRecurringRule(): void {
    if (this.recurringForm.invalid || this.busy() || !this.canEdit) {
      return;
    }

    const raw = this.recurringForm.getRawValue();
    const isMonthly = raw.frequency === RecurrenceFrequencies.Monthly;
    const isCustom = raw.frequency === RecurrenceFrequencies.Custom;
    const isMonthlyOrYearlySchedule =
      isMonthly ||
      (isCustom &&
        (raw.intervalUnit === RecurrenceIntervalUnits.Months ||
          raw.intervalUnit === RecurrenceIntervalUnits.Years));
    const isWeeklySchedule =
      raw.frequency === RecurrenceFrequencies.Weekly ||
      (isCustom && raw.intervalUnit === RecurrenceIntervalUnits.Weeks);

    const rawDom =
      raw.dayOfMonth === null || raw.dayOfMonth === undefined ? null : Number(raw.dayOfMonth);
    const dayOfMonth =
      isMonthlyOrYearlySchedule &&
      raw.monthlyPattern === RecurrenceMonthlyPatterns.DayOfMonth &&
      rawDom !== null &&
      Number.isFinite(rawDom)
        ? Math.min(31, Math.max(1, Math.round(rawDom)))
        : null;
    this.busy.set(true);
    this.errorMessage.set(null);

    this.automationService
      .createRecurringRule(this.board.id, {
        name: raw.name.trim(),
        titlePattern: raw.titlePattern.trim(),
        priority: raw.priority,
        targetColumnId: raw.targetColumnId,
        cardTemplateId: raw.cardTemplateId || null,
        frequency: raw.frequency,
        intervalDays: Math.max(1, raw.intervalDays),
        intervalUnit: isCustom
          ? raw.intervalUnit
          : isWeeklySchedule
            ? RecurrenceIntervalUnits.Weeks
            : isMonthly
              ? RecurrenceIntervalUnits.Months
              : RecurrenceIntervalUnits.Days,
        intervalValue: isCustom ? Math.max(1, raw.intervalValue) : 1,
        daysOfWeek: isWeeklySchedule ? raw.daysOfWeek : 0,
        ...(isMonthlyOrYearlySchedule
          ? {
              dayOfMonth,
              monthlyPattern: raw.monthlyPattern,
              monthlyOrdinal:
                raw.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
                  ? raw.monthlyOrdinal
                  : null,
              monthlyDayType:
                raw.monthlyPattern === RecurrenceMonthlyPatterns.OrdinalWeekday
                  ? raw.monthlyDayType
                  : null,
            }
          : {}),
        isEnabled: true,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.recurringRules.update((list) => [...list, created]);
          this.recurringForm.reset({
            name: '',
            titlePattern: '',
            targetColumnId: this.board.columns[0]?.id ?? '',
            frequency: RecurrenceFrequencies.Weekly,
            intervalDays: 7,
            intervalUnit: RecurrenceIntervalUnits.Weeks,
            intervalValue: 1,
            daysOfWeek: 1 << new Date().getDay(),
            monthlyPattern: RecurrenceMonthlyPatterns.DayOfMonth,
            dayOfMonth: null,
            monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
            monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
            cardTemplateId: null,
            priority: CardPriorities.Medium,
          });
          this.busy.set(false);
          this.snackBar.open('Recurring card rule created.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create recurring rule.'));
          this.busy.set(false);
        },
      });
  }

  protected runRecurringNow(rule: RecurringCardRuleDto): void {
    if (this.busy() || !this.canEdit) {
      return;
    }

    this.busy.set(true);
    this.automationService
      .runRecurringRuleNow(this.board.id, rule.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (card) => {
          this.busy.set(false);
          this.mutated.set(true);
          this.snackBar.open(`Spawned ${card.cardKey}: ${card.title}`, 'Close', { duration: 3000 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to run recurring rule.'));
          this.busy.set(false);
        },
      });
  }

  protected toggleRecurringRule(rule: RecurringCardRuleDto): void {
    if (this.busy() || !this.canEdit) {
      return;
    }

    this.automationService
      .updateRecurringRule(this.board.id, rule.id, {
        name: rule.name,
        titlePattern: rule.titlePattern,
        descriptionMarkdown: rule.descriptionMarkdown,
        priority: rule.priority,
        targetColumnId: rule.targetColumnId,
        targetSwimlaneId: rule.targetSwimlaneId,
        cardTemplateId: rule.cardTemplateId,
        sourceCardId: rule.sourceCardId,
        frequency: rule.frequency,
        intervalDays: rule.intervalDays,
        intervalUnit: rule.intervalUnit ?? RecurrenceIntervalUnits.Days,
        intervalValue: rule.intervalValue ?? 1,
        daysOfWeek: rule.daysOfWeek ?? 0,
        dayOfMonth: rule.dayOfMonth ?? null,
        monthlyPattern: rule.monthlyPattern ?? RecurrenceMonthlyPatterns.DayOfMonth,
        monthlyOrdinal: rule.monthlyOrdinal ?? null,
        monthlyDayType: rule.monthlyDayType ?? null,
        isEnabled: !rule.isEnabled,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.recurringRules.update((list) =>
            list.map((item) => (item.id === updated.id ? updated : item)),
          );
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update recurring rule.'));
        },
      });
  }

  protected deleteRecurringRule(rule: RecurringCardRuleDto): void {
    if (this.busy() || !this.canEdit) {
      return;
    }

    this.automationService
      .deleteRecurringRule(this.board.id, rule.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.recurringRules.update((list) => list.filter((item) => item.id !== rule.id));
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete recurring rule.'));
        },
      });
  }

  protected createAutomationRule(): void {
    if (this.automationForm.invalid || this.busy() || !this.isOwner) {
      return;
    }

    const raw = this.automationForm.getRawValue();
    this.busy.set(true);
    this.errorMessage.set(null);

    this.automationService
      .createAutomationRule(this.board.id, {
        name: raw.name.trim(),
        isEnabled: true,
        triggerType: raw.triggerType,
        triggerColumnId:
          raw.triggerType === AutomationTriggerTypes.CardMovedToColumn ? raw.triggerColumnId : null,
        triggerStage:
          raw.triggerType === AutomationTriggerTypes.CardMovedToStage ? raw.triggerStage : null,
        actionType: raw.actionType,
        actionColumnId:
          raw.actionType === AutomationActionTypes.MoveToColumn ? raw.actionColumnId : null,
        actionLabelId: raw.actionType === AutomationActionTypes.AddLabel ? raw.actionLabelId : null,
        actionUserId:
          raw.actionType === AutomationActionTypes.AssignMember ? raw.actionUserId : null,
        actionPriority:
          raw.actionType === AutomationActionTypes.SetPriority ? raw.actionPriority : null,
        actionMessage:
          raw.actionType === AutomationActionTypes.SendNotification
            ? raw.actionMessage.trim()
            : null,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.automationRules.update((list) => [...list, created]);
          this.automationForm.patchValue({ name: '', actionMessage: '' });
          this.busy.set(false);
          this.snackBar.open('Automation rule created.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create automation rule.'));
          this.busy.set(false);
        },
      });
  }

  protected toggleAutomationRule(rule: BoardAutomationRuleDto): void {
    if (!this.isOwner) {
      return;
    }

    this.automationService
      .updateAutomationRule(this.board.id, rule.id, {
        name: rule.name,
        isEnabled: !rule.isEnabled,
        triggerType: rule.triggerType,
        triggerColumnId: rule.triggerColumnId,
        triggerStage: rule.triggerStage,
        actionType: rule.actionType,
        actionColumnId: rule.actionColumnId,
        actionLabelId: rule.actionLabelId,
        actionUserId: rule.actionUserId,
        actionPriority: rule.actionPriority,
        actionMessage: rule.actionMessage,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.automationRules.update((list) =>
            list.map((item) => (item.id === updated.id ? updated : item)),
          );
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update automation rule.'));
        },
      });
  }

  protected deleteAutomationRule(rule: BoardAutomationRuleDto): void {
    if (!this.isOwner) {
      return;
    }

    this.automationService
      .deleteAutomationRule(this.board.id, rule.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.automationRules.update((list) => list.filter((item) => item.id !== rule.id));
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete automation rule.'));
        },
      });
  }

  protected createWebhook(): void {
    if (this.webhookForm.invalid || this.busy() || !this.isOwner) {
      return;
    }

    const raw = this.webhookForm.getRawValue();
    const events = raw.eventsText
      .split(',')
      .map((s) => s.trim())
      .filter((s) => s.length > 0);

    this.busy.set(true);
    this.errorMessage.set(null);

    this.automationService
      .createWebhook(this.board.id, {
        name: raw.name.trim(),
        url: raw.url.trim(),
        format: raw.format,
        isEnabled: true,
        secret: raw.secret.trim() || null,
        events: events.length > 0 ? events : ['*'],
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.webhooks.update((list) => [...list, created]);
          this.webhookForm.reset({
            name: '',
            url: '',
            format: WebhookFormats.GenericJson,
            secret: '',
            eventsText: '*',
          });
          this.busy.set(false);
          this.snackBar.open('Webhook created.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create webhook.'));
          this.busy.set(false);
        },
      });
  }

  protected sendTestWebhook(hook: BoardWebhookDto): void {
    if (this.busy() || !this.isOwner) {
      return;
    }

    this.busy.set(true);
    this.automationService
      .sendTestWebhook(this.board.id, hook.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.busy.set(false);
          this.snackBar.open(
            result.success
              ? `Test delivered (HTTP ${result.statusCode}).`
              : `Delivery failed (${result.error ?? result.statusCode}).`,
            'Close',
            { duration: 3500 },
          );
          this.loadAll();
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to send webhook test.'));
          this.busy.set(false);
        },
      });
  }

  protected deleteWebhook(hook: BoardWebhookDto): void {
    if (!this.isOwner) {
      return;
    }

    this.automationService
      .deleteWebhook(this.board.id, hook.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.webhooks.update((list) => list.filter((item) => item.id !== hook.id));
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete webhook.'));
        },
      });
  }

  protected onRecurrencePickerChange(next: RecurrenceRuleValue): void {
    this.recurringForm.patchValue({
      frequency: this.mapCardFreqToRuleFreq(next.frequency),
      intervalDays: next.intervalDays,
      intervalUnit: next.intervalUnit,
      intervalValue: next.intervalValue,
      daysOfWeek: next.daysOfWeek,
      dayOfMonth: next.dayOfMonth,
      monthlyPattern: next.monthlyPattern,
      monthlyOrdinal: next.monthlyOrdinal ?? RecurrenceMonthlyOrdinals.First,
      monthlyDayType: next.monthlyDayType ?? RecurrenceMonthlyDayTypes.Sunday,
    });
  }

  protected onRecurrenceOnMoveToDone(): void {
    this.recurringForm.patchValue({
      frequency: RecurrenceFrequencies.OnMoveToDone,
    });
  }

  protected recurringMonthlyPreview(): string {
    this.recurringFormSignal();
    const raw = this.recurringForm.getRawValue();
    if (raw.frequency === RecurrenceFrequencies.OnMoveToDone) {
      return 'On Move to Done';
    }
    return formatRecurrenceCadence(
      this.mapRuleFreqToCardFreq(raw.frequency),
      raw.intervalDays,
      raw.intervalUnit,
      raw.intervalValue,
      raw.daysOfWeek,
      raw.dayOfMonth,
      raw.monthlyPattern,
      raw.monthlyOrdinal,
      raw.monthlyDayType,
    );
  }

  protected describeFrequency(rule: RecurringCardRuleDto): string {
    if (rule.frequency === RecurrenceFrequencies.OnMoveToDone) {
      return 'On Move to Done';
    }
    if (
      rule.frequency === RecurrenceFrequencies.Daily ||
      rule.frequency === RecurrenceFrequencies.Weekly ||
      rule.frequency === RecurrenceFrequencies.Monthly ||
      rule.frequency === RecurrenceFrequencies.Custom
    ) {
      return (
        formatRecurrenceCadence(
          this.mapRuleFreqToCardFreq(rule.frequency),
          rule.intervalDays,
          rule.intervalUnit ?? RecurrenceIntervalUnits.Days,
          rule.intervalValue ?? 1,
          rule.daysOfWeek ?? 0,
          rule.dayOfMonth,
          rule.monthlyPattern,
          rule.monthlyOrdinal,
          rule.monthlyDayType,
        ) || 'Scheduled'
      );
    }
    if (rule.frequency === RecurrenceFrequencies.CustomDays) {
      return `Every ${rule.intervalDays}d`;
    }
    return 'Scheduled';
  }

  private mapRuleFreqToCardFreq(freq: RecurrenceFrequency): CardRecurrenceFrequency {
    switch (freq) {
      case RecurrenceFrequencies.Daily:
        return CardRecurrenceFrequencies.Daily;
      case RecurrenceFrequencies.Weekly:
        return CardRecurrenceFrequencies.Weekly;
      case RecurrenceFrequencies.Monthly:
        return CardRecurrenceFrequencies.Monthly;
      case RecurrenceFrequencies.CustomDays:
        return CardRecurrenceFrequencies.CustomDays;
      case RecurrenceFrequencies.Custom:
        return CardRecurrenceFrequencies.Custom;
      default:
        return CardRecurrenceFrequencies.None;
    }
  }

  private mapCardFreqToRuleFreq(freq: CardRecurrenceFrequency): RecurrenceFrequency {
    switch (freq) {
      case CardRecurrenceFrequencies.Daily:
        return RecurrenceFrequencies.Daily;
      case CardRecurrenceFrequencies.Weekly:
        return RecurrenceFrequencies.Weekly;
      case CardRecurrenceFrequencies.Monthly:
        return RecurrenceFrequencies.Monthly;
      case CardRecurrenceFrequencies.CustomDays:
        return RecurrenceFrequencies.CustomDays;
      default:
        return RecurrenceFrequencies.Custom;
    }
  }

  protected describeTrigger(rule: BoardAutomationRuleDto): string {
    switch (rule.triggerType) {
      case AutomationTriggerTypes.CardCreated:
        return 'Card Created';
      case AutomationTriggerTypes.CardMovedToColumn: {
        const col = this.board.columns.find((c) => c.id === rule.triggerColumnId);
        return `Moved to ${col?.title ?? 'Column'}`;
      }
      case AutomationTriggerTypes.CardMovedToStage:
        return `Moved to Stage ${this.stageLabel(rule.triggerStage)}`;
      case AutomationTriggerTypes.ChecklistCompleted:
        return 'Checklist Completed';
      case AutomationTriggerTypes.DueDateApproaching:
        return 'Due Date Within 24h';
      default:
        return 'Trigger';
    }
  }

  protected describeAction(rule: BoardAutomationRuleDto): string {
    switch (rule.actionType) {
      case AutomationActionTypes.MoveToColumn: {
        const col = this.board.columns.find((c) => c.id === rule.actionColumnId);
        return `Move to ${col?.title ?? 'Column'}`;
      }
      case AutomationActionTypes.AddLabel: {
        const label = this.board.labels.find((l) => l.id === rule.actionLabelId);
        return `Add Label ${label?.name ?? ''}`;
      }
      case AutomationActionTypes.AssignMember: {
        const member = this.board.members.find((m) => m.userId === rule.actionUserId);
        return `Assign ${member?.username ?? 'Member'}`;
      }
      case AutomationActionTypes.AssignActorIfUnassigned:
        return 'Assign Actor (if unassigned)';
      case AutomationActionTypes.SetPriority:
        return `Set Priority ${this.priorityLabel(rule.actionPriority ?? CardPriorities.None)}`;
      case AutomationActionTypes.StopActiveTimers:
        return 'Stop Active Timers';
      case AutomationActionTypes.ArchiveCard:
        return 'Archive Card';
      case AutomationActionTypes.SendNotification:
        return `Notify "${rule.actionMessage ?? ''}"`;
      default:
        return 'Action';
    }
  }

  protected stageLabel(stage: ColumnStage | null): string {
    if (stage === ColumnStages.Backlog) {
      return 'Backlog';
    }
    if (stage === ColumnStages.Done) {
      return 'Done';
    }
    return 'Active';
  }

  protected priorityLabel(priority: CardPriority): string {
    switch (priority) {
      case CardPriorities.Urgent:
        return 'Urgent';
      case CardPriorities.High:
        return 'High';
      case CardPriorities.Medium:
        return 'Medium';
      case CardPriorities.Low:
        return 'Low';
      default:
        return 'None';
    }
  }

  protected close(): void {
    this.dialogRef.close({ mutated: this.mutated() });
  }
}
