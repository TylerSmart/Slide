import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { DigestFrequencies } from '../../models/notification.models';
import { AuthService } from '../auth/auth.service';
import { NotificationService } from './notification.service';

describe('NotificationService', () => {
  let service: NotificationService;
  let httpMock: HttpTestingController;
  let authenticated = true;

  beforeEach(() => {
    authenticated = true;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        NotificationService,
        { provide: AuthService, useValue: { isAuthenticated: () => authenticated } },
      ],
    });
    service = TestBed.inject(NotificationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads notification feed and updates unreadCount signal on read actions', async () => {
    const feedPromise = firstValueFrom(service.getFeed());
    const req = httpMock.expectOne('/api/notifications?unreadOnly=false&limit=40');
    expect(req.request.method).toBe('GET');
    req.flush({ unreadCount: 2, items: [] });
    await expect(feedPromise).resolves.toMatchObject({ unreadCount: 2 });
    expect(service.unreadCount()).toBe(2);

    const markOne = firstValueFrom(service.markRead('n-1'));
    const readReq = httpMock.expectOne('/api/notifications/n-1/read');
    expect(readReq.request.method).toBe('POST');
    readReq.flush(null);
    await markOne;
    expect(service.unreadCount()).toBe(1);

    const markAll = firstValueFrom(service.markAllRead());
    const allReq = httpMock.expectOne('/api/notifications/read-all');
    expect(allReq.request.method).toBe('POST');
    allReq.flush(null);
    await markAll;
    expect(service.unreadCount()).toBe(0);
  });

  it('skips unread count request when unauthenticated and saves preferences', async () => {
    authenticated = false;
    service.refreshUnreadCountSafe();
    expect(service.unreadCount()).toBe(0);

    const prefPromise = firstValueFrom(
      service.updatePreferences({
        notifyOnMention: true,
        notifyOnAssignment: true,
        notifyOnComment: true,
        notifyOnDueSoon: true,
        notifyOnBoardShare: true,
        notifyOnAutomation: false,
        enableWebPush: true,
        enableEmailDigest: true,
        digestFrequency: DigestFrequencies.Daily,
        quietHoursStartUtc: 22,
        quietHoursEndUtc: 7,
      }),
    );
    const req = httpMock.expectOne('/api/notifications/preferences');
    expect(req.request.method).toBe('PUT');
    req.flush({ enableEmailDigest: true, quietHoursStartUtc: 22, quietHoursEndUtc: 7 });
    await expect(prefPromise).resolves.toMatchObject({ enableEmailDigest: true });
  });

  it('syncs browser timezone once when authenticated', () => {
    service.syncBrowserTimeZoneSafe();
    const tzReq = httpMock.expectOne('/api/notifications/timezone');
    expect(tzReq.request.method).toBe('POST');
    expect(tzReq.request.body).toEqual({
      timeZoneId: Intl.DateTimeFormat().resolvedOptions().timeZone,
    });
    tzReq.flush(null);

    // Second call in same session is deduplicated
    service.syncBrowserTimeZoneSafe();
    httpMock.expectNone('/api/notifications/timezone');
  });
});
