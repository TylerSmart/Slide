import { A11yModule } from '@angular/cdk/a11y';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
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
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardDetailDto,
  BoardMemberDetailDto,
  BoardRole,
  BoardRoles,
  BoardShareLinkDto,
} from '../../../core/models/board.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { BoardSharingService } from '../../../core/services/board-sharing/board-sharing.service';
import { UserSearchFieldComponent } from '../../../shared/components/user-search-field/user-search-field.component';

export interface BoardShareDialogData {
  readonly board: BoardDetailDto;
}

@Component({
  selector: 'app-board-share-dialog',
  imports: [
    A11yModule,
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTooltipModule,
    UserSearchFieldComponent,
  ],
  templateUrl: './board-share-dialog.component.html',
  styleUrl: './board-share-dialog.component.scss',
})
export class BoardShareDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly sharingService = inject(BoardSharingService);
  private readonly authService = inject(AuthService);
  private readonly snackBar = inject(MatSnackBar);
  protected readonly dialogRef = inject(MatDialogRef<BoardShareDialogComponent>);
  protected readonly data = inject<BoardShareDialogData>(MAT_DIALOG_DATA);

  protected readonly roleConstants = BoardRoles;
  protected readonly roleOptions: readonly { value: BoardRole; label: string }[] = [
    { value: BoardRoles.Viewer, label: 'Viewer (Read-only)' },
    { value: BoardRoles.Editor, label: 'Editor (Can edit cards)' },
    { value: BoardRoles.Owner, label: 'Owner (Full control)' },
  ];

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly members = signal<readonly BoardMemberDetailDto[]>([]);
  protected readonly shareLink = signal<BoardShareLinkDto | null>(null);
  protected readonly changed = signal(false);

  protected readonly isOwner = computed(() => this.data.board.role === BoardRoles.Owner);
  protected readonly currentUserId = computed(() => this.authService.currentUser()?.id ?? '');
  protected readonly excludedUserIds = computed<readonly string[]>(() =>
    this.members().map((m) => m.userId),
  );
  protected readonly ownerCount = computed(
    () => this.members().filter((m) => m.role === BoardRoles.Owner).length,
  );
  protected readonly publicShareUrl = computed(() => {
    const link = this.shareLink();
    if (!link?.isActive) {
      return '';
    }
    const origin = typeof window !== 'undefined' ? window.location.origin : '';
    return `${origin}/share/${link.token}`;
  });

  protected readonly inviteForm = this.fb.nonNullable.group({
    identifier: ['', [Validators.required, Validators.maxLength(256)]],
    role: [BoardRoles.Editor as BoardRole],
  });

  ngOnInit(): void {
    this.loadSharingState();
  }

  protected roleShortLabel(role: BoardRole): string {
    if (role === BoardRoles.Owner) {
      return 'Owner';
    }
    if (role === BoardRoles.Editor) {
      return 'Editor';
    }
    return 'Viewer';
  }

  protected loadSharingState(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.sharingService.listMembers(this.data.board.id).subscribe({
      next: (list) => {
        this.members.set(list);
        if (this.isOwner()) {
          this.sharingService.getShareLink(this.data.board.id).subscribe({
            next: (link) => {
              this.shareLink.set(link);
              this.loading.set(false);
            },
            error: (err) => {
              this.loading.set(false);
              this.errorMessage.set(apiErrorMessage(err, 'Unable to load share link.'));
            },
          });
        } else {
          this.loading.set(false);
        }
      },
      error: (err) => {
        this.loading.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to load board members.'));
      },
    });
  }

  protected inviteMember(): void {
    if (!this.isOwner() || this.inviteForm.invalid || this.busy()) {
      this.inviteForm.markAllAsTouched();
      return;
    }

    const raw = this.inviteForm.getRawValue();
    const identifier = raw.identifier.trim();
    if (!identifier) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.addMember(this.data.board.id, { identifier, role: raw.role }).subscribe({
      next: (added) => {
        this.busy.set(false);
        this.changed.set(true);
        this.inviteForm.patchValue({ identifier: '' });
        this.members.update((prev) => [...prev, added]);
        this.snackBar.open(`Added ${added.username}`, 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to add member.'));
      },
    });
  }

  protected changeMemberRole(member: BoardMemberDetailDto, role: BoardRole): void {
    if (!this.isOwner() || member.role === role || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.updateMemberRole(this.data.board.id, member.userId, { role }).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.changed.set(true);
        this.members.update((list) => list.map((m) => (m.userId === updated.userId ? updated : m)));
        this.snackBar.open(`Updated role for ${updated.username}`, 'Close', { duration: 2200 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to update member role.'));
      },
    });
  }

  protected canRemoveMember(member: BoardMemberDetailDto): boolean {
    if (member.role === BoardRoles.Owner && this.ownerCount() <= 1) {
      return false;
    }
    return this.isOwner() || member.userId === this.currentUserId();
  }

  protected removeMember(member: BoardMemberDetailDto): void {
    if (!this.canRemoveMember(member) || this.busy()) {
      return;
    }

    const isSelf = member.userId === this.currentUserId();
    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.removeMember(this.data.board.id, member.userId).subscribe({
      next: () => {
        this.busy.set(false);
        this.changed.set(true);
        if (isSelf) {
          this.dialogRef.close('left');
          return;
        }
        this.members.update((list) => list.filter((m) => m.userId !== member.userId));
        this.snackBar.open(`Removed ${member.username}`, 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to remove member.'));
      },
    });
  }

  protected enablePublicLink(): void {
    if (!this.isOwner() || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.upsertShareLink(this.data.board.id, { isActive: true }).subscribe({
      next: (link) => {
        this.busy.set(false);
        this.shareLink.set(link);
        this.snackBar.open('Public read-only link enabled', 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to enable public link.'));
      },
    });
  }

  protected rotatePublicLink(): void {
    if (!this.isOwner() || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.rotateShareLink(this.data.board.id).subscribe({
      next: (link) => {
        this.busy.set(false);
        this.shareLink.set(link);
        this.snackBar.open('Rotated public share link', 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to rotate public link.'));
      },
    });
  }

  protected revokePublicLink(): void {
    if (!this.isOwner() || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.sharingService.revokeShareLink(this.data.board.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.shareLink.update((prev) => (prev ? { ...prev, isActive: false } : null));
        this.snackBar.open('Revoked public share link', 'Close', { duration: 2500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(apiErrorMessage(err, 'Unable to revoke public link.'));
      },
    });
  }

  protected copyPublicUrl(): void {
    const url = this.publicShareUrl();
    if (!url || typeof navigator === 'undefined' || !navigator.clipboard) {
      return;
    }
    void navigator.clipboard.writeText(url);
    this.snackBar.open('Copied share link URL', 'Close', { duration: 2000 });
  }

  protected close(): void {
    this.dialogRef.close(this.changed());
  }
}
