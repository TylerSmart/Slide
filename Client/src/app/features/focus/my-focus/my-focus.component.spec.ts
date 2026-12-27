import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { CardPriorities, ColumnStages } from '../../../core/models/board.models';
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
  const mockWorkspaceQuery = {
    getMyFocus: vi.fn().mockReturnValue(
      of({
        overdue: [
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
            isBlocked: false,
            totalTrackedSeconds: 120,
            hasRunningTimer: true,
            timeTrackingEnabled: false,
          },
        ],
        dueToday: [],
        upcoming: [],
        inProgressAndOther: [],
        activeTimer: null,
      }),
    ),
  };

  beforeEach(async () => {
    mockTimeTracking.startTimer.mockClear();
    await TestBed.configureTestingModule({
      imports: [MyFocusComponent],
      providers: [
        provideRouter([]),
        { provide: WorkspaceQueryService, useValue: mockWorkspaceQuery },
        { provide: TimeTrackingService, useValue: mockTimeTracking },
        { provide: CardService, useValue: { moveCard: vi.fn().mockReturnValue(of({})) } },
        {
          provide: MatSnackBar,
          useValue: { open: vi.fn().mockReturnValue({ onAction: () => of() }) },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(MyFocusComponent);
    fixture.detectChanges();
  });

  it('renders focus buckets with overdue items', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="focus-bucket-overdue"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('ENG-1');
    expect(fixture.nativeElement.textContent).toContain('Fix overdue job');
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
});
