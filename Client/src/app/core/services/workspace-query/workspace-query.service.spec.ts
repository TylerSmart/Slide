import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { WorkspaceQueryService } from './workspace-query.service';

describe('WorkspaceQueryService', () => {
  let service: WorkspaceQueryService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), WorkspaceQueryService],
    });
    service = TestBed.inject(WorkspaceQueryService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('queries global search and My Focus endpoints', async () => {
    const searchPromise = firstValueFrom(service.search('release'));
    const searchReq = httpMock.expectOne('/api/search?limit=30&q=release');
    expect(searchReq.request.method).toBe('GET');
    searchReq.flush({ boards: [], cards: [] });
    await expect(searchPromise).resolves.toEqual({ boards: [], cards: [] });

    const focusPromise = firstValueFrom(service.getMyFocus(420));
    const focusReq = httpMock.expectOne('/api/focus?tzOffsetMinutes=420');
    expect(focusReq.request.method).toBe('GET');
    focusReq.flush({
      overdue: [],
      dueToday: [],
      upcoming: [],
      inProgressAndOther: [],
      activeTimer: null,
    });
    await focusPromise;
  });

  it('pins, unpins, and reorders Today Plan focus items', async () => {
    const emptyResponse = {
      overdue: [],
      dueToday: [],
      upcoming: [],
      inProgressAndOther: [],
      activeTimer: null,
      todayPlan: [],
      inProgress: [],
      backlog: [],
    };

    const pinPromise = firstValueFrom(service.pinFocusCard('card-1', 420));
    const pinReq = httpMock.expectOne('/api/focus/pins');
    expect(pinReq.request.method).toBe('POST');
    expect(pinReq.request.body).toEqual({ cardId: 'card-1', tzOffsetMinutes: 420 });
    pinReq.flush(emptyResponse);
    await pinPromise;

    const unpinPromise = firstValueFrom(service.unpinFocusCard('card-1', 420));
    const unpinReq = httpMock.expectOne('/api/focus/pins/card-1?tzOffsetMinutes=420');
    expect(unpinReq.request.method).toBe('DELETE');
    unpinReq.flush(emptyResponse);
    await unpinPromise;

    const reorderPromise = firstValueFrom(service.reorderFocusPins(['card-2', 'card-1'], 420));
    const reorderReq = httpMock.expectOne('/api/focus/pins/reorder');
    expect(reorderReq.request.method).toBe('PUT');
    expect(reorderReq.request.body).toEqual({
      orderedCardIds: ['card-2', 'card-1'],
      tzOffsetMinutes: 420,
    });
    reorderReq.flush(emptyResponse);
    await reorderPromise;
  });
});
