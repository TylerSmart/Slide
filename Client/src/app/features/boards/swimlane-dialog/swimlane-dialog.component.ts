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
import { apiErrorMessage } from '../../../core/api/api-error';
import { BoardSwimlaneDto } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';

export interface SwimlaneDialogData {
  readonly boardId: string;
  readonly swimlane?: BoardSwimlaneDto | null;
}

const LANE_COLORS = ['#6366f1', '#0ea5e9', '#14b8a6', '#d97706', '#ec4899', '#64748b'];

@Component({
  selector: 'app-swimlane-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatRippleModule,
    MatIconModule,
  ],
  templateUrl: './swimlane-dialog.component.html',
  styleUrl: './swimlane-dialog.component.scss',
})
export class SwimlaneDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly boardService = inject(BoardService);
  protected readonly dialogRef = inject(MatDialogRef<SwimlaneDialogComponent>);
  protected readonly data = inject<SwimlaneDialogData>(MAT_DIALOG_DATA);

  protected readonly colorOptions = LANE_COLORS;
  protected readonly isEdit = Boolean(this.data.swimlane);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    title: [this.data.swimlane?.title ?? '', [Validators.required, Validators.maxLength(120)]],
    color: [this.data.swimlane?.color ?? '#6366f1'],
  });

  protected selectColor(color: string): void {
    this.form.controls.color.setValue(color);
  }

  protected submit(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    const raw = this.form.getRawValue();

    const request$ = this.data.swimlane
      ? this.boardService.updateSwimlane(this.data.boardId, this.data.swimlane.id, {
          title: raw.title.trim(),
          color: raw.color || null,
          isCollapsed: this.data.swimlane.isCollapsed,
        })
      : this.boardService.createSwimlane(this.data.boardId, {
          title: raw.title.trim(),
          color: raw.color || null,
        });

    request$.subscribe({
      next: (lane) => {
        this.saving.set(false);
        this.dialogRef.close(lane);
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to save swimlane.'));
      },
    });
  }
}
