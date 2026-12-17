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
});
