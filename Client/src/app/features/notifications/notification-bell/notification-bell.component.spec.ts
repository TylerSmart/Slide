import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { NotificationTypes } from '../../../core/models/notification.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { NotificationService } from '../../../core/services/notification/notification.service';
import { NotificationBellComponent } from './notification-bell.component';

describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  let component: NotificationBellComponent;
  const unreadCount = signal(2);
  const mockNotificationService = {
    unreadCount: unreadCount.asReadonly(),
    refreshUnreadCountSafe: vi.fn(),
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
        ],
      }),
    ),
    markAllRead: vi.fn(() => {
      unreadCount.set(0);
      return of(undefined);
    }),
    markRead: vi.fn(() => of(undefined)),
  };
  const mockRouter = { navigateByUrl: vi.fn() };

  beforeEach(async () => {
    unreadCount.set(2);
    mockNotificationService.refreshUnreadCountSafe.mockClear();
    mockNotificationService.getFeed.mockClear();
    mockNotificationService.markAllRead.mockClear();

    await TestBed.configureTestingModule({
      imports: [NotificationBellComponent],
      providers: [
        { provide: NotificationService, useValue: mockNotificationService },
        { provide: AuthService, useValue: { isAuthenticated: () => true } },
        { provide: Router, useValue: mockRouter },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NotificationBellComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('refreshes unread count on init, renders badge, and marks all read', () => {
    expect(mockNotificationService.refreshUnreadCountSafe).toHaveBeenCalledTimes(1);
    const badge = fixture.nativeElement.querySelector(
      '[data-testid="notification-unread-badge"]',
    ) as HTMLElement;
    expect(badge?.textContent?.trim()).toBe('2');
    expect(Number(getComputedStyle(badge).zIndex)).toBeGreaterThanOrEqual(2);

    component['loadFeed']();
    expect(component['items']()).toHaveLength(1);

    component['markAllRead']();
    fixture.detectChanges();
    expect(mockNotificationService.markAllRead).toHaveBeenCalledTimes(1);
    expect(
      fixture.nativeElement.querySelector('[data-testid="notification-unread-badge"]'),
    ).toBeNull();
  });
});
