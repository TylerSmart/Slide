import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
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
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { apiErrorMessage } from '../../../core/api/api-error';
import type { BoardDetailDto } from '../../../core/models/board.models';
import type { CsvImportResultDto } from '../../../core/models/portability.models';
import { PortabilityService } from '../../../core/services/portability/portability.service';

export interface BoardPortabilityDialogData {
  readonly board: BoardDetailDto;
  readonly canEdit: boolean;
}

export interface BoardPortabilityDialogResult {
  readonly mutated: boolean;
}

export function extractCsvHeaders(csvText: string): string[] {
  const cleaned = csvText.startsWith('\uFEFF') ? csvText.slice(1) : csvText;
  const firstLineEnd = cleaned.search(/\r?\n/);
  const firstLine = (firstLineEnd >= 0 ? cleaned.slice(0, firstLineEnd) : cleaned).trim();
  if (!firstLine) {
    return [];
  }

  const headers: string[] = [];
  let cell = '';
  let inQuotes = false;

  for (let i = 0; i < firstLine.length; i++) {
    const ch = firstLine[i];
    if (inQuotes) {
      if (ch === '"') {
        if (firstLine[i + 1] === '"') {
          cell += '"';
          i++;
        } else {
          inQuotes = false;
        }
      } else {
        cell += ch;
      }
    } else if (ch === '"') {
      inQuotes = true;
    } else if (ch === ',') {
      headers.push(cell.trim());
      cell = '';
    } else {
      cell += ch;
    }
  }
  headers.push(cell.trim());
  return headers.filter((h) => h.length > 0);
}

@Component({
  selector: 'app-board-portability-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTabsModule,
  ],
  templateUrl: './board-portability-dialog.component.html',
  styleUrl: './board-portability-dialog.component.scss',
})
export class BoardPortabilityDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly portabilityService = inject(PortabilityService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialogRef =
    inject<MatDialogRef<BoardPortabilityDialogComponent, BoardPortabilityDialogResult>>(
      MatDialogRef,
    );
  private readonly data = inject<BoardPortabilityDialogData>(MAT_DIALOG_DATA);

  protected readonly board = this.data.board;
  protected readonly canEdit = this.data.canEdit;

  protected readonly busy = signal(false);
  protected readonly mutated = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly selectedCsvFileName = signal<string | null>(null);
  protected readonly csvText = signal('');
  protected readonly csvHeaders = computed(() => extractCsvHeaders(this.csvText()));
  protected readonly importResult = signal<CsvImportResultDto | null>(null);

  readonly csvForm = this.fb.nonNullable.group({
    titleColumn: ['', [Validators.required]],
    descriptionColumn: [null as string | null],
    columnNameColumn: [null as string | null],
    priorityColumn: [null as string | null],
    dueDateColumn: [null as string | null],
    startDateColumn: [null as string | null],
    storyPointsColumn: [null as string | null],
    labelsColumn: [null as string | null],
    defaultColumnId: [this.board.columns[0]?.id ?? null],
    createMissingColumns: [true],
    createMissingLabels: [true],
  });

  protected exportFile(kind: 'json' | 'zip' | 'csv' | 'markdown'): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);

    const request$ =
      kind === 'zip'
        ? this.portabilityService.exportBoardZip(this.board.id)
        : kind === 'json'
          ? this.portabilityService.exportBoardJson(this.board.id)
          : kind === 'csv'
            ? this.portabilityService.exportBoardCsv(this.board.id)
            : this.portabilityService.exportBoardMarkdown(this.board.id);

    const ext =
      kind === 'zip' ? 'slide.zip' : kind === 'json' ? 'slide.json' : kind === 'csv' ? 'csv' : 'md';
    const fileName = `${this.board.keyPrefix.toLowerCase()}-board.${ext}`;

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (blob) => {
        this.busy.set(false);
        this.triggerDownload(blob, fileName);
        this.snackBar.open(`Exported ${fileName}`, 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.errorMessage.set(apiErrorMessage(err, 'Unable to export board.'));
        this.busy.set(false);
      },
    });
  }

  protected onCsvInput(value: string): void {
    this.csvText.set(value);
    this.applySmartColumnDefaults(extractCsvHeaders(value));
  }

  protected onCsvFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) {
      return;
    }

    this.selectedCsvFileName.set(file.name);
    void file.text().then((text) => {
      this.onCsvInput(text);
    });
  }

  protected submitCsvImport(): void {
    if (!this.canEdit || this.csvForm.invalid || this.busy() || !this.csvText().trim()) {
      return;
    }

    const raw = this.csvForm.getRawValue();
    this.busy.set(true);
    this.errorMessage.set(null);
    this.importResult.set(null);

    this.portabilityService
      .importBoardCsv(this.board.id, {
        csvContent: this.csvText(),
        mapping: {
          titleColumn: raw.titleColumn,
          descriptionColumn: raw.descriptionColumn,
          columnNameColumn: raw.columnNameColumn,
          priorityColumn: raw.priorityColumn,
          dueDateColumn: raw.dueDateColumn,
          startDateColumn: raw.startDateColumn,
          storyPointsColumn: raw.storyPointsColumn,
          labelsColumn: raw.labelsColumn,
        },
        defaultColumnId: raw.defaultColumnId,
        createMissingColumns: raw.createMissingColumns,
        createMissingLabels: raw.createMissingLabels,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.busy.set(false);
          this.importResult.set(result);
          if (
            result.importedCardCount > 0 ||
            result.createdColumnCount > 0 ||
            result.createdLabelCount > 0
          ) {
            this.mutated.set(true);
          }
          this.snackBar.open(`Imported ${result.importedCardCount} card(s) from CSV.`, 'Close', {
            duration: 3000,
          });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'CSV import failed.'));
          this.busy.set(false);
        },
      });
  }

  protected close(): void {
    this.dialogRef.close({ mutated: this.mutated() });
  }

  private applySmartColumnDefaults(headers: readonly string[]): void {
    if (headers.length === 0) {
      return;
    }

    const findMatch = (candidates: readonly string[]): string | null =>
      headers.find((h) => candidates.includes(h.trim().toLowerCase())) ?? null;

    this.csvForm.patchValue({
      titleColumn: findMatch(['title', 'cardtitle', 'card title', 'name', 'summary']) ?? headers[0],
      descriptionColumn: findMatch(['description', 'desc', 'body', 'notes']),
      columnNameColumn: findMatch(['column', 'targetcolumn', 'status', 'stage', 'list']),
      priorityColumn: findMatch(['priority', 'prio', 'severity']),
      dueDateColumn: findMatch(['duedate', 'due date', 'due']),
      startDateColumn: findMatch(['startdate', 'start date', 'start']),
      storyPointsColumn: findMatch(['storypoints', 'story points', 'points', 'pts', 'estimate']),
      labelsColumn: findMatch(['labels', 'tags', 'categories']),
    });
  }

  private triggerDownload(blob: Blob, fileName: string): void {
    if (typeof window === 'undefined' || typeof URL.createObjectURL !== 'function') {
      return;
    }

    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
