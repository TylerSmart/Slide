import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CardPriorities } from '../../models/board.models';
import { TemplateService } from './template.service';

describe('TemplateService', () => {
  let service: TemplateService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), TemplateService],
    });
    service = TestBed.inject(TemplateService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('lists board templates and creates a board from template', async () => {
    const listPromise = firstValueFrom(service.listBoardTemplates());
    const listReq = httpMock.expectOne('/api/templates/boards');
    expect(listReq.request.method).toBe('GET');
    listReq.flush([{ templateKey: 'personal-sprint', name: 'Personal Sprint', isBuiltIn: true }]);
    await expect(listPromise).resolves.toHaveLength(1);

    const createPromise = firstValueFrom(
      service.createBoardFromTemplate({ templateKey: 'personal-sprint', title: 'My Sprint' }),
    );
    const createReq = httpMock.expectOne('/api/templates/boards/instantiate');
    expect(createReq.request.method).toBe('POST');
    createReq.flush({ id: 'b-1', title: 'My Sprint' });
    await expect(createPromise).resolves.toMatchObject({ id: 'b-1', title: 'My Sprint' });
  });

  it('creates and instantiates card templates', async () => {
    const createPromise = firstValueFrom(
      service.createCardTemplate('b-1', {
        name: 'Daily Sync',
        titlePattern: 'Sync {{date}}',
        priority: CardPriorities.Medium,
      }),
    );
    const createReq = httpMock.expectOne('/api/boards/b-1/card-templates');
    expect(createReq.request.method).toBe('POST');
    createReq.flush({ id: 'ct-1', name: 'Daily Sync' });
    await expect(createPromise).resolves.toMatchObject({ id: 'ct-1' });

    const instPromise = firstValueFrom(
      service.instantiateCardTemplate('b-1', 'ct-1', { columnId: 'col-1' }),
    );
    const instReq = httpMock.expectOne('/api/boards/b-1/card-templates/ct-1/instantiate');
    expect(instReq.request.method).toBe('POST');
    instReq.flush({ id: 'card-1', cardKey: 'SLD-1' });
    await expect(instPromise).resolves.toMatchObject({ id: 'card-1' });
  });
});
