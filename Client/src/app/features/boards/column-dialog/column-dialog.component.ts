import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatRippleModule } from '@angular/material/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { apiErrorMessage } from '../../../core/api/api-error';
import { BoardColumnDto, ColumnStage, ColumnStages } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';

export interface ColumnDialogData {
  readonly boardId: string;
  readonly column?: BoardColumnDto | null;
}

const COLUMN_COLORS = ['#64748b', '#2563eb', '#0ea5e9', '#d97706', '#16a34a', '#9333ea', '#dc2626'];

@Component({
  selector: 'app-column-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatRippleModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatIconModule,
  ],
  templateUrl: './column-dialog.component.html',
  styleUrl: './column-dialog.component.scss',
})
export class ColumnDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly boardService = inject(BoardService);
  protected readonly dialogRef = inject(MatDialogRef<ColumnDialogComponent>);
  protected readonly data = inject<ColumnDialogData>(MAT_DIALOG_DATA);

  protected readonly colorOptions = COLUMN_COLORS;
  protected readonly isEdit = Boolean(this.data.column);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly stageOptions: readonly { value: ColumnStage; label: string }[] = [
    { value: ColumnStages.Backlog, label: 'Backlog (Pre-work)' },
    { value: ColumnStages.Active, label: 'Active (In Flight)' },
    { value: ColumnStages.Done, label: 'Done (Completed)' },
  ];

  protected readonly form = this.fb.nonNullable.group({
    title: [this.data.column?.title ?? '', [Validators.required, Validators.maxLength(120)]],
    stage: [this.data.column?.stage ?? ColumnStages.Active],
    color: [this.data.column?.color ?? '#2563eb'],
    wipLimit: [this.data.column?.wipLimit ?? (null as number | null)],
    enforceWipLimit: [this.data.column?.enforceWipLimit ?? false],
  });

  protected selectColor(color: string): void {
    this.form.controls.color.setValue(color);
  }

  protected submit(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const parsedWip =
      raw.wipLimit !== null && raw.wipLimit !== undefined && String(raw.wipLimit).trim() !== ''
        ? Number(raw.wipLimit)
        : null;

    if (parsedWip !== null && (!Number.isInteger(parsedWip) || parsedWip < 1 || parsedWip > 9999)) {
      this.errorMessage.set('WIP limit must be a whole number between 1 and 9999.');
      return;
    }

    if (raw.enforceWipLimit && parsedWip === null) {
      this.errorMessage.set(
        'Specify a WIP limit (1 or higher) when strict WIP blocking is enabled.',
      );
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    const request$ = this.data.column
      ? this.boardService.updateColumn(this.data.boardId, this.data.column.id, {
          title: raw.title.trim(),
          stage: raw.stage,
          color: raw.color || null,
          icon: this.data.column.icon,
          wipLimit: parsedWip,
          enforceWipLimit: raw.enforceWipLimit,
          isCollapsed: this.data.column.isCollapsed,
        })
      : this.boardService.createColumn(this.data.boardId, {
          title: raw.title.trim(),
          stage: raw.stage,
          color: raw.color || null,
          wipLimit: parsedWip,
          enforceWipLimit: raw.enforceWipLimit,
        });

    request$.subscribe({
      next: (column) => {
        this.saving.set(false);
        this.dialogRef.close(column);
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to save column.'));
      },
    });
  }
}
