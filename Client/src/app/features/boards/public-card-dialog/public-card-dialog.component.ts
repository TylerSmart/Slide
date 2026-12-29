import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { CardPriority, PublicCardSummaryDto } from '../../../core/models/board.models';
import { renderMarkdownPreview } from '../../../core/utils/markdown-preview';

export interface PublicCardDialogData {
  readonly card: PublicCardSummaryDto;
  readonly coverUrl: string | null;
}

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

@Component({
  selector: 'app-public-card-dialog',
  imports: [DatePipe, MatButtonModule, MatChipsModule, MatDialogModule, MatIconModule],
  host: {
    class: 'public-card-dialog-host',
    'data-testid': 'public-card-modal',
  },
  templateUrl: './public-card-dialog.component.html',
  styleUrl: './public-card-dialog.component.scss',
})
export class PublicCardDialogComponent {
  private readonly initialData = inject<PublicCardDialogData>(MAT_DIALOG_DATA);
  protected readonly dialogRef = inject(MatDialogRef<PublicCardDialogComponent>);
  protected readonly data = signal<PublicCardDialogData>(this.initialData);

  updateData(next: PublicCardDialogData): void {
    this.data.set(next);
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority];
  }

  protected renderDescription(markdown: string | null): string {
    return renderMarkdownPreview(markdown);
  }
}
