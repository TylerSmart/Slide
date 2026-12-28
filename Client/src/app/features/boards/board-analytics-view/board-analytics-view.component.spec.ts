import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { BoardFlowAnalyticsDto } from '../../../core/models/analytics.models';
import { ColumnStages } from '../../../core/models/board.models';
import { AnalyticsService } from '../../../core/services/analytics/analytics.service';
import { BoardAnalyticsViewComponent } from './board-analytics-view.component';

describe('BoardAnalyticsViewComponent', () => {
  let fixture: ComponentFixture<BoardAnalyticsViewComponent>;
  let component: BoardAnalyticsViewComponent;

  const sampleDto: BoardFlowAnalyticsDto = {
    boardId: 'b-1',
    windowDays: 30,
    activeCardCount: 4,
    activeStoryPoints: 13,
    completedInWindowCount: 2,
    completedInWindowPoints: 8,
    blockedCardCount: 1,
    overdueCardCount: 1,
    averageCycleTimeHours: 18.5,
    medianCycleTimeHours: 18.5,
    averageLeadTimeHours: 36,
    medianLeadTimeHours: 36,
    columnDistribution: [
      {
        columnId: 'col-1',
        title: 'In Progress',
        stage: ColumnStages.Active,
        color: '#2563eb',
        cardCount: 3,
        storyPoints: 10,
        wipLimit: 2,
        isOverWip: true,
      },
    ],
    weeklyThroughput: [{ weekStartIso: '2026-12-14', completedCards: 2, completedStoryPoints: 8 }],
    cumulativeFlow: [
      {
        dateIso: '2026-12-16',
        backlogCards: 1,
        activeCards: 2,
        doneCards: 1,
        backlogPoints: 3,
        activePoints: 5,
        donePoints: 5,
      },
      {
        dateIso: '2026-12-17',
        backlogCards: 0,
        activeCards: 2,
        doneCards: 2,
        backlogPoints: 0,
        activePoints: 5,
        donePoints: 8,
      },
    ],
  };

  const mockAnalyticsService = {
    getBoardAnalytics: vi.fn(() => of(sampleDto)),
  };

  beforeEach(async () => {
    mockAnalyticsService.getBoardAnalytics.mockClear();
    await TestBed.configureTestingModule({
      imports: [BoardAnalyticsViewComponent],
      providers: [{ provide: AnalyticsService, useValue: mockAnalyticsService }],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardAnalyticsViewComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('boardId', 'b-1');
    fixture.detectChanges();
  });

  it('loads flow metrics and renders Chart.js canvases for CFD, throughput, and over-WIP distribution', () => {
    expect(mockAnalyticsService.getBoardAnalytics).toHaveBeenCalledWith('b-1', 30);
    expect(
      fixture.nativeElement.querySelector('[data-testid="analytics-cfd-chart"] canvas'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="analytics-throughput-chart"] canvas'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="analytics-column-distribution"]')
        ?.textContent,
    ).toContain('In Progress');

    expect(component['cfdDatasets']().map((ds) => ds.data)).toEqual([
      [1, 2],
      [2, 2],
      [1, 0],
    ]);
    expect(component['throughputDatasets']()[0].data).toEqual([2]);

    component['weightMode'].set('points');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('8 pts');
    expect(component['cfdDatasets']().map((ds) => ds.data)).toEqual([
      [5, 8],
      [5, 5],
      [3, 0],
    ]);
    expect(component['throughputDatasets']()[0].data).toEqual([8]);
  });

  it('displays flow efficiency, 85th SLE, Aging WIP drill-down, Epic Burnup, and reloads on filter/toggle', () => {
    const richDto: BoardFlowAnalyticsDto = {
      ...sampleDto,
      cycleTimeSle85Hours: 24.0,
      flowEfficiencyPercent: 62.5,
      excludedNonDeliveryCount: 1,
      excludeWeekends: true,
      windowRelativeCfd: true,
      agingWip: [
        {
          cardId: 'card-aging',
          cardKey: 'FLO-9',
          title: 'Stuck Migration',
          columnId: 'col-1',
          columnTitle: 'In Progress',
          ageInActiveHours: 52.0,
          ageInCurrentColumnHours: 36.0,
          sle85Hours: 24.0,
          exceedsSle: true,
          isBlocked: true,
          isFlagged: false,
        },
      ],
      epicBurnup: [
        {
          epicCardId: 'card-epic',
          cardKey: 'FLO-1',
          title: 'Platform Scale',
          totalChildCards: 4,
          completedChildCards: 3,
          totalStoryPoints: 13,
          completedStoryPoints: 8,
          completionPercent: 75,
        },
      ],
    };
    mockAnalyticsService.getBoardAnalytics.mockReturnValue(of(richDto));

    const openedKeys: string[] = [];
    component.openCard.subscribe((k) => openedKeys.push(k));

    (
      fixture.nativeElement.querySelector(
        '[data-testid="analytics-exclude-weekends"]',
      ) as HTMLElement
    ).click();
    fixture.detectChanges();

    expect(mockAnalyticsService.getBoardAnalytics).toHaveBeenLastCalledWith(
      'b-1',
      expect.objectContaining({
        windowDays: 30,
        excludeWeekends: true,
        windowRelativeCfd: false,
      }),
    );

    expect(
      fixture.nativeElement.querySelector('[data-testid="analytics-efficiency-kpi"]')?.textContent,
    ).toContain('62.5%');
    expect(
      fixture.nativeElement.querySelector('[data-testid="analytics-efficiency-kpi"]')?.textContent,
    ).toContain('1 non-delivery excl.');

    const agingBtn = fixture.nativeElement.querySelector(
      '[data-testid="aging-wip-FLO-9"]',
    ) as HTMLButtonElement;
    expect(agingBtn.classList.contains('over-sle')).toBe(true);
    agingBtn.click();

    const epicBtn = fixture.nativeElement.querySelector(
      '[data-testid="epic-burnup-FLO-1"]',
    ) as HTMLButtonElement;
    expect(epicBtn.textContent).toContain('75%');
    epicBtn.click();

    expect(openedKeys).toEqual(['FLO-9', 'FLO-1']);
  });
});
