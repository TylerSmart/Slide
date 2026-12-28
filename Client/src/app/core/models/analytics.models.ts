import type { ColumnStage } from './board.models';

export interface BoardAnalyticsQuery {
  readonly windowDays?: number;
  readonly projectBoardId?: string | null;
  readonly workItemTypeId?: string | null;
  readonly assigneeId?: string | null;
  readonly labelId?: string | null;
  readonly excludeWeekends?: boolean;
  readonly windowRelativeCfd?: boolean;
}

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

export interface AgingWipItemDto {
  readonly cardId: string;
  readonly cardKey: string;
  readonly title: string;
  readonly columnId: string;
  readonly columnTitle: string;
  readonly ageInActiveHours: number;
  readonly ageInCurrentColumnHours: number;
  readonly sle85Hours: number | null;
  readonly exceedsSle: boolean;
  readonly isBlocked: boolean;
  readonly isFlagged: boolean;
}

export interface EpicBurnupItemDto {
  readonly epicCardId: string;
  readonly cardKey: string;
  readonly title: string;
  readonly totalChildCards: number;
  readonly completedChildCards: number;
  readonly totalStoryPoints: number;
  readonly completedStoryPoints: number;
  readonly completionPercent: number;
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
  readonly cycleTimeSle85Hours?: number | null;
  readonly flowEfficiencyPercent?: number | null;
  readonly excludedNonDeliveryCount?: number;
  readonly excludeWeekends?: boolean;
  readonly windowRelativeCfd?: boolean;
  readonly timeZoneId?: string | null;
  readonly agingWip?: readonly AgingWipItemDto[];
  readonly epicBurnup?: readonly EpicBurnupItemDto[];
}
