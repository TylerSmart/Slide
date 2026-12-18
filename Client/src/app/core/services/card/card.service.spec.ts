import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CardPriorities } from '../../models/board.models';
import { CardDetailDto } from '../../models/card.models';
import { CardService } from './card.service';

describe('CardService', () => {
  let service: CardService;
  let httpMock: HttpTestingController;

  const mockCard: CardDetailDto = {
    id: 'card-1',
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'SLD-1',
    title: 'Design Schema',
    descriptionMarkdown: null,
    position: 'V',
    priority: CardPriorities.High,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: null,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    isBlocked: false,
    activeBlockerCount: 0,
    labelIds: [],
    assignees: [],
    checklists: [],
    comments: [],
    activities: [],
    attachments: [],
    links: [],
    createdAt: '2026-12-17T00:00:00Z',
    modifiedAt: '2026-12-17T00:00:00Z',
    customFieldValues: [],
    timeEntries: [],
    totalTrackedSeconds: 0,
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), CardService],
    });
    service = TestBed.inject(CardService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('fetches card by key and creates a card', async () => {
    const getPromise = firstValueFrom(service.getCardByKey('b-1', 'SLD-1'));
    const getReq = httpMock.expectOne('/api/boards/b-1/cards/by-key/SLD-1');
    expect(getReq.request.method).toBe('GET');
    getReq.flush(mockCard);
    await expect(getPromise).resolves.toEqual(mockCard);

    const createPromise = firstValueFrom(
      service.createCard('b-1', { columnId: 'c-1', title: 'Design Schema' }),
    );
    const postReq = httpMock.expectOne('/api/boards/b-1/cards');
    expect(postReq.request.method).toBe('POST');
    postReq.flush(mockCard);
    await expect(createPromise).resolves.toEqual(mockCard);
  });

  it('moves, archives, and manages checklists/comments', async () => {
    const movePromise = firstValueFrom(
      service.moveCard('b-1', 'card-1', { targetColumnId: 'c-2' }),
    );
    const moveReq = httpMock.expectOne('/api/boards/b-1/cards/card-1/move');
    expect(moveReq.request.method).toBe('POST');
    moveReq.flush({});
    await expect(movePromise).resolves.toEqual({});

    const checklistPromise = firstValueFrom(
      service.createChecklist('b-1', 'card-1', { title: 'Checklist' }),
    );
    const clReq = httpMock.expectOne('/api/boards/b-1/cards/card-1/checklists');
    expect(clReq.request.method).toBe('POST');
    clReq.flush({});
    await expect(checklistPromise).resolves.toEqual({});

    const commentPromise = firstValueFrom(
      service.createComment('b-1', 'card-1', { bodyMarkdown: 'Nice!' }),
    );
    const cmReq = httpMock.expectOne('/api/boards/b-1/cards/card-1/comments');
    expect(cmReq.request.method).toBe('POST');
    cmReq.flush({});
    await expect(commentPromise).resolves.toEqual({});
  });

  it('fetches paginated column cards with sort params and applies sort order', async () => {
    const pagePromise = firstValueFrom(
      service.listColumnCardsPage('b-1', ['c-1', 'c-2'], 15, 20, 'createdAt', 'desc'),
    );
    const req = httpMock.expectOne(
      '/api/boards/b-1/cards?skip=15&take=20&columnIds=c-1&columnIds=c-2&sortBy=createdAt&sortDir=desc',
    );
    expect(req.request.method).toBe('GET');
    const mockPage = { cards: [], totalCount: 30, skip: 15, take: 20, hasMore: false };
    req.flush(mockPage);
    await expect(pagePromise).resolves.toEqual(mockPage);

    const applyPromise = firstValueFrom(
      service.applyBoardSortOrder('b-1', { sortField: 'title', sortDirection: 'asc' }),
    );
    const applyReq = httpMock.expectOne('/api/boards/b-1/cards/apply-sort');
    expect(applyReq.request.method).toBe('POST');
    expect(applyReq.request.body).toEqual({ sortField: 'title', sortDirection: 'asc' });
    const result = {
      updatedCardCount: 6,
      updatedColumnCount: 2,
      sortField: 'title',
      sortDirection: 'asc',
    };
    applyReq.flush(result);
    await expect(applyPromise).resolves.toEqual(result);
  });
});
