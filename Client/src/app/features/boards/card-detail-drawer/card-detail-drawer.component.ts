import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardDetailDto,
  BoardRoles,
  CardPriorities,
  CardPriority,
} from '../../../core/models/board.models';
import {
  CardChecklistDto,
  CardChecklistItemDto,
  CardCommentDto,
  CardDetailDto,
  CardSummaryDto,
} from '../../../core/models/card.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { CardService } from '../../../core/services/card/card.service';
import { renderMarkdownPreview } from '../../../core/utils/markdown-preview';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

const COVER_COLORS = ['#2563eb', '#0ea5e9', '#16a34a', '#d97706', '#dc2626', '#9333ea'];

function toDateInputValue(iso: string | null): string {
  if (!iso) {
    return '';
  }
  return iso.slice(0, 10);
}

function fromDateInputValue(dateStr: string): string | null {
  const trimmed = dateStr.trim();
  if (!trimmed) {
    return null;
  }
  return `${trimmed}T12:00:00.000Z`;
}

@Component({
  selector: 'app-card-detail-drawer',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTooltipModule,
  ],
  host: {
    '(document:keydown.escape)': 'onEscapeKey()',
  },
  templateUrl: './card-detail-drawer.component.html',
  styleUrl: './card-detail-drawer.component.scss',
})
export class CardDetailDrawerComponent {
  private readonly fb = inject(FormBuilder);
  private readonly cardService = inject(CardService);
  private readonly authService = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  readonly board = input.required<BoardDetailDto>();
  readonly card = input.required<CardDetailDto>();
  readonly canEdit = input<boolean>(true);

  readonly closed = output<void>();
  readonly cardUpdated = output<CardDetailDto>();
  readonly cardArchived = output<CardSummaryDto>();
  readonly cardRestored = output<CardSummaryDto>();
  readonly cardDeleted = output<string>();
  readonly cardMoved = output<CardSummaryDto>();

  protected readonly coverColors = COVER_COLORS;
  protected readonly isExpanded = signal(false);
  protected readonly previewDescription = signal(false);
  protected readonly saving = signal(false);
  protected readonly busySubAction = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly selectedLabelIds = signal<string[]>([]);
  protected readonly selectedAssigneeIds = signal<string[]>([]);
  protected readonly newChecklistTitle = signal('');
  protected readonly newItemDrafts = signal<Record<string, string>>({});
  protected readonly newCommentBody = signal('');
  protected readonly editingCommentId = signal<string | null>(null);
  protected readonly editingCommentBody = signal('');

  protected readonly priorityOptions: readonly { value: CardPriority; label: string }[] = [
    { value: CardPriorities.None, label: 'None' },
    { value: CardPriorities.Low, label: 'Low' },
    { value: CardPriorities.Medium, label: 'Medium' },
    { value: CardPriorities.High, label: 'High' },
    { value: CardPriorities.Urgent, label: 'Urgent' },
  ];

