import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SavedViewService } from './saved-view.service';

describe('SavedViewService', () => {
  let service: SavedViewService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), SavedViewService],
    });
    service = TestBed.inject(SavedViewService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('creates and deletes saved board views', async () => {
    const createPromise = firstValueFrom(
      service.createView('b-1', {
        name: 'Sprint List',
        viewMode: 'list',
        filterJson: '{}',
        isShared: true,
      }),
    );
    const req = httpMock.expectOne('/api/boards/b-1/views');
    expect(req.request.method).toBe('POST');
    req.flush({ id: 'v-1', name: 'Sprint List' });
    await expect(createPromise).resolves.toMatchObject({ id: 'v-1', name: 'Sprint List' });

    const delPromise = firstValueFrom(service.deleteView('b-1', 'v-1'));
    const delReq = httpMock.expectOne('/api/boards/b-1/views/v-1');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);
    await delPromise;
  });
});
