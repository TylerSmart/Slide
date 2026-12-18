import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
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
import { CardSummaryDto } from '../../../core/models/card.models';
import {
  DEFAULT_RESOLUTION_OPTIONS,
  isDuplicateResolution,
} from '../../../core/utils/board-features';

export interface CardResolutionDialogData {
  readonly cardKey?: string;
  readonly cardTitle?: string;
  readonly bulkCount?: number;
  readonly targetColumnTitle: string;
  readonly resolutionOptions: readonly string[];
  readonly candidateCards?: readonly CardSummaryDto[];
  readonly currentCardId?: string;
  readonly initialResolution?: string | null;
}

export interface CardResolutionDialogResult {
  readonly resolution: string;
  readonly closingCommentMarkdown: string | null;
  readonly duplicateOfCardId: string | null;
}

@Component({
  selector: 'app-card-resolution-dialog',
  imports: [
    FormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './card-resolution-dialog.component.html',
  styleUrl: './card-resolution-dialog.component.scss',
})
export class CardResolutionDialogComponent {
  protected readonly dialogRef = inject(MatDialogRef<CardResolutionDialogComponent>);
  protected readonly data = inject<CardResolutionDialogData>(MAT_DIALOG_DATA);

  protected readonly options: readonly string[] =
    this.data.resolutionOptions?.length > 0
      ? this.data.resolutionOptions
      : DEFAULT_RESOLUTION_OPTIONS;

  protected readonly selectedResolution = signal<string>(
    this.data.initialResolution && this.options.includes(this.data.initialResolution)
      ? this.data.initialResolution
      : this.options[0],
  );
  protected readonly duplicateOfCardId = signal<string>('');
  protected readonly closingComment = signal<string>('');

  protected readonly candidateTargets = computed<readonly CardSummaryDto[]>(() => {
    if (this.data.bulkCount && this.data.bulkCount > 0) {
      return [];
    }
    return (this.data.candidateCards ?? []).filter(
      (c) => !c.isArchived && c.id !== this.data.currentCardId,
    );
  });

  protected readonly showDuplicatePicker = computed(
    () =>
      !this.data.bulkCount &&
      isDuplicateResolution(this.selectedResolution()) &&
      this.candidateTargets().length > 0,
  );

  protected onResolutionChange(value: string): void {
    this.selectedResolution.set(value);
    if (!isDuplicateResolution(value)) {
      this.duplicateOfCardId.set('');
    }
  }

  protected confirm(): void {
    const resolution = this.selectedResolution().trim();
    if (!resolution) {
      return;
    }

    const comment = this.closingComment().trim();
    const dupId = this.showDuplicatePicker() ? this.duplicateOfCardId() : '';
    this.dialogRef.close({
      resolution,
      closingCommentMarkdown: comment ? comment : null,
      duplicateOfCardId: dupId ? dupId : null,
    } satisfies CardResolutionDialogResult);
  }
}
