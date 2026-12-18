import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatRippleModule } from '@angular/material/core';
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
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardColumnDto,
  ColumnStage,
  ColumnStages,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { ProjectWorkflowService } from '../../../core/services/project-workflow/project-workflow.service';
import { compareOrdinal } from '../../../core/utils/ordinal';

export interface WorkItemTypesDialogData {
  readonly boardId: string;
  readonly columns: readonly BoardColumnDto[];
  readonly types: readonly WorkItemTypeDto[];
  readonly canManageTypes: boolean;
}

const WORK_TYPE_ICONS = [
  'check_box',
  'bolt',
  'bookmark',
  'bug_report',
  'rocket_launch',
  'science',
  'support_agent',
  'flag',
];

const WORK_TYPE_COLORS = [
  '#2563eb',
  '#9333ea',
  '#16a34a',
  '#dc2626',
  '#d97706',
  '#0891b2',
  '#db2777',
  '#475569',
];

@Component({
  selector: 'app-work-item-types-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatRippleModule,
    MatSelectModule,
    MatTabsModule,
    MatTooltipModule,
  ],
  templateUrl: './work-item-types-dialog.component.html',
  styleUrl: './work-item-types-dialog.component.scss',
})
export class WorkItemTypesDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly workflowService = inject(ProjectWorkflowService);
  private readonly boardService = inject(BoardService);
  protected readonly dialogRef = inject(MatDialogRef<WorkItemTypesDialogComponent>);
  protected readonly data = inject<WorkItemTypesDialogData>(MAT_DIALOG_DATA);

  readonly changed = signal(false);
  protected readonly activeTab = signal<'types' | 'statuses'>('types');
  protected readonly types = signal<WorkItemTypeDto[]>([...this.data.types]);
  protected readonly statuses = signal<BoardColumnDto[]>(
    [...this.data.columns]
      .filter((c) => !c.isArchived)
      .sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly iconOptions = WORK_TYPE_ICONS;
  protected readonly colorOptions = WORK_TYPE_COLORS;
  protected readonly canManage = this.data.canManageTypes;

  protected readonly editingTypeId = signal<string | null>(this.data.types[0]?.id ?? null);
  protected readonly isCreating = signal<boolean>(this.data.types.length === 0);
  protected readonly selectedStatusIds = signal<Set<string>>(new Set());
  protected readonly saving = signal(false);
  protected readonly savingStatus = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly newStatusTitle = signal('');
  protected readonly newStatusStage = signal<ColumnStage>(ColumnStages.Active);
  protected readonly editingStatusId = signal<string | null>(null);
  protected readonly editStatusTitle = signal('');
  protected readonly editStatusStage = signal<ColumnStage>(ColumnStages.Active);

  protected readonly stageOptions: readonly { value: ColumnStage; label: string }[] = [
    { value: ColumnStages.Backlog, label: 'Backlog / Intake' },
    { value: ColumnStages.Active, label: 'In Progress / Active' },
    { value: ColumnStages.Done, label: 'Completed / Done' },
  ];

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(80)]],
    icon: ['check_box'],
    color: ['#2563eb'],
    hierarchyLevel: [{ value: 0, disabled: !this.canManage }],
    isDefault: [false],
    description: ['', [Validators.maxLength(500)]],
  });

  protected readonly selectedType = computed(
    () => this.types().find((t) => t.id === this.editingTypeId()) ?? null,
  );

  constructor() {
    const first = this.types()[0];
    if (first) {
      this.selectType(first);
    } else {
      this.startCreateNew();
    }
  }

  protected selectType(type: WorkItemTypeDto): void {
    this.isCreating.set(false);
    this.editingTypeId.set(type.id);
    this.errorMessage.set(null);
    this.form.reset({
      name: type.name,
      icon: type.icon,
      color: type.color,
      hierarchyLevel: type.hierarchyLevel,
      isDefault: type.isDefault,
      description: type.description ?? '',
    });

    const activeIds = this.statuses().map((s) => s.id);
    if (type.allowedStatusIds.length === 0) {
      this.selectedStatusIds.set(new Set(activeIds));
    } else {
      this.selectedStatusIds.set(
        new Set(type.allowedStatusIds.filter((id) => activeIds.includes(id))),
      );
    }
  }

  protected startCreateNew(): void {
    this.isCreating.set(true);
    this.editingTypeId.set(null);
    this.errorMessage.set(null);
    this.form.reset({
      name: '',
      icon: 'rocket_launch',
      color: '#0891b2',
      hierarchyLevel: 0,
      isDefault: false,
      description: '',
    });
    this.selectedStatusIds.set(new Set(this.statuses().map((s) => s.id)));
  }

  protected isStatusAllowed(statusId: string): boolean {
    return this.selectedStatusIds().has(statusId);
  }

  protected toggleStatus(statusId: string, checked: boolean): void {
    if (!this.canManage) {
      return;
    }
    this.selectedStatusIds.update((prev) => {
      const next = new Set(prev);
      if (checked) {
        next.add(statusId);
      } else {
        next.delete(statusId);
      }
      return next;
    });
  }

  protected saveType(): void {
    if (!this.canManage || this.saving()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const activeIds = this.statuses().map((s) => s.id);
    const chosen = activeIds.filter((id) => this.selectedStatusIds().has(id));
    if (activeIds.length > 0 && chosen.length === 0) {
      this.errorMessage.set('Select at least one allowed workflow status.');
      return;
    }

    // Empty allowedStatusIds on the API means unrestricted (all project statuses allowed).
    const allowedStatusIds = activeIds.length > 0 && chosen.length < activeIds.length ? chosen : [];

    const raw = this.form.getRawValue();
    this.saving.set(true);
    this.errorMessage.set(null);

    if (this.isCreating()) {
      this.workflowService
        .createWorkItemType(this.data.boardId, {
          name: raw.name.trim(),
          icon: raw.icon,
          color: raw.color,
          description: raw.description.trim() || null,
          hierarchyLevel: raw.hierarchyLevel,
          allowedStatusIds,
        })
        .subscribe({
          next: (created) => {
            this.saving.set(false);
            this.changed.set(true);
            this.types.update((list) => [...list, created]);
            this.selectType(created);
          },
          error: (err) => {
            this.saving.set(false);
            this.errorMessage.set(apiErrorMessage(err, 'Unable to create work item type.'));
          },
        });
      return;
    }

    const id = this.editingTypeId();
    if (!id) {
      this.saving.set(false);
      return;
    }

    this.workflowService
      .updateWorkItemType(this.data.boardId, id, {
        name: raw.name.trim(),
        icon: raw.icon,
        color: raw.color,
        description: raw.description.trim() || null,
        hierarchyLevel: raw.hierarchyLevel,
        isDefault: raw.isDefault,
        allowedStatusIds,
      })
      .subscribe({
        next: (updated) => {
          this.saving.set(false);
          this.changed.set(true);
          this.types.update((list) =>
            list.map((t) =>
              t.id === updated.id ? updated : updated.isDefault ? { ...t, isDefault: false } : t,
            ),
          );
          this.selectType(updated);
        },
        error: (err) => {
          this.saving.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update work item type.'));
        },
      });
  }

  protected deleteSelectedType(): void {
    const target = this.selectedType();
    if (!this.canManage || !target || this.types().length <= 1 || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.workflowService.deleteWorkItemType(this.data.boardId, target.id).subscribe({
      next: () => {
        this.saving.set(false);
        this.changed.set(true);
        const remaining = this.types().filter((t) => t.id !== target.id);
        this.types.set(remaining);
        if (remaining[0]) {
          this.selectType(remaining[0]);
        } else {
          this.startCreateNew();
        }
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete work item type.'));
      },
    });
  }

  protected addWorkflowStatus(): void {
    const title = this.newStatusTitle().trim();
    if (!this.canManage || !title || this.savingStatus()) {
      return;
    }

    this.savingStatus.set(true);
    this.errorMessage.set(null);
    this.boardService
      .createColumn(this.data.boardId, {
        title,
        stage: this.newStatusStage(),
      })
      .subscribe({
        next: (col) => {
          this.savingStatus.set(false);
          this.changed.set(true);
          this.statuses.update((list) => [...list, col]);
          this.newStatusTitle.set('');
          if (this.isCreating() || (this.selectedType()?.allowedStatusIds.length ?? 0) === 0) {
            this.selectedStatusIds.update((prev) => new Set([...prev, col.id]));
          }
        },
        error: (err) => {
          this.savingStatus.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to add workflow status.'));
        },
      });
  }

  protected startEditStatus(status: BoardColumnDto): void {
    if (!this.canManage || this.savingStatus()) {
      return;
    }
    this.editingStatusId.set(status.id);
    this.editStatusTitle.set(status.title);
    this.editStatusStage.set(status.stage);
    this.errorMessage.set(null);
  }

  protected cancelEditStatus(): void {
    this.editingStatusId.set(null);
    this.editStatusTitle.set('');
  }

  protected saveEditStatus(status: BoardColumnDto): void {
    const title = this.editStatusTitle().trim();
    if (!this.canManage || !title || this.savingStatus()) {
      return;
    }

    this.savingStatus.set(true);
    this.errorMessage.set(null);
    this.boardService
      .updateColumn(this.data.boardId, status.id, {
        title,
        stage: this.editStatusStage(),
        color: status.color,
        icon: status.icon,
        wipLimit: status.wipLimit,
        enforceWipLimit: status.enforceWipLimit,
        isCollapsed: status.isCollapsed,
      })
      .subscribe({
        next: (updated) => {
          this.savingStatus.set(false);
          this.changed.set(true);
          this.statuses.update((list) => list.map((s) => (s.id === updated.id ? updated : s)));
          this.editingStatusId.set(null);
          this.editStatusTitle.set('');
        },
        error: (err) => {
          this.savingStatus.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update workflow status.'));
        },
      });
  }

  protected moveWorkflowStatus(index: number, delta: -1 | 1): void {
    const list = this.statuses();
    const targetIndex = index + delta;
    if (!this.canManage || this.savingStatus() || targetIndex < 0 || targetIndex >= list.length) {
      return;
    }

    const moving = list[index];
    const neighbor = list[targetIndex];
    const request = delta < 0 ? { afterColumnId: neighbor.id } : { beforeColumnId: neighbor.id };

    this.savingStatus.set(true);
    this.errorMessage.set(null);
    this.boardService.moveColumn(this.data.boardId, moving.id, request).subscribe({
      next: (updated) => {
        this.savingStatus.set(false);
        this.changed.set(true);
        const nextList = [...this.statuses()];
        const currentIdx = nextList.findIndex((s) => s.id === moving.id);
        if (currentIdx >= 0) {
          nextList.splice(currentIdx, 1);
          nextList.splice(targetIndex, 0, updated);
          this.statuses.set(nextList);
        }
      },
      error: (err) => {
        this.savingStatus.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to reorder workflow status.'));
      },
    });
  }

  protected archiveWorkflowStatus(status: BoardColumnDto): void {
    if (!this.canManage || this.savingStatus() || this.statuses().length <= 1) {
      return;
    }

    this.savingStatus.set(true);
    this.errorMessage.set(null);
    this.boardService.archiveColumn(this.data.boardId, status.id).subscribe({
      next: () => {
        this.savingStatus.set(false);
        this.changed.set(true);
        this.statuses.update((list) => list.filter((s) => s.id !== status.id));
        this.selectedStatusIds.update((prev) => {
          const next = new Set(prev);
          next.delete(status.id);
          return next;
        });
        this.types.update((list) =>
          list.map((t) => ({
            ...t,
            allowedStatusIds: t.allowedStatusIds.filter((id) => id !== status.id),
          })),
        );
        if (this.editingStatusId() === status.id) {
          this.cancelEditStatus();
        }
      },
      error: (err) => {
        this.savingStatus.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to archive workflow status.'));
      },
    });
  }

  protected stageLabel(stage: ColumnStage): string {
    return this.stageOptions.find((s) => s.value === stage)?.label ?? 'Active';
  }
}
