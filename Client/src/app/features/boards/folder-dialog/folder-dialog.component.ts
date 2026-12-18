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
import { BoardFolderDto } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';

export interface FolderDialogData {
  readonly folder?: BoardFolderDto | null;
}

const FOLDER_COLORS = ['#2563eb', '#0ea5e9', '#16a34a', '#d97706', '#dc2626', '#9333ea', '#64748b'];

@Component({
  selector: 'app-folder-dialog',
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
  templateUrl: './folder-dialog.component.html',
  styleUrl: './folder-dialog.component.scss',
})
export class FolderDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly boardService = inject(BoardService);
  protected readonly dialogRef = inject(MatDialogRef<FolderDialogComponent>);
  protected readonly data = inject<FolderDialogData | null>(MAT_DIALOG_DATA, { optional: true });

  protected readonly colorOptions = FOLDER_COLORS;
  protected readonly isEdit = Boolean(this.data?.folder);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: [this.data?.folder?.name ?? '', [Validators.required, Validators.maxLength(100)]],
    color: [this.data?.folder?.color ?? '#2563eb'],
    sortOrder: [this.data?.folder?.sortOrder ?? 0],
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
    const request$ = this.data?.folder
      ? this.boardService.updateFolder(this.data.folder.id, {
          name: raw.name.trim(),
          color: raw.color || null,
          sortOrder: Number(raw.sortOrder) || 0,
        })
      : this.boardService.createFolder({
          name: raw.name.trim(),
          color: raw.color || null,
        });

    request$.subscribe({
      next: (folder) => {
        this.saving.set(false);
        this.dialogRef.close(folder);
      },
      error: (err) => {
        this.saving.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to save folder.'));
      },
    });
  }
}
