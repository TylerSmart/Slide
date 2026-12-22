import { A11yModule } from '@angular/cdk/a11y';
import {
  CdkDrag,
  CdkDragDrop,
  CdkDragHandle,
  CdkDropList,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatRippleModule } from '@angular/material/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { apiErrorMessage } from '../../../core/api/api-error';
import { BoardLabelDto } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

export interface LabelManagerDialogData {
  readonly boardId: string;
  readonly labels: readonly BoardLabelDto[];
  readonly canEdit: boolean;
}

const LABEL_COLORS = [
  '#dc2626',
  '#ea580c',
  '#d97706',
  '#16a34a',
  '#0ea5e9',
  '#2563eb',
  '#9333ea',
  '#64748b',
];

@Component({
  selector: 'app-label-manager-dialog',
  imports: [
    A11yModule,
    ReactiveFormsModule,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatRippleModule,
    MatIconModule,
  ],
  templateUrl: './label-manager-dialog.component.html',
  styleUrl: './label-manager-dialog.component.scss',
})
export class LabelManagerDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly boardService = inject(BoardService);
  private readonly dialog = inject(MatDialog);
  protected readonly dialogRef = inject(MatDialogRef<LabelManagerDialogComponent>);
  protected readonly data = inject<LabelManagerDialogData>(MAT_DIALOG_DATA);

  protected readonly colorOptions = LABEL_COLORS;
  protected readonly labels = signal<BoardLabelDto[]>([...this.data.labels]);
  protected readonly editingLabelId = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(60)]],
    color: ['#2563eb', [Validators.required]],
  });

  protected selectColor(color: string): void {
    this.form.controls.color.setValue(color);
  }

  protected startEdit(label: BoardLabelDto): void {
    this.editingLabelId.set(label.id);
    this.form.setValue({ name: label.name, color: label.color });
    this.errorMessage.set(null);
  }

  protected cancelEdit(): void {
    this.editingLabelId.set(null);
    this.form.reset({ name: '', color: '#2563eb' });
    this.errorMessage.set(null);
  }

  protected submit(): void {
    if (!this.data.canEdit || this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const editingId = this.editingLabelId();
    this.busy.set(true);
    this.errorMessage.set(null);

    if (editingId) {
      this.boardService
        .updateLabel(this.data.boardId, editingId, { name: raw.name.trim(), color: raw.color })
        .subscribe({
          next: (updated) => {
            this.labels.update((items) => items.map((l) => (l.id === updated.id ? updated : l)));
            this.busy.set(false);
            this.cancelEdit();
          },
          error: (err) => {
            this.busy.set(false);
            this.errorMessage.set(apiErrorMessage(err, 'Unable to update label.'));
          },
        });
      return;
    }

    this.boardService
      .createLabel(this.data.boardId, { name: raw.name.trim(), color: raw.color })
      .subscribe({
        next: (created) => {
          this.labels.update((items) => [...items, created]);
          this.busy.set(false);
          this.form.reset({ name: '', color: '#2563eb' });
        },
        error: (err) => {
          this.busy.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create label.'));
        },
      });
  }

  protected onLabelDrop(event: CdkDragDrop<BoardLabelDto[]>): void {
    if (!this.data.canEdit || this.busy() || event.previousIndex === event.currentIndex) {
      return;
    }
    const previous = [...this.labels()];
    const next = [...previous];
    moveItemInArray(next, event.previousIndex, event.currentIndex);
    this.persistLabelOrder(next, previous);
  }

  protected moveLabel(index: number, delta: -1 | 1): void {
    const targetIndex = index + delta;
    const previous = [...this.labels()];
    if (!this.data.canEdit || this.busy() || targetIndex < 0 || targetIndex >= previous.length) {
      return;
    }
    const next = [...previous];
    moveItemInArray(next, index, targetIndex);
    this.persistLabelOrder(next, previous);
  }

  private persistLabelOrder(next: BoardLabelDto[], previous: BoardLabelDto[]): void {
    this.labels.set(next);
    this.busy.set(true);
    this.errorMessage.set(null);

    this.boardService
      .reorderLabels(this.data.boardId, { labelIds: next.map((l) => l.id) })
      .subscribe({
        next: (reordered) => {
          this.labels.set(reordered);
          this.busy.set(false);
        },
        error: (err) => {
          this.labels.set(previous);
          this.busy.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to reorder labels.'));
        },
      });
  }

  protected deleteLabel(label: BoardLabelDto): void {
    if (!this.data.canEdit || this.busy()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: 'Delete Label',
        message: `Remove label "${label.name}" from this board and all cards?`,
        confirmText: 'Delete',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.busy.set(true);
      this.boardService.deleteLabel(this.data.boardId, label.id).subscribe({
        next: () => {
          this.labels.update((items) => items.filter((l) => l.id !== label.id));
          if (this.editingLabelId() === label.id) {
            this.cancelEdit();
          }
          this.busy.set(false);
        },
        error: (err) => {
          this.busy.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete label.'));
        },
      });
    });
  }
}
