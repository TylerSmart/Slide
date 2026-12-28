export type NotificationType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9;

export const NotificationTypes = {
  Mentioned: 0 as NotificationType,
  CardAssigned: 1 as NotificationType,
  CommentAdded: 2 as NotificationType,
  DueSoon: 3 as NotificationType,
  Overdue: 4 as NotificationType,
  BoardShared: 5 as NotificationType,
  AutomationTriggered: 6 as NotificationType,
  DueToday: 7 as NotificationType,
  General: 8 as NotificationType,
  CardUnblocked: 9 as NotificationType,
} as const;

export type DigestFrequency = 0 | 1 | 2;

export const DigestFrequencies = {
  Off: 0 as DigestFrequency,
  Daily: 1 as DigestFrequency,
  Weekly: 2 as DigestFrequency,
} as const;

export interface UserNotificationDto {
  readonly id: string;
  readonly type: NotificationType;
  readonly title: string;
  readonly body: string;
  readonly actionUrl: string | null;
  readonly boardId: string | null;
  readonly cardId: string | null;
  readonly isRead: boolean;
  readonly readAt: string | null;
  readonly createdAt: string;
  readonly groupCount?: number;
}

export interface NotificationFeedDto {
  readonly unreadCount: number;
  readonly items: readonly UserNotificationDto[];
}

export interface UnreadCountDto {
  readonly unreadCount: number;
}

export interface UserNotificationPreferenceDto {
  readonly notifyOnMention: boolean;
  readonly notifyOnAssignment: boolean;
  readonly notifyOnComment: boolean;
  readonly notifyOnDueSoon: boolean;
  readonly notifyOnOverdue?: boolean;
  readonly notifyOnBoardShare: boolean;
  readonly notifyOnAutomation: boolean;
  readonly enableWebPush: boolean;
  readonly enableEmailDigest: boolean;
  readonly digestFrequency: DigestFrequency;
  readonly quietHoursStartUtc: number | null;
  readonly quietHoursEndUtc: number | null;
  readonly notifyOnDueToday?: boolean;
  readonly dueTodayReminderTime?: string | null;
  readonly dueTodayReminderTimes?: readonly string[] | null;
  readonly timeZoneId?: string | null;
}

export type UpdateNotificationPreferencesRequest = UserNotificationPreferenceDto;
