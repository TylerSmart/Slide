import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { TimeTrackingService, formatDurationSeconds } from './time-tracking.service';

describe('TimeTrackingService', () => {
  let service: TimeTrackingService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), TimeTrackingService],
    });
    service = TestBed.inject(TimeTrackingService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('starts and stops timers while keeping activeTimer signal synchronized', async () => {
    const startPromise = firstValueFrom(
      service.startTimer(
        'b-1',
        'c-1',
        { note: 'Deep work' },
        { boardTitle: 'Core', cardKey: 'SLD-1', cardTitle: 'Ship Phase 3' },
      ),
    );
    const startReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/time-entries/start');
    expect(startReq.request.method).toBe('POST');
    startReq.flush({
      id: 'te-1',
      boardId: 'b-1',
      cardId: 'c-1',
      userId: 'u-1',
      username: 'alice',
      startedAt: '2026-12-17T10:00:00Z',
      endedAt: null,
      durationSeconds: 0,
      note: 'Deep work',
      isManual: false,
      createdAt: '2026-12-17T10:00:00Z',
    });
    await startPromise;
    expect(service.activeTimer()?.entryId).toBe('te-1');

    const stopPromise = firstValueFrom(service.stopTimer('b-1', 'c-1', 'te-1'));
    const stopReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/time-entries/te-1/stop');
    expect(stopReq.request.method).toBe('POST');
    stopReq.flush({ id: 'te-1', endedAt: '2026-12-17T10:15:00Z', durationSeconds: 900 });
    await stopPromise;
    expect(service.activeTimer()).toBeNull();
  });

  it('formats durations cleanly across seconds, minutes, and hours', () => {
    expect(formatDurationSeconds(45)).toBe('45s');
    expect(formatDurationSeconds(125)).toBe('2m 05s');
    expect(formatDurationSeconds(3900)).toBe('1h 05m');
  });
});
