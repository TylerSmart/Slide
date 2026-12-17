import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardEventEnvelope,
  BoardPresenceUserDto,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
} from '../../../core/models/board.models';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardService } from '../../../core/services/board/board.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { SavedViewService } from '../../../core/services/saved-view/saved-view.service';
import { TemplateService } from '../../../core/services/template/template.service';
import { BoardWorkspaceComponent } from './board-workspace.component';

describe('BoardWorkspaceComponent', () => {
  let fixture: ComponentFixture<BoardWorkspaceComponent>;
  let component: BoardWorkspaceComponent;
  const paramMap$ = new BehaviorSubject(convertToParamMap({ boardId: 'b-1' }));

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Slide Roadmap',
    description: null,
    keyPrefix: 'SLD',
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
    columns: [
      {
        id: 'c-1',
        boardId: 'b-1',
        title: 'To Do',
        position: '7',
        color: '#2563eb',
        icon: null,
        wipLimit: 2,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
      {
        id: 'c-2',
        boardId: 'b-1',
        title: 'Done',
        position: 'V',
        color: '#16a34a',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Done,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    swimlanes: [],
    labels: [],
    cards: [
      {
        id: 'card-1',
        boardId: 'b-1',
        columnId: 'c-1',
        swimlaneId: null,
        cardNumber: 1,
        cardKey: 'SLD-1',
        title: 'Ship Phase 1',
        position: 'V',
        priority: CardPriorities.High,
        startDate: null,
        dueDate: null,
        completedAt: null,
        storyPoints: null,
        coverColor: null,
        coverAttachmentId: null,
        isArchived: false,
        archivedAt: null,
        labelIds: [],
        assignees: [],
        checklistItemCount: 0,
        completedChecklistItemCount: 0,
        commentCount: 0,
        attachmentCount: 0,
        linkCount: 0,
        isBlocked: true,
        activeBlockerCount: 1,
        createdAt: '',
        modifiedAt: '',
        customFieldValues: [],
        totalTrackedSeconds: 0,
      },
    ],
    customFields: [],
    savedViews: [],
  };

  const mockBoardService = {
    getBoard: vi.fn().mockReturnValue(of(mockBoard)),
    updateColumn: vi.fn(),
  };
  const mockCardService = {
    createCard: vi.fn(),
    moveCard: vi.fn(),
    getCardByKey: vi.fn(),
    listArchivedCards: vi.fn().mockReturnValue(of([])),
  };
  const mockDialog = { open: vi.fn() };
  const mockSnackBar = { open: vi.fn() };
  const mockRealtimeService = {
    presence: signal<readonly BoardPresenceUserDto[]>([
      { userId: 'u-1', username: 'alice', connectionCount: 1 },
    ]),
    events$: new Subject<BoardEventEnvelope>(),
    connectBoard: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
  };
  const mockCollaborationService = {
    getThumbnailObjectUrl: vi.fn().mockReturnValue(of('blob:thumb')),
    clearCache: vi.fn(),
  };

  beforeEach(async () => {
    mockBoardService.getBoard.mockClear();
    mockCardService.createCard.mockClear();
    mockRealtimeService.connectBoard.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardWorkspaceComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { paramMap: paramMap$.asObservable(), snapshot: { paramMap: paramMap$.value } },
        },
        { provide: BoardService, useValue: mockBoardService },
        { provide: CardService, useValue: mockCardService },
        {
          provide: SavedViewService,
          useValue: { createView: vi.fn(), deleteView: vi.fn() },
        },
        {
          provide: TemplateService,
          useValue: { saveBoardAsTemplate: vi.fn() },
        },
        { provide: BoardRealtimeService, useValue: mockRealtimeService },
        { provide: CardCollaborationService, useValue: mockCollaborationService },
        { provide: MatDialog, useValue: mockDialog },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardWorkspaceComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads board columns and renders cards with key, presence avatars, and blocked badge', () => {
    expect(component).toBeTruthy();
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1', false);
    expect(mockRealtimeService.connectBoard).toHaveBeenCalledWith('b-1');
    expect(fixture.nativeElement.querySelector('[data-testid="presence-avatars"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-blocked-badge"]')).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('Slide Roadmap');
    expect(fixture.nativeElement.textContent).toContain('To Do');
    expect(fixture.nativeElement.textContent).toContain('SLD-1');
    expect(fixture.nativeElement.textContent).toContain('Ship Phase 1');
  });

  it('creates card via inline quick-add composer', () => {
    mockCardService.createCard.mockReturnValue(of({ id: 'card-2', cardKey: 'SLD-2' }));

    const trigger = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-trigger"]',
    ) as HTMLButtonElement;
    trigger.click();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector(
      '[data-testid="quick-add-input"]',
    ) as HTMLInputElement;
    input.value = 'Write E2E';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="quick-add-submit-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockCardService.createCard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({ columnId: 'c-1', title: 'Write E2E' }),
    );
  });
});
