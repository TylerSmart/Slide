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

  it('updates a time entry and fetches board time summary', async () => {
    const updatePromise = firstValueFrom(
      service.updateTimeEntry('b-1', 'c-1', 'te-2', {
        durationSeconds: 2700,
        note: 'Adjusted pairing duration',
        updateNote: true,
      }),
    );
    const putReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/time-entries/te-2');
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body).toEqual({
      durationSeconds: 2700,
      note: 'Adjusted pairing duration',
      updateNote: true,
    });
    putReq.flush({
      id: 'te-2',
      boardId: 'b-1',
      cardId: 'c-1',
      userId: 'u-1',
      username: 'alice',
      startedAt: '2026-12-17T10:00:00Z',
      endedAt: '2026-12-17T10:45:00Z',
      durationSeconds: 2700,
      note: 'Adjusted pairing duration',
      isManual: true,
      createdAt: '2026-12-17T10:00:00Z',
    });
    const updated = await updatePromise;
    expect(updated.durationSeconds).toBe(2700);

    const summaryPromise = firstValueFrom(service.getBoardTimeSummary('b-1', 14));
    const summaryReq = httpMock.expectOne('/api/boards/b-1/time-entries/summary?days=14');
    expect(summaryReq.request.method).toBe('GET');
    summaryReq.flush({
      boardId: 'b-1',
      totalTrackedSeconds: 2700,
      totalEstimatedMinutes: 60,
      byUser: [],
      byWorkType: [],
      topCards: [],
    });
    const summary = await summaryPromise;
    expect(summary.totalTrackedSeconds).toBe(2700);
    expect(summary.totalEstimatedMinutes).toBe(60);
  });
});
