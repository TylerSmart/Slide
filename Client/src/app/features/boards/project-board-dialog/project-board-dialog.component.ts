import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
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
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardColumnDto,
  ProjectBoardDto,
  WorkItemTypeDto,
} from '../../../core/models/board.models';
import { ProjectWorkflowService } from '../../../core/services/project-workflow/project-workflow.service';
import { compareOrdinal } from '../../../core/utils/ordinal';

export interface ProjectBoardDialogData {
  readonly boardId: string;
  readonly statuses: readonly BoardColumnDto[];
  readonly workItemTypes: readonly WorkItemTypeDto[];
  readonly projectBoard?: ProjectBoardDto | null;
}

export interface ProjectBoardDialogResult {
  readonly board?: ProjectBoardDto;
  readonly deletedBoardId?: string;
}

interface EditableBoardColumn {
  readonly key: string;
  title: string;
  wipLimit: number | null;
  enforceWipLimit: boolean;
  mappedStatusIds: string[];
}

const SUB_BOARD_ICONS = [
  'view_kanban',
  'bug_report',
  'bolt',
  'dashboard',
  'splitscreen',
  'checklist',
];

@Component({
  selector: 'app-project-board-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatChipsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
  ],
  templateUrl: './project-board-dialog.component.html',
  styleUrl: './project-board-dialog.component.scss',
})
export class ProjectBoardDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly workflowService = inject(ProjectWorkflowService);
  protected readonly dialogRef = inject(MatDialogRef<ProjectBoardDialogComponent>);
  protected readonly data = inject<ProjectBoardDialogData>(MAT_DIALOG_DATA);

  protected readonly iconOptions = SUB_BOARD_ICONS;
  protected readonly activeStatuses = [...this.data.statuses]
    .filter((s) => !s.isArchived)
    .sort((a, b) => compareOrdinal(a.position, b.position));
  protected readonly existing = this.data.projectBoard ?? null;
  protected readonly isEdit = Boolean(this.existing);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly selectedTypeIds = signal<Set<string>>(
    new Set(this.existing?.filteredWorkItemTypeIds ?? []),
  );

  private colCounter = 0;
  private columnsManuallyCustomized = false;

  protected readonly columns = signal<EditableBoardColumn[]>(this.buildInitialColumns());

  protected readonly form = this.fb.nonNullable.group({
    name: [this.existing?.name ?? '', [Validators.required, Validators.maxLength(120)]],
    description: [this.existing?.description ?? '', [Validators.maxLength(500)]],
    icon: [this.existing?.icon ?? 'view_kanban'],
  });

  protected isTypeSelected(typeId: string): boolean {
    return this.selectedTypeIds().has(typeId);
  }

  protected setTypeSelected(typeId: string, selected: boolean): void {
    this.selectedTypeIds.update((prev) => {
      const next = new Set(prev);
      if (selected) {
        next.add(typeId);
      } else {
        next.delete(typeId);
      }
      return next;
    });
    if (!this.isEdit && !this.columnsManuallyCustomized) {
      this.syncColumnsToAllowedStatuses();
    }
  }

  protected toggleType(typeId: string): void {
    this.setTypeSelected(typeId, !this.selectedTypeIds().has(typeId));
  }

  protected clearTypeFilter(): void {
    this.selectedTypeIds.set(new Set());
    if (!this.isEdit && !this.columnsManuallyCustomized) {
      this.syncColumnsToAllowedStatuses();
    }
  }

  protected syncColumnsToAllowedStatuses(): void {
    const allowed = this.resolveScopedAllowedStatuses();
    this.columns.set(
      allowed.map((s) => ({
        key: `col-${++this.colCounter}`,
        title: s.title,
        wipLimit: s.wipLimit,
        enforceWipLimit: s.enforceWipLimit,
        mappedStatusIds: [s.id],
      })),
    );
    this.columnsManuallyCustomized = false;
  }

  protected addColumn(): void {
    this.columnsManuallyCustomized = true;
    const firstStatusId = this.activeStatuses[0]?.id;
    this.columns.update((list) => [
      ...list,
      {
        key: `col-${++this.colCounter}`,
        title: `Column ${list.length + 1}`,
        wipLimit: null,
        enforceWipLimit: false,
        mappedStatusIds: firstStatusId ? [firstStatusId] : [],
      },
    ]);
  }

  protected removeColumn(key: string): void {
    if (this.columns().length <= 1) {
      return;
    }
    this.columnsManuallyCustomized = true;
    this.columns.update((list) => list.filter((c) => c.key !== key));
  }

  protected moveColumn(index: number, delta: -1 | 1): void {
    const targetIndex = index + delta;
    const list = [...this.columns()];
    if (targetIndex < 0 || targetIndex >= list.length) {
      return;
    }
    this.columnsManuallyCustomized = true;
    const [item] = list.splice(index, 1);
    list.splice(targetIndex, 0, item);
    this.columns.set(list);
  }

  protected updateColumnTitle(key: string, title: string): void {
    this.columnsManuallyCustomized = true;
    this.columns.update((list) => list.map((c) => (c.key === key ? { ...c, title } : c)));
  }

  protected updateColumnWip(key: string, rawValue: string): void {
    this.columnsManuallyCustomized = true;
    const parsed = rawValue.trim() ? Number(rawValue) : null;
    const wipLimit =
      parsed !== null && Number.isFinite(parsed) && parsed > 0 ? Math.floor(parsed) : null;
    this.columns.update((list) =>
      list.map((c) =>
        c.key === key
          ? { ...c, wipLimit, enforceWipLimit: wipLimit !== null ? c.enforceWipLimit : false }
          : c,
      ),
    );
  }

  protected toggleColumnStrictWip(key: string, checked: boolean): void {
    this.columns.update((list) =>
      list.map((c) => (c.key === key ? { ...c, enforceWipLimit: checked } : c)),
    );
  }

  protected toggleMappedStatus(key: string, statusId: string, checked: boolean): void {
    this.columnsManuallyCustomized = true;
    this.columns.update((list) =>
      list.map((c) => {
        if (c.key !== key) {
          return c;
        }
        const next = new Set(c.mappedStatusIds);
        if (checked) {
          next.add(statusId);
        } else {
          next.delete(statusId);
        }
        return { ...c, mappedStatusIds: [...next] };
      }),
    );
  }

  protected save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const cols = this.columns();
    if (cols.length === 0) {
      this.errorMessage.set('Add at least one column.');
      return;
    }

    for (const col of cols) {
      if (!col.title.trim()) {
        this.errorMessage.set('Every column must have a title.');
        return;
      }
      if (col.mappedStatusIds.length === 0) {
        this.errorMessage.set(`Column "${col.title.trim()}" must map at least one status.`);
        return;
      }
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    const raw = this.form.getRawValue();
    const filteredWorkItemTypeIds = [...this.selectedTypeIds()];
    const columnInputs = cols.map((c) => ({
      title: c.title.trim(),
      mappedStatusIds: c.mappedStatusIds,
      wipLimit: c.wipLimit,
      enforceWipLimit: c.enforceWipLimit && c.wipLimit !== null,
      isCollapsed: false,
    }));

    const obs$ = this.existing
      ? this.workflowService.updateSubBoard(this.data.boardId, this.existing.id, {
          name: raw.name.trim(),
          description: raw.description.trim() || null,
          icon: raw.icon,
          filteredWorkItemTypeIds,
          columns: columnInputs,
        })
      : this.workflowService.createSubBoard(this.data.boardId, {
          name: raw.name.trim(),
          description: raw.description.trim() || null,
          icon: raw.icon,
          filteredWorkItemTypeIds,
          columns: columnInputs,
        });

    obs$.subscribe({
      next: (saved) => {
        this.saving.set(false);
        const result: ProjectBoardDialogResult = { board: saved };
        this.dialogRef.close(result);
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to save board configuration.'));
      },
    });
  }

  protected deleteBoard(): void {
    if (!this.existing || this.existing.isDefault || this.saving()) {
      return;
    }
    this.saving.set(true);
    this.workflowService.deleteSubBoard(this.data.boardId, this.existing.id).subscribe({
      next: () => {
        this.saving.set(false);
        const result: ProjectBoardDialogResult = { deletedBoardId: this.existing!.id };
        this.dialogRef.close(result);
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete board.'));
      },
    });
  }

  private resolveScopedAllowedStatuses(): readonly BoardColumnDto[] {
    const selectedIds = this.selectedTypeIds();
    if (selectedIds.size === 0) {
      return this.activeStatuses;
    }
    const selectedTypes = this.data.workItemTypes.filter((t) => selectedIds.has(t.id));
    if (selectedTypes.length === 0 || selectedTypes.some((t) => t.allowedStatusIds.length === 0)) {
      return this.activeStatuses;
    }
    const union = new Set<string>(selectedTypes.flatMap((t) => t.allowedStatusIds));
    const matched = this.activeStatuses.filter((s) => union.has(s.id));
    return matched.length > 0 ? matched : this.activeStatuses;
  }

  private buildInitialColumns(): EditableBoardColumn[] {
    if (this.existing && this.existing.columns.length > 0) {
      return this.existing.columns.map((c) => ({
        key: `col-${++this.colCounter}`,
        title: c.title,
        wipLimit: c.wipLimit,
        enforceWipLimit: c.enforceWipLimit,
        mappedStatusIds: [...c.mappedStatusIds],
      }));
    }

    return this.activeStatuses.map((s) => ({
      key: `col-${++this.colCounter}`,
      title: s.title,
      wipLimit: s.wipLimit,
      enforceWipLimit: s.enforceWipLimit,
      mappedStatusIds: [s.id],
    }));
  }
}
