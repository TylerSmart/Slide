import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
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
import { MatRippleModule } from '@angular/material/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import type { BoardDetailDto, BoardFolderDto } from '../../../core/models/board.models';
import type { BoardTemplateDto } from '../../../core/models/template.models';
import { TemplateService } from '../../../core/services/template/template.service';
import { detectBrowserTimeZone } from '../../../core/utils/timezone';

export interface BoardTemplatePickerDialogData {
  readonly folders?: readonly BoardFolderDto[];
  readonly defaultFolderId?: string | null;
}

@Component({
  selector: 'app-board-template-picker-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatRippleModule,
    MatSelectModule,
    MatTooltipModule,
  ],
  templateUrl: './board-template-picker-dialog.component.html',
  styleUrl: './board-template-picker-dialog.component.scss',
})
export class BoardTemplatePickerDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly templateService = inject(TemplateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialogRef =
    inject<MatDialogRef<BoardTemplatePickerDialogComponent, BoardDetailDto>>(MatDialogRef);
  private readonly data = inject<BoardTemplatePickerDialogData | null>(MAT_DIALOG_DATA, {
    optional: true,
  });

  protected readonly folders = this.data?.folders ?? [];
  protected readonly loading = signal(true);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly templates = signal<BoardTemplateDto[]>([]);
  protected readonly selectedTemplateKey = signal<string>('personal-sprint');

  protected readonly builtInTemplates = computed(() => this.templates().filter((t) => t.isBuiltIn));
  protected readonly customTemplates = computed(() => this.templates().filter((t) => !t.isBuiltIn));

  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(160)]],
    keyPrefix: ['', [Validators.maxLength(10)]],
    folderId: [this.data?.defaultFolderId ?? null],
  });

  ngOnInit(): void {
    this.loadTemplates();
  }

  protected loadTemplates(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.templateService
      .listBoardTemplates()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (items) => {
          this.templates.set(items);
          if (
            items.length > 0 &&
            !items.some((t) => t.templateKey === this.selectedTemplateKey())
          ) {
            this.selectedTemplateKey.set(items[0].templateKey);
          }
          if (!this.form.controls.title.value && items.length > 0) {
            const first =
              items.find((t) => t.templateKey === this.selectedTemplateKey()) ?? items[0];
            this.form.controls.title.setValue(first.name);
          }
          this.loading.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load board templates.'));
          this.loading.set(false);
        },
      });
  }

  protected selectTemplate(template: BoardTemplateDto): void {
    const previousTemplate = this.templates().find(
      (t) => t.templateKey === this.selectedTemplateKey(),
    );
    this.selectedTemplateKey.set(template.templateKey);

    const currentTitle = this.form.controls.title.value.trim();
    if (!currentTitle || (previousTemplate && currentTitle === previousTemplate.name)) {
      this.form.controls.title.setValue(template.name);
    }
  }

  protected deleteCustomTemplate(template: BoardTemplateDto, event: MouseEvent): void {
    event.stopPropagation();
    if (!template.id) {
      return;
    }

    this.templateService
      .deleteBoardTemplate(template.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          const remaining = this.templates().filter((t) => t.id !== template.id);
          this.templates.set(remaining);
          if (this.selectedTemplateKey() === template.templateKey && remaining.length > 0) {
            this.selectedTemplateKey.set(remaining[0].templateKey);
          }
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete board template.'));
        },
      });
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const raw = this.form.getRawValue();
    this.templateService
      .createBoardFromTemplate({
        templateKey: this.selectedTemplateKey(),
        title: raw.title.trim(),
        keyPrefix: raw.keyPrefix.trim() || null,
        folderId: raw.folderId || null,
        timeZoneId: detectBrowserTimeZone(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (board) => {
          this.submitting.set(false);
          this.dialogRef.close(board);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create board from template.'));
          this.submitting.set(false);
        },
      });
  }
}
