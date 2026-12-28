import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { AnalyticsService } from './analytics.service';

describe('AnalyticsService', () => {
  let service: AnalyticsService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), AnalyticsService],
    });
    service = TestBed.inject(AnalyticsService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests board flow analytics with window days query param', async () => {
    const promise = firstValueFrom(service.getBoardAnalytics('b-1', 90));
    const req = httpMock.expectOne('/api/boards/b-1/analytics?days=90');
    expect(req.request.method).toBe('GET');
    req.flush({ boardId: 'b-1', windowDays: 90, activeCardCount: 4 });
    await expect(promise).resolves.toMatchObject({ boardId: 'b-1', windowDays: 90 });
  });

  it('appends optional filter and calculation flags from BoardAnalyticsQuery', async () => {
    const promise = firstValueFrom(
      service.getBoardAnalytics('b-1', {
        windowDays: 30,
        workItemTypeId: 'wit-1',
        assigneeId: 'u-1',
        labelId: 'lbl-1',
        excludeWeekends: true,
        windowRelativeCfd: true,
      }),
    );
    const req = httpMock.expectOne(
      '/api/boards/b-1/analytics?days=30&workItemTypeId=wit-1&assigneeId=u-1&labelId=lbl-1&excludeWeekends=true&windowRelativeCfd=true',
    );
    expect(req.request.method).toBe('GET');
    req.flush({ boardId: 'b-1', windowDays: 30, activeCardCount: 1 });
    await expect(promise).resolves.toMatchObject({ boardId: 'b-1' });
  });
});
