import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CalendarFeedService } from './calendar-feed.service';

describe('CalendarFeedService', () => {
  let service: CalendarFeedService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), CalendarFeedService],
    });
    service = TestBed.inject(CalendarFeedService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('fetches status, mints token, and revokes feed', async () => {
    const statusPromise = firstValueFrom(service.getFeedStatus());
    const sReq = httpMock.expectOne('/api/calendar/feed');
    expect(sReq.request.method).toBe('GET');
    sReq.flush({ hasToken: false, isActive: false, token: null, feedPath: null, updatedAt: null });
    await expect(statusPromise).resolves.toMatchObject({ hasToken: false });

    const mintPromise = firstValueFrom(service.generateOrRotateToken());
    const mReq = httpMock.expectOne('/api/calendar/feed/token');
    expect(mReq.request.method).toBe('POST');
    mReq.flush({
      hasToken: true,
      isActive: true,
      token: 'tok',
      feedPath: '/api/calendar/tok.ics',
      updatedAt: null,
    });
    await expect(mintPromise).resolves.toMatchObject({ token: 'tok' });

    const revPromise = firstValueFrom(service.revokeToken());
    const rReq = httpMock.expectOne('/api/calendar/feed/token');
    expect(rReq.request.method).toBe('DELETE');
    rReq.flush(null);
    await revPromise;
  });
});
