import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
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
import { MatSelectModule } from '@angular/material/select';
import { apiErrorMessage } from '../../../core/api/api-error';
import type { BoardDetailDto, BoardFolderDto } from '../../../core/models/board.models';
import { PortabilityService } from '../../../core/services/portability/portability.service';

export interface BoardJsonImportDialogData {
  readonly folders?: readonly BoardFolderDto[];
  readonly defaultFolderId?: string | null;
}

@Component({
  selector: 'app-board-json-import-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './board-json-import-dialog.component.html',
  styleUrl: './board-json-import-dialog.component.scss',
})
export class BoardJsonImportDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly portabilityService = inject(PortabilityService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialogRef =
    inject<MatDialogRef<BoardJsonImportDialogComponent, BoardDetailDto>>(MatDialogRef);
  private readonly data = inject<BoardJsonImportDialogData | null>(MAT_DIALOG_DATA, {
    optional: true,
  });

  protected readonly folders = this.data?.folders ?? [];
  protected readonly selectedFileName = signal<string | null>(null);
  protected readonly selectedZipFile = signal<File | null>(null);
  protected readonly jsonText = signal('');
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    titleOverride: ['', [Validators.maxLength(160)]],
    keyPrefixOverride: ['', [Validators.maxLength(10)]],
    folderId: [this.data?.defaultFolderId ?? null],
  });

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) {
      return;
    }

    this.selectedFileName.set(file.name);
    this.errorMessage.set(null);
    if (file.name.toLowerCase().endsWith('.zip')) {
      this.selectedZipFile.set(file);
      this.jsonText.set('');
      return;
    }

    this.selectedZipFile.set(null);
    void file.text().then((text) => {
      this.jsonText.set(text);
    });
  }

  protected onJsonTextInput(value: string): void {
    if (value.trim()) {
      this.selectedZipFile.set(null);
    }
    this.jsonText.set(value);
  }

  protected canSubmit(): boolean {
    return (
      !this.submitting() && (this.selectedZipFile() !== null || this.jsonText().trim().length > 0)
    );
  }

  protected submit(): void {
    if (!this.canSubmit()) {
      return;
    }

    const raw = this.form.getRawValue();
    const zipFile = this.selectedZipFile();
    if (zipFile) {
      this.submitting.set(true);
      this.errorMessage.set(null);
      this.portabilityService
        .importBoardZip(zipFile, {
          titleOverride: raw.titleOverride.trim() || null,
          keyPrefixOverride: raw.keyPrefixOverride.trim() || null,
          folderId: raw.folderId || null,
        })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (created) => {
            this.submitting.set(false);
            this.dialogRef.close(created);
          },
          error: (err) => {
            this.errorMessage.set(
              apiErrorMessage(err, 'Unable to import Slide archive (.slide.zip).'),
            );
            this.submitting.set(false);
          },
        });
      return;
    }

    let parsed: unknown;
    try {
      parsed = JSON.parse(this.jsonText());
    } catch {
      this.errorMessage.set('Invalid JSON format. Please provide a valid .slide.json backup.');
      return;
    }

    if (!parsed || typeof parsed !== 'object') {
      this.errorMessage.set('JSON payload must be a Slide board backup object.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.portabilityService
      .importBoardJson({
        backup: parsed,
        titleOverride: raw.titleOverride.trim() || null,
        keyPrefixOverride: raw.keyPrefixOverride.trim() || null,
        folderId: raw.folderId || null,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.submitting.set(false);
          this.dialogRef.close(created);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to import Slide JSON backup.'));
          this.submitting.set(false);
        },
      });
  }
}
