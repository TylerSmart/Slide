import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BoardRoles } from '../../models/board.models';
import { BoardSharingService } from './board-sharing.service';

describe('BoardSharingService', () => {
  let service: BoardSharingService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), BoardSharingService],
    });
    service = TestBed.inject(BoardSharingService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('manages members via sharing endpoints', async () => {
    const listPromise = firstValueFrom(service.listMembers('b-1'));
    const listReq = httpMock.expectOne('/api/boards/b-1/sharing/members');
    expect(listReq.request.method).toBe('GET');
    listReq.flush([]);
    await expect(listPromise).resolves.toEqual([]);

    const addPromise = firstValueFrom(
      service.addMember('b-1', { identifier: 'bob', role: BoardRoles.Editor }),
    );
    const addReq = httpMock.expectOne('/api/boards/b-1/sharing/members');
    expect(addReq.request.method).toBe('POST');
    addReq.flush({ userId: 'u-2', username: 'bob', email: null, role: BoardRoles.Editor });
    await expect(addPromise).resolves.toMatchObject({ username: 'bob' });
  });

  it('manages public share links and constructs sanitized cover thumbnail URLs', async () => {
    const upsertPromise = firstValueFrom(service.upsertShareLink('b-1', { isActive: true }));
    const putReq = httpMock.expectOne('/api/boards/b-1/sharing/link');
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ id: 's-1', boardId: 'b-1', token: 'tok-abc', isActive: true });
    await expect(upsertPromise).resolves.toMatchObject({ token: 'tok-abc' });

    expect(service.getPublicCoverThumbnailUrl('tok abc', 'c-1', 'a-1')).toBe(
      '/api/share/tok%20abc/cards/c-1/attachments/a-1/thumbnail',
    );
  });
});
