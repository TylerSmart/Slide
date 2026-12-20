import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardHubSummaryDto,
  BoardRoles,
  CardDensities,
  ColumnStages,
} from '../../models/board.models';
import { BoardService } from './board.service';

describe('BoardService', () => {
  let service: BoardService;
  let httpMock: HttpTestingController;

  const mockHub: BoardHubSummaryDto = {
    folders: [],
    boards: [],
    focusCards: [],
  };

  const mockBoardDetail: BoardDetailDto = {
    id: 'b-1',
    title: 'Slide Roadmap',
    description: null,
    keyPrefix: 'SLD',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '2026-12-17T00:00:00Z',
    modifiedAt: '2026-12-17T00:00:00Z',
    members: [],
    columns: [],
    swimlanes: [],
    labels: [],
    cards: [],
    customFields: [],
    savedViews: [],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), BoardService],
    });
    service = TestBed.inject(BoardService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('fetches hub summary via GET /api/boards/hub with tzOffsetMinutes', async () => {
    const promise = firstValueFrom(service.getHub());
    const expectedOffset = String(new Date().getTimezoneOffset());
    const req = httpMock.expectOne(`/api/boards/hub?tzOffsetMinutes=${expectedOffset}`);
    expect(req.request.method).toBe('GET');
    req.flush(mockHub);
    await expect(promise).resolves.toEqual(mockHub);
  });

  it('creates board and column via POST endpoints', async () => {
    const boardPromise = firstValueFrom(service.createBoard({ title: 'Slide Roadmap' }));
    const boardReq = httpMock.expectOne('/api/boards');
    expect(boardReq.request.method).toBe('POST');
    boardReq.flush(mockBoardDetail);
    await expect(boardPromise).resolves.toEqual(mockBoardDetail);

    const colPromise = firstValueFrom(
      service.createColumn('b-1', { title: 'Review', stage: ColumnStages.Active }),
    );
    const colReq = httpMock.expectOne('/api/boards/b-1/columns');
    expect(colReq.request.method).toBe('POST');
    colReq.flush({
      id: 'c-1',
      boardId: 'b-1',
      title: 'Review',
      position: 'V',
      color: null,
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Active,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    });
    await expect(colPromise).resolves.toMatchObject({ id: 'c-1', title: 'Review' });
  });

  it('updates membership preferences and deletes board permanently', async () => {
    const prefPromise = firstValueFrom(service.updatePreferences('b-1', { isFavorite: true }));
    const prefReq = httpMock.expectOne('/api/boards/b-1/preferences');
    expect(prefReq.request.method).toBe('PUT');
    prefReq.flush({});
    await expect(prefPromise).resolves.toEqual({});

    const deletePromise = firstValueFrom(service.deleteBoardPermanently('b-1'));
    const delReq = httpMock.expectOne('/api/boards/b-1');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);
    await expect(deletePromise).resolves.toBeNull();
  });

  it('passes stage card limit and sort query params to GET /api/boards/{boardId} when requested', async () => {
    const promise = firstValueFrom(service.getBoard('b-1', false, true, 10, 'dueDate', 'asc'));
    const req = httpMock.expectOne(
      '/api/boards/b-1?includeArchivedCards=false&applyStageCardLimit=true&stageCardLimit=10&sortBy=dueDate&sortDir=asc',
    );
    expect(req.request.method).toBe('GET');
    req.flush(mockBoardDetail);
    await expect(promise).resolves.toEqual(mockBoardDetail);
  });
});
