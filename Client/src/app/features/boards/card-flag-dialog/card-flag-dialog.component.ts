import { Component, inject, signal } from '@angular/core';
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

export interface CardFlagDialogData {
  readonly mode: 'flag' | 'unflag';
  readonly cardKey: string;
  readonly cardTitle: string;
  readonly existingFlagNote?: string | null;
}

export interface CardFlagDialogResult {
  readonly noteMarkdown: string | null;
}

@Component({
  selector: 'app-card-flag-dialog',
  imports: [
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
  ],
  templateUrl: './card-flag-dialog.component.html',
  styleUrl: './card-flag-dialog.component.scss',
})
export class CardFlagDialogComponent {
  protected readonly dialogRef = inject(MatDialogRef<CardFlagDialogComponent>);
  protected readonly data = inject<CardFlagDialogData>(MAT_DIALOG_DATA);

  protected readonly note = signal<string>('');

  protected confirm(): void {
    const trimmed = this.note().trim();
    this.dialogRef.close({
      noteMarkdown: trimmed ? trimmed : null,
    } satisfies CardFlagDialogResult);
  }
}
