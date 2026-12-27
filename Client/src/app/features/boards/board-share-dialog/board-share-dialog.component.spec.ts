import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardDensities,
} from '../../../core/models/board.models';
import { AccountService } from '../../../core/services/account/account.service';
import { AuthService } from '../../../core/services/auth/auth.service';
import { BoardSharingService } from '../../../core/services/board-sharing/board-sharing.service';
import { BoardShareDialogComponent } from './board-share-dialog.component';

describe('BoardShareDialogComponent', () => {
  let fixture: ComponentFixture<BoardShareDialogComponent>;

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Shared Roadmap',
    description: null,
    keyPrefix: 'SHR',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '',
    modifiedAt: '',
    members: [],
    columns: [],
    swimlanes: [],
    labels: [],
    cards: [],
    customFields: [],
    savedViews: [],
  };

  const mockSharingService = {
    listMembers: vi.fn().mockReturnValue(
      of([
        {
          userId: 'u-1',
          username: 'alice',
          email: 'alice@example.com',
          role: BoardRoles.Owner,
          isOwnerCreator: true,
          joinedAt: '',
        },
      ]),
    ),
    getShareLink: vi.fn().mockReturnValue(of(null)),
    addMember: vi.fn(),
    upsertShareLink: vi.fn(),
  };

  const mockAccountService = {
    searchUsers: vi.fn().mockReturnValue(
      of([
        { id: 'u-1', username: 'alice', email: 'alice@example.com' },
        { id: 'u-2', username: 'bob', email: 'bob@example.com' },
      ]),
    ),
  };

  beforeEach(async () => {
    mockAccountService.searchUsers.mockClear();
    mockSharingService.listMembers.mockClear();
    mockSharingService.addMember.mockClear();
    mockSharingService.upsertShareLink.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardShareDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: { close: vi.fn() } },
        { provide: MAT_DIALOG_DATA, useValue: { board: mockBoard } },
        { provide: AccountService, useValue: mockAccountService },
        { provide: BoardSharingService, useValue: mockSharingService },
        { provide: AuthService, useValue: { currentUser: () => ({ id: 'u-1' }) } },
        { provide: MatSnackBar, useValue: { open: vi.fn() } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardShareDialogComponent);
    fixture.detectChanges();
  });

  it('invites a collaborator and enables public share link', () => {
    mockSharingService.addMember.mockReturnValue(
      of({
        userId: 'u-2',
        username: 'bob',
        email: 'bob@example.com',
        role: BoardRoles.Editor,
        isOwnerCreator: false,
        joinedAt: '',
      }),
    );
    mockSharingService.upsertShareLink.mockReturnValue(
      of({
        id: 's-1',
        boardId: 'b-1',
        token: 'tok-xyz',
        isActive: true,
        expiresAt: null,
        createdAt: '',
        modifiedAt: '',
      }),
    );

    const input = fixture.nativeElement.querySelector(
      '[data-testid="invite-identifier-input"]',
    ) as HTMLInputElement;
    input.value = 'bob';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="invite-member-btn"]') as HTMLButtonElement
    ).click();
    expect(mockSharingService.addMember).toHaveBeenCalledWith('b-1', {
      identifier: 'bob',
      role: BoardRoles.Editor,
    });

    (
      fixture.nativeElement.querySelector(
        '[data-testid="enable-share-link-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(mockSharingService.upsertShareLink).toHaveBeenCalledWith('b-1', { isActive: true });
    expect(
      (
        fixture.nativeElement.querySelector(
          '[data-testid="public-share-url-input"]',
        ) as HTMLInputElement
      ).value,
    ).toContain('/share/tok-xyz');
  });

  it('populates matching users excluding existing members and invites selected user', async () => {
    mockSharingService.addMember.mockReturnValue(
      of({
        userId: 'u-2',
        username: 'bob',
        email: 'bob@example.com',
        role: BoardRoles.Editor,
        isOwnerCreator: false,
        joinedAt: '',
      }),
    );

    const input = fixture.nativeElement.querySelector(
      '[data-testid="invite-identifier-input"]',
    ) as HTMLInputElement;
    input.click();
    fixture.detectChanges();

    await new Promise((resolve) => setTimeout(resolve, 30));
    fixture.detectChanges();

    expect(mockAccountService.searchUsers).toHaveBeenCalledWith('', {
      limit: 11,
      includeSelf: false,
    });
    expect(document.querySelector('[data-testid="user-search-option-alice"]')).toBeNull();

    const bobOpt = document.querySelector(
      '[data-testid="user-search-option-bob"]',
    ) as HTMLElement | null;
    expect(bobOpt).not.toBeNull();
    bobOpt!.click();
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="invite-member-btn"]') as HTMLButtonElement
    ).click();
    expect(mockSharingService.addMember).toHaveBeenCalledWith('b-1', {
      identifier: 'bob',
      role: BoardRoles.Editor,
    });
  });
});
