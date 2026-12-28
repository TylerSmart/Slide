import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { BoardRoles, CardPriorities, ColumnStages } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { CardService } from '../../../core/services/card/card.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import { WorkspaceQueryService } from '../../../core/services/workspace-query/workspace-query.service';
import { MyFocusComponent } from './my-focus.component';

describe('MyFocusComponent', () => {
  let fixture: ComponentFixture<MyFocusComponent>;
  const mockTimeTracking = {
    activeTimer: signal(null),
    setActiveTimerSnapshot: vi.fn(),
    startTimer: vi.fn().mockReturnValue(of({})),
    stopTimer: vi.fn().mockReturnValue(of({})),
  };
  const overdueItems = [
    {
      cardId: 'c-1',
      boardId: 'b-1',
      boardTitle: 'Eng Board',
      boardAccentColor: '#2563eb',
      cardKey: 'ENG-1',
      title: 'Fix overdue job',
      columnId: 'col-1',
      columnTitle: 'In Progress',
      columnStage: ColumnStages.Active,
      doneColumnId: 'col-done',
      priority: CardPriorities.Urgent,
      startDate: null,
      dueDate: '2026-12-10T12:00:00Z',
      storyPoints: null,
      isBlocked: false,
      totalTrackedSeconds: 600,
      hasRunningTimer: false,
      timeTrackingEnabled: true,
      isPinnedForToday: false,
      pinSortOrder: null,
      estimatedMinutes: 60,
      warnOnCompleteBlocked: true,
      labels: [
        { id: 'lbl-1', boardId: 'b-1', name: 'Backend', color: '#2563eb' },
        { id: 'lbl-2', boardId: 'b-1', name: 'Security', color: '#dc2626' },
      ],
    },
    {
      cardId: 'c-2',
      boardId: 'b-2',
      boardTitle: 'Chores Board',
      boardAccentColor: '#0d9488',
      cardKey: 'CHR-1',
      title: 'Mow lawn',
      columnId: 'col-2',
      columnTitle: 'To Do',
      columnStage: ColumnStages.Active,
      doneColumnId: 'col-2-done',
      priority: CardPriorities.None,
      startDate: null,
      dueDate: '2026-12-10T12:00:00Z',
      storyPoints: null,
      isBlocked: false,
      totalTrackedSeconds: 300,
      hasRunningTimer: false,
      timeTrackingEnabled: false,
      isPinnedForToday: false,
      pinSortOrder: null,
      estimatedMinutes: null,
      warnOnCompleteBlocked: true,
      labels: [],
    },
    {
      cardId: 'c-3',
      boardId: 'b-2',
      boardTitle: 'Chores Board',
      boardAccentColor: '#0d9488',
      cardKey: 'CHR-2',
      title: 'Running chore timer',
      columnId: 'col-2',
      columnTitle: 'To Do',
      columnStage: ColumnStages.Active,
      doneColumnId: 'col-2-done',
      priority: CardPriorities.None,
      startDate: null,
      dueDate: '2026-12-10T12:00:00Z',
      storyPoints: null,
      isBlocked: true,
      totalTrackedSeconds: 120,
      hasRunningTimer: true,
      timeTrackingEnabled: false,
      isPinnedForToday: false,
      pinSortOrder: null,
      estimatedMinutes: null,
      warnOnCompleteBlocked: true,
    },
  ];
  const baseResponse = {
    overdue: overdueItems,
    dueToday: [],
    upcoming: [],
    inProgressAndOther: [
      {
        ...overdueItems[0],
        cardId: 'c-4',
        cardKey: 'ENG-4',
        title: 'Active task',
        dueDate: null,
        columnStage: ColumnStages.Active,
      },
      {
        ...overdueItems[0],
        cardId: 'c-5',
        cardKey: 'ENG-5',
        title: 'Backlog task',
        dueDate: null,
        columnStage: ColumnStages.Backlog,
      },
    ],
    todayPlan: [],
    inProgress: [
      {
        ...overdueItems[0],
        cardId: 'c-4',
        cardKey: 'ENG-4',
        title: 'Active task',
        dueDate: null,
        columnStage: ColumnStages.Active,
      },
    ],
    backlog: [
      {
        ...overdueItems[0],
        cardId: 'c-5',
        cardKey: 'ENG-5',
        title: 'Backlog task',
        dueDate: null,
        columnStage: ColumnStages.Backlog,
      },
    ],
    activeTimer: null,
  };

  const mockWorkspaceQuery = {
    getMyFocus: vi.fn().mockReturnValue(of(baseResponse)),
    pinFocusCard: vi.fn().mockReturnValue(
      of({
        ...baseResponse,
        todayPlan: [{ ...overdueItems[0], isPinnedForToday: true, pinSortOrder: 0 }],
        overdue: [
          { ...overdueItems[0], isPinnedForToday: true, pinSortOrder: 0 },
          overdueItems[1],
          overdueItems[2],
        ],
      }),
    ),
    unpinFocusCard: vi.fn().mockReturnValue(of(baseResponse)),
    reorderFocusPins: vi.fn().mockReturnValue(of(baseResponse)),
  };

  const mockCardService = {
    moveCard: vi.fn().mockReturnValue(of({})),
    bulkEditCards: vi.fn().mockReturnValue(of({ affectedCount: 1, affectedCardIds: ['c-1'] })),
    getCard: vi.fn().mockReturnValue(
      of({
        id: 'c-1',
        boardId: 'b-1',
        columnId: 'col-1',
        swimlaneId: null,
        cardNumber: 1,
        cardKey: 'ENG-1',
        title: 'Fix overdue job',
        descriptionMarkdown: null,
        position: 'a0',
        priority: CardPriorities.Urgent,
        startDate: null,
        dueDate: '2026-12-10T12:00:00Z',
        completedAt: null,
        storyPoints: null,
        coverColor: null,
        coverAttachmentId: null,
        isArchived: false,
        archivedAt: null,
        columnEnteredAt: '2026-12-01T00:00:00Z',
        resolution: null,
        isFlagged: false,
        flagNoteMarkdown: null,
        flaggedAt: null,
        isBlocked: false,
        activeBlockerCount: 0,
        createdAt: '2026-12-01T00:00:00Z',
        modifiedAt: '2026-12-01T00:00:00Z',
        labelIds: [],
        assignees: [],
        checklists: [],
        comments: [],
        attachments: [],
        links: [],
        activities: [],
        customFieldValues: [],
        timeEntries: [],
        totalTrackedSeconds: 600,
      }),
    ),
  };

  const mockBoardService = {
    getBoard: vi.fn().mockReturnValue(
      of({
        id: 'b-1',
        title: 'Eng Board',
        description: null,
        keyPrefix: 'ENG',
        icon: 'code',
        accentColor: '#2563eb',
        backgroundType: 0,
        backgroundValue: null,
        defaultCardDensity: 0,
        role: BoardRoles.Owner,
        isFavorite: false,
        folderId: null,
        isArchived: false,
        columns: [
          {
            id: 'col-1',
            title: 'In Progress',
            position: 'a0',
            stage: ColumnStages.Active,
            wipLimit: null,
            enforceWipLimit: false,
            isArchived: false,
          },
        ],
        swimlanes: [],
        labels: [],
        members: [],
        cards: [],
        customFields: [],
        workItemTypes: [],
        projectBoards: [],
      }),
    ),
  };

  let mockDialogConfirmed = true;
  const mockDialog = {
    open: vi.fn().mockImplementation(() => ({
      afterClosed: () => of(mockDialogConfirmed),
    })),
  };

  beforeEach(async () => {
    mockTimeTracking.startTimer.mockClear();
    mockCardService.moveCard.mockClear();
    mockCardService.bulkEditCards.mockClear();
    mockWorkspaceQuery.pinFocusCard.mockClear();
    mockWorkspaceQuery.reorderFocusPins.mockClear();
    mockDialog.open.mockClear();
    mockDialogConfirmed = true;

    await TestBed.configureTestingModule({
      imports: [MyFocusComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: WorkspaceQueryService, useValue: mockWorkspaceQuery },
        { provide: TimeTrackingService, useValue: mockTimeTracking },
        { provide: CardService, useValue: mockCardService },
        { provide: BoardService, useValue: mockBoardService },
        { provide: MatDialog, useValue: mockDialog },
        {
          provide: MatSnackBar,
          useValue: { open: vi.fn().mockReturnValue({ onAction: () => of() }) },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(MyFocusComponent);
    fixture.detectChanges();
  });

  it('renders focus buckets with Today Plan hint, Overdue, In Progress, and Backlog split', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-bucket-today-plan"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-today-plan-empty"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-bucket-overdue"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-bucket-in-progress"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-bucket-backlog"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('ENG-1');
    expect(fixture.nativeElement.textContent).toContain('Fix overdue job');

    const engRow = fixture.nativeElement.querySelector(
      '[data-testid="focus-bucket-overdue"] [data-card-key="ENG-1"]',
    ) as HTMLElement;
    const engLabels = Array.from(engRow.querySelectorAll('[data-testid="focus-card-label"]')).map(
      (el) => el.textContent?.trim(),
    );
    expect(engLabels).toEqual(['Backend', 'Security']);

    const chrRow = fixture.nativeElement.querySelector(
      '[data-testid="focus-bucket-overdue"] [data-card-key="CHR-1"]',
    ) as HTMLElement;
    expect(chrRow.querySelector('[data-testid="focus-card-labels"]')).toBeNull();
  });

  it('shows timer button and tracked duration only when timeTrackingEnabled is true, while keeping stop button for running timers', () => {
    const timedRow = fixture.nativeElement.querySelector('[data-card-key="ENG-1"]') as HTMLElement;
    const untimedRow = fixture.nativeElement.querySelector(
      '[data-card-key="CHR-1"]',
    ) as HTMLElement;
    const runningUntimedRow = fixture.nativeElement.querySelector(
      '[data-card-key="CHR-2"]',
    ) as HTMLElement;

    expect(timedRow.querySelector('[data-testid="focus-start-timer-btn"]')).toBeTruthy();
    expect(timedRow.textContent).toContain('Tracked:');

    expect(untimedRow.querySelector('[data-testid="focus-start-timer-btn"]')).toBeNull();
    expect(untimedRow.textContent).not.toContain('Tracked:');
    expect(untimedRow.querySelector('[data-testid="focus-mark-done-btn"]')).toBeTruthy();

    expect(runningUntimedRow.querySelector('[data-testid="focus-start-timer-btn"]')).toBeNull();
    expect(runningUntimedRow.textContent).toContain('Stop');

    // Guard blocks direct invocation on timing-disabled items
    const component = fixture.componentInstance;
    component['startCardTimer'](component['focusData']()!.overdue[1]);
    expect(mockTimeTracking.startTimer).not.toHaveBeenCalled();
  });

  it('pins items into Today Plan, snoozes due dates, guards blocked Done moves, and opens drawer in-place', () => {
    const component = fixture.componentInstance;

    // Pin item into Today Plan
    component['togglePin'](overdueItems[0]);
    expect(mockWorkspaceQuery.pinFocusCard).toHaveBeenCalledWith('c-1');
    fixture.detectChanges();
    const pinnedRow = fixture.nativeElement.querySelector(
      '[data-testid="focus-bucket-today-plan"] .today-plan-row',
    ) as HTMLElement;
    expect(pinnedRow).toBeTruthy();
    const pinnedLabels = Array.from(
      pinnedRow.querySelectorAll('[data-testid="focus-card-label"]'),
    ).map((el) => el.textContent?.trim());
    expect(pinnedLabels).toEqual(['Backend', 'Security']);

    // Snooze due date via bulkEditCards
    component['snoozeCard'](overdueItems[0], 'tomorrow');
    expect(mockCardService.bulkEditCards).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({ cardIds: ['c-1'], updateDueDate: true }),
    );

    // Blocked item prompts confirmation dialog first
    mockDialogConfirmed = false;
    component['markDone'](overdueItems[2]);
    expect(mockDialog.open).toHaveBeenCalledTimes(1);
    expect(mockCardService.moveCard).not.toHaveBeenCalled();

    mockDialogConfirmed = true;
    component['markDone'](overdueItems[2]);
    expect(mockDialog.open).toHaveBeenCalledTimes(2);
    expect(mockCardService.moveCard).toHaveBeenCalledWith('b-2', 'c-3', {
      targetColumnId: 'col-2-done',
    });

    // Clicking card title opens in-place CardDetailDrawerComponent in Read-Only mode
    component['openCardDrawer'](overdueItems[0]);
    fixture.detectChanges();
    expect(mockBoardService.getBoard).toHaveBeenCalledWith('b-1');
    expect(mockCardService.getCard).toHaveBeenCalledWith('b-1', 'c-1');
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
  });
});