  protected readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(300)]],
    descriptionMarkdown: ['', [Validators.maxLength(20000)]],
    priority: [CardPriorities.None],
    startDate: [''],
    dueDate: [''],
    storyPoints: [''],
    coverColor: [''],
  });

  protected readonly descriptionPreviewHtml = computed(() =>
    renderMarkdownPreview(this.form.controls.descriptionMarkdown.value),
  );

  protected readonly currentUserId = computed(() => this.authService.currentUser()?.id ?? '');
  protected readonly isBoardOwner = computed(() => this.board().role === BoardRoles.Owner);

  constructor() {
    effect(() => {
      const current = this.card();
      this.form.reset({
        title: current.title,
        descriptionMarkdown: current.descriptionMarkdown ?? '',
        priority: current.priority,
        startDate: toDateInputValue(current.startDate),
        dueDate: toDateInputValue(current.dueDate),
        storyPoints: current.storyPoints !== null ? String(current.storyPoints) : '',
        coverColor: current.coverColor ?? '',
      });
      if (this.canEdit()) {
        this.form.enable({ emitEvent: false });
      } else {
        this.form.disable({ emitEvent: false });
      }
      this.selectedLabelIds.set([...current.labelIds]);
      this.selectedAssigneeIds.set(current.assignees.map((a) => a.userId));
      this.errorMessage.set(null);
    });
  }

  protected onEscapeKey(): void {
    if (this.dialog.openDialogs.length === 0) {
      this.closed.emit();
    }
  }

  protected toggleExpanded(): void {
    this.isExpanded.update((v) => !v);
  }

  protected copyPermalink(): void {
    if (typeof window === 'undefined') {
      return;
    }
    const url = `${window.location.origin}/boards/${this.board().id}/cards/${this.card().cardKey}`;
    void navigator.clipboard?.writeText(url);
    this.snackBar.open(`Copied permalink for ${this.card().cardKey}`, 'Close', {
      duration: 2500,
    });
  }

  protected onColumnChange(targetColumnId: string): void {
    const current = this.card();
    if (!this.canEdit() || targetColumnId === current.columnId) {
      return;
    }

    this.busySubAction.set(true);
    this.errorMessage.set(null);
    this.cardService
      .moveCard(this.board().id, current.id, {
        targetColumnId,
        targetSwimlaneId: current.swimlaneId,
      })
      .subscribe({
        next: (moved) => {
          this.busySubAction.set(false);
          this.cardMoved.emit(moved);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to move card.'));
        },
      });
  }

  protected toggleLabel(labelId: string): void {
    if (!this.canEdit()) {
      return;
    }
    this.selectedLabelIds.update((ids) =>
      ids.includes(labelId) ? ids.filter((id) => id !== labelId) : [...ids, labelId],
    );
  }

  protected toggleAssignee(userId: string): void {
    if (!this.canEdit()) {
      return;
    }
    this.selectedAssigneeIds.update((ids) =>
      ids.includes(userId) ? ids.filter((id) => id !== userId) : [...ids, userId],
    );
  }

  protected selectCoverColor(color: string): void {
    if (!this.canEdit()) {
      return;
    }
    const current = this.form.controls.coverColor.value;
    this.form.controls.coverColor.setValue(current === color ? '' : color);
  }

  protected saveCard(): void {
    if (!this.canEdit() || this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const storyRaw = raw.storyPoints.trim();
    const storyPoints = storyRaw ? Number(storyRaw) : null;
    if (storyPoints !== null && (Number.isNaN(storyPoints) || storyPoints < 0)) {
      this.errorMessage.set('Effort / story points must be 0 or greater.');
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    this.cardService
      .updateCard(this.board().id, this.card().id, {
        title: raw.title.trim(),
        descriptionMarkdown: raw.descriptionMarkdown.trim() || null,
        priority: raw.priority,
        startDate: fromDateInputValue(raw.startDate),
        dueDate: fromDateInputValue(raw.dueDate),
        storyPoints,
        coverColor: raw.coverColor || null,
        labelIds: this.selectedLabelIds(),
        assigneeIds: this.selectedAssigneeIds(),
      })
      .subscribe({
        next: (updated) => {
          this.saving.set(false);
          this.cardUpdated.emit(updated);
          this.snackBar.open(`Saved ${updated.cardKey}`, 'Close', { duration: 2000 });
        },
        error: (err) => {
          this.saving.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update card.'));
        },
      });
  }

  protected addChecklist(): void {
    const title = this.newChecklistTitle().trim();
    if (!this.canEdit() || !title || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.createChecklist(this.board().id, this.card().id, { title }).subscribe({
      next: () => {
        this.newChecklistTitle.set('');
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to create checklist.'));
      },
    });
  }

  protected deleteChecklist(checklist: CardChecklistDto): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.deleteChecklist(this.board().id, this.card().id, checklist.id).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete checklist.'));
      },
    });
  }

  protected setItemDraft(checklistId: string, value: string): void {
    this.newItemDrafts.update((drafts) => ({ ...drafts, [checklistId]: value }));
  }

  protected addChecklistItem(checklistId: string): void {
    const title = (this.newItemDrafts()[checklistId] ?? '').trim();
    if (!this.canEdit() || !title || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .createChecklistItem(this.board().id, this.card().id, checklistId, { title })
      .subscribe({
        next: () => {
          this.setItemDraft(checklistId, '');
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to add checklist item.'));
        },
      });
  }

  protected toggleChecklistItem(checklistId: string, item: CardChecklistItemDto): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .updateChecklistItem(this.board().id, this.card().id, checklistId, item.id, {
        title: item.title,
        isCompleted: !item.isCompleted,
        dueDate: item.dueDate,
        assigneeId: item.assigneeId,
      })
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update checklist item.'));
        },
      });
  }

  protected deleteChecklistItem(checklistId: string, itemId: string): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .deleteChecklistItem(this.board().id, this.card().id, checklistId, itemId)
      .subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete checklist item.'));
        },
      });
  }

  protected checklistProgress(checklist: CardChecklistDto): number {
    if (checklist.items.length === 0) {
      return 0;
    }
    const done = checklist.items.filter((i) => i.isCompleted).length;
    return Math.round((done / checklist.items.length) * 100);
  }

  protected checklistCompletedCount(checklist: CardChecklistDto): number {
    return checklist.items.filter((i) => i.isCompleted).length;
  }

  protected postComment(): void {
    const bodyMarkdown = this.newCommentBody().trim();
    if (!this.canEdit() || !bodyMarkdown || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.createComment(this.board().id, this.card().id, { bodyMarkdown }).subscribe({
      next: () => {
        this.newCommentBody.set('');
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to post comment.'));
      },
    });
  }

  protected canManageComment(comment: CardCommentDto): boolean {
    return this.canEdit() && (comment.authorId === this.currentUserId() || this.isBoardOwner());
  }

  protected startEditComment(comment: CardCommentDto): void {
    this.editingCommentId.set(comment.id);
    this.editingCommentBody.set(comment.bodyMarkdown);
  }

  protected cancelEditComment(): void {
    this.editingCommentId.set(null);
    this.editingCommentBody.set('');
  }

  protected saveCommentEdit(commentId: string): void {
    const bodyMarkdown = this.editingCommentBody().trim();
    if (!bodyMarkdown || this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService
      .updateComment(this.board().id, this.card().id, commentId, { bodyMarkdown })
      .subscribe({
        next: () => {
          this.cancelEditComment();
          this.busySubAction.set(false);
          this.reloadCard();
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to update comment.'));
        },
      });
  }

  protected deleteComment(commentId: string): void {
    if (this.busySubAction()) {
      return;
    }

    this.busySubAction.set(true);
    this.cardService.deleteComment(this.board().id, this.card().id, commentId).subscribe({
      next: () => {
        this.busySubAction.set(false);
        this.reloadCard();
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to delete comment.'));
      },
    });
  }

  protected renderCommentHtml(markdown: string): string {
    return renderMarkdownPreview(markdown);
  }

  protected archiveOrRestore(): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const current = this.card();
    this.busySubAction.set(true);
    const req$ = current.isArchived
      ? this.cardService.restoreCard(this.board().id, current.id)
      : this.cardService.archiveCard(this.board().id, current.id);

    req$.subscribe({
      next: (summary) => {
        this.busySubAction.set(false);
        if (current.isArchived) {
          this.cardRestored.emit(summary);
          this.reloadCard();
        } else {
          this.cardArchived.emit(summary);
        }
      },
      error: (err) => {
        this.busySubAction.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to update archive status.'));
      },
    });
  }

  protected deletePermanently(): void {
    if (!this.canEdit() || this.busySubAction()) {
      return;
    }

    const current = this.card();
    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete ${current.cardKey}?`,
        message: `Permanently delete "${current.title}" and all checklists, comments, and history? This cannot be undone.`,
        confirmText: 'Delete Permanently',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.busySubAction.set(true);
      this.cardService.deleteCardPermanently(this.board().id, current.id).subscribe({
        next: () => {
          this.busySubAction.set(false);
          this.cardDeleted.emit(current.id);
        },
        error: (err) => {
          this.busySubAction.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete card.'));
        },
      });
    });
  }

  private reloadCard(): void {
    this.cardService.getCard(this.board().id, this.card().id).subscribe({
      next: (fresh) => this.cardUpdated.emit(fresh),
      error: (err) => this.errorMessage.set(apiErrorMessage(err, 'Unable to refresh card.')),
    });
  }
}
