import type { ColumnStage } from './board.models';

export interface ColumnDistributionDto {
  readonly columnId: string;
  readonly title: string;
  readonly stage: ColumnStage;
  readonly color: string | null;
  readonly cardCount: number;
  readonly storyPoints: number;
  readonly wipLimit: number | null;
  readonly isOverWip: boolean;
}

export interface WeeklyThroughputPointDto {
  readonly weekStartIso: string;
  readonly completedCards: number;
  readonly completedStoryPoints: number;
}

export interface CfdPointDto {
  readonly dateIso: string;
  readonly backlogCards: number;
  readonly activeCards: number;
  readonly doneCards: number;
  readonly backlogPoints: number;
  readonly activePoints: number;
  readonly donePoints: number;
}

export interface BoardFlowAnalyticsDto {
  readonly boardId: string;
  readonly windowDays: number;
  readonly activeCardCount: number;
  readonly activeStoryPoints: number;
  readonly completedInWindowCount: number;
  readonly completedInWindowPoints: number;
  readonly blockedCardCount: number;
  readonly overdueCardCount: number;
  readonly averageCycleTimeHours: number | null;
  readonly medianCycleTimeHours: number | null;
  readonly averageLeadTimeHours: number | null;
  readonly medianLeadTimeHours: number | null;
  readonly columnDistribution: readonly ColumnDistributionDto[];
  readonly weeklyThroughput: readonly WeeklyThroughputPointDto[];
  readonly cumulativeFlow: readonly CfdPointDto[];
}
