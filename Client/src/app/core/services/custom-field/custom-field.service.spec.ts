import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CustomFieldTypes } from '../../models/board.models';
import { CustomFieldService } from './custom-field.service';

describe('CustomFieldService', () => {
  let service: CustomFieldService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), CustomFieldService],
    });
    service = TestBed.inject(CustomFieldService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('manages board custom fields and card custom field values', async () => {
    const createPromise = firstValueFrom(
      service.createField('b-1', {
        name: 'Customer',
        fieldType: CustomFieldTypes.Text,
        showOnCardFace: true,
      }),
    );
    const createReq = httpMock.expectOne('/api/boards/b-1/custom-fields');
    expect(createReq.request.method).toBe('POST');
    createReq.flush({ id: 'cf-1', name: 'Customer' });
    await expect(createPromise).resolves.toMatchObject({ id: 'cf-1', name: 'Customer' });

    const setPromise = firstValueFrom(
      service.setCardValues('b-1', 'c-1', {
        values: [{ customFieldId: 'cf-1', textValue: 'Acme' }],
      }),
    );
    const setReq = httpMock.expectOne('/api/boards/b-1/cards/c-1/custom-fields');
    expect(setReq.request.method).toBe('PUT');
    setReq.flush([{ customFieldId: 'cf-1', textValue: 'Acme' }]);
    await expect(setPromise).resolves.toMatchObject([{ customFieldId: 'cf-1', textValue: 'Acme' }]);
  });
});
