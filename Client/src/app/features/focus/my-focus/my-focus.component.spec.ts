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
    await TestBed.configureTestingModule({
      imports: [MyFocusComponent],
      providers: [
        provideRouter([]),
        { provide: WorkspaceQueryService, useValue: mockWorkspaceQuery },
        {
          provide: TimeTrackingService,
          useValue: {
            activeTimer: signal(null),
            setActiveTimerSnapshot: vi.fn(),
            startTimer: vi.fn().mockReturnValue(of({})),
            stopTimer: vi.fn().mockReturnValue(of({})),
          },
        },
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
});
