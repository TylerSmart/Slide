export interface CalendarFeedTokenDto {
  readonly hasToken: boolean;
  readonly isActive: boolean;
  readonly token: string | null;
  readonly feedPath: string | null;
  readonly updatedAt: string | null;
}
