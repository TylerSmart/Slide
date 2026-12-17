import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CardLinkDirections } from '../../models/board.models';
import { CardCollaborationService } from './card-collaboration.service';

describe('CardCollaborationService', () => {
  let service: CardCollaborationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), CardCollaborationService],
    });
    service = TestBed.inject(CardCollaborationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    service.clearCache();
    httpMock.verify();
  });

  it('uploads attachments and sets card cover', async () => {
    const file = new File(['hello'], 'note.txt', { type: 'text/plain' });
    const uploadPromise = firstValueFrom(service.uploadAttachment('b-1', 'c-1', file));
    const uploadReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/attachments');
    expect(uploadReq.request.method).toBe('POST');
    expect(uploadReq.request.body instanceof FormData).toBe(true);
    uploadReq.flush({ id: 'a-1', originalFileName: 'note.txt' });
    await expect(uploadPromise).resolves.toMatchObject({ id: 'a-1' });

    const coverPromise = firstValueFrom(service.setCardCover('b-1', 'c-1', 'a-1'));
    const coverReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/attachments/a-1/cover');
    expect(coverReq.request.method).toBe('PUT');
    coverReq.flush({ id: 'c-1', coverAttachmentId: 'a-1' });
    await expect(coverPromise).resolves.toMatchObject({ coverAttachmentId: 'a-1' });
  });

  it('creates and deletes card links', async () => {
    const linkPromise = firstValueFrom(
      service.createLink('b-1', 'c-1', {
        targetCardId: 'c-2',
        direction: CardLinkDirections.Blocks,
      }),
    );
    const postReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/links');
    expect(postReq.request.method).toBe('POST');
    postReq.flush({ id: 'l-1', otherCardId: 'c-2', direction: CardLinkDirections.Blocks });
    await expect(linkPromise).resolves.toMatchObject({ id: 'l-1' });

    const delPromise = firstValueFrom(service.deleteLink('b-1', 'c-1', 'l-1'));
    const delReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/links/l-1');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);
    await expect(delPromise).resolves.toBeNull();
  });
});
