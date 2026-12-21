import { OverlayContainer } from '@angular/cdk/overlay';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { NotificationTypes } from '../../../core/models/notification.models';
import { AccountService } from '../../../core/services/account/account.service';
import { AuthService } from '../../../core/services/auth/auth.service';
import { NotificationService } from '../../../core/services/notification/notification.service';
import { PwaService } from '../../../core/services/pwa/pwa.service';
import { NotificationBellComponent } from './notification-bell.component';

describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  let component: NotificationBellComponent;
  let overlayContainerElement: HTMLElement;
  const unreadCount = signal(2);
  const mockNotificationService = {
    unreadCount: unreadCount.asReadonly(),
    refreshUnreadCountSafe: vi.fn(),
    syncBrowserTimeZoneSafe: vi.fn(),
    getFeed: vi.fn(() =>
      of({
        unreadCount: 2,
        items: [
          {
            id: 'n-1',
            type: NotificationTypes.Mentioned,
            title: 'Alice mentioned you',
            body: 'Check SLIDE-1',
            actionUrl: '/b/b-1',
            boardId: 'b-1',
            cardId: null,
            isRead: false,
            readAt: null,
            createdAt: '2026-12-17T00:00:00Z',
          },
          {
            id: 'n-2',
            type: NotificationTypes.Overdue,
            title: 'Card overdue',
            body: 'Finish deployment checklist',
            actionUrl: '/b/b-2',
            boardId: 'b-2',
            cardId: 'c-2',
            isRead: true,
            readAt: '2026-12-17T01:00:00Z',
            createdAt: '2026-12-17T00:30:00Z',
          },
        ],
      }),
    ),
    markAllRead: vi.fn(() => {
      unreadCount.set(0);
      return of(undefined);
    }),
    markRead: vi.fn(() => {
      unreadCount.update((c) => Math.max(0, c - 1));
      return of(undefined);
    }),
  };
  const mockRouter = { navigateByUrl: vi.fn() };
  const mockAccountService = { openAccountSettingsDialog: vi.fn() };
  const mockPwaService = { setAppBadge: vi.fn() };

  beforeEach(async () => {
    unreadCount.set(2);
    mockNotificationService.refreshUnreadCountSafe.mockClear();
    mockNotificationService.syncBrowserTimeZoneSafe.mockClear();
    mockNotificationService.getFeed.mockClear();
    mockNotificationService.markAllRead.mockClear();
    mockNotificationService.markRead.mockClear();
    mockRouter.navigateByUrl.mockClear();
    mockAccountService.openAccountSettingsDialog.mockClear();
    mockPwaService.setAppBadge.mockClear();

    await TestBed.configureTestingModule({
      imports: [NotificationBellComponent],
      providers: [
        { provide: NotificationService, useValue: mockNotificationService },
        { provide: AuthService, useValue: { isAuthenticated: () => true } },
        { provide: Router, useValue: mockRouter },
        { provide: AccountService, useValue: mockAccountService },
        { provide: PwaService, useValue: mockPwaService },
      ],
    }).compileComponents();

    overlayContainerElement = TestBed.inject(OverlayContainer).getContainerElement();
    fixture = TestBed.createComponent(NotificationBellComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    overlayContainerElement.innerHTML = '';
  });

  it('refreshes unread count on init, renders mat-card feed items, opens notifications, and marks all read', () => {
    expect(mockNotificationService.refreshUnreadCountSafe).toHaveBeenCalledTimes(1);
    const badge = fixture.nativeElement.querySelector(
      '[data-testid="notification-unread-badge"]',
    ) as HTMLElement;
    expect(badge?.textContent?.trim()).toBe('2');
    expect(Number(getComputedStyle(badge).zIndex)).toBeGreaterThanOrEqual(2);

    const bellBtn = fixture.nativeElement.querySelector(
      '[data-testid="notification-bell-btn"]',
    ) as HTMLButtonElement;
    bellBtn.click();
    fixture.detectChanges();

    const cards = overlayContainerElement.querySelectorAll(
      'mat-card[data-testid="notification-feed-item"]',
    );
    expect(cards).toHaveLength(2);
    expect(cards[0].classList.contains('unread')).toBe(true);
    expect(cards[0].getAttribute('data-tone')).toBe('accent');
    expect(cards[0].textContent).toContain('Alice mentioned you');
    expect(cards[0].textContent).toContain('Mention');
    expect(cards[1].classList.contains('unread')).toBe(false);
    expect(cards[1].getAttribute('data-tone')).toBe('error');
    expect(cards[1].textContent).toContain('Overdue');

    (cards[0] as HTMLElement).click();
    fixture.detectChanges();
    expect(mockNotificationService.markRead).toHaveBeenCalledWith('n-1');
    expect(mockRouter.navigateByUrl).toHaveBeenCalledWith('/b/b-1');

    component['markAllRead']();
    fixture.detectChanges();
    expect(mockNotificationService.markAllRead).toHaveBeenCalledTimes(1);
    expect(
      fixture.nativeElement.querySelector('[data-testid="notification-unread-badge"]'),
    ).toBeNull();
  });

  it('maps notification types cleanly to metadata badges', () => {
    expect(component['notificationMeta'](NotificationTypes.Mentioned)).toEqual({
      icon: 'alternate_email',
      label: 'Mention',
      tone: 'accent',
    });
    expect(component['notificationMeta'](NotificationTypes.DueSoon)).toEqual({
      icon: 'schedule',
      label: 'Due soon',
      tone: 'warning',
    });
    expect(component['notificationMeta'](NotificationTypes.AutomationTriggered)).toEqual({
      icon: 'bolt',
      label: 'Automation',
      tone: 'neutral',
    });

    component['openNotificationSettings']();
    expect(mockAccountService.openAccountSettingsDialog).toHaveBeenCalledWith('notifications');
  });
});
