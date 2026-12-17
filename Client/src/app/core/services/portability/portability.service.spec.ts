import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { PortabilityService } from './portability.service';

describe('PortabilityService', () => {
  let service: PortabilityService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), PortabilityService],
    });
    service = TestBed.inject(PortabilityService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('imports JSON backups and CSV batches via API endpoints', async () => {
    const jsonPromise = firstValueFrom(
      service.importBoardJson({ backup: { schemaVersion: '1.0' }, titleOverride: 'Restored' }),
    );
    const jsonReq = httpMock.expectOne('/api/boards/import/json');
    expect(jsonReq.request.method).toBe('POST');
    jsonReq.flush({ id: 'b-restored', title: 'Restored' });
    await expect(jsonPromise).resolves.toMatchObject({ id: 'b-restored', title: 'Restored' });

    const csvPromise = firstValueFrom(
      service.importBoardCsv('b-1', {
        csvContent: 'Title\nTask A',
        mapping: { titleColumn: 'Title' },
      }),
    );
    const csvReq = httpMock.expectOne('/api/boards/b-1/import/csv');
    expect(csvReq.request.method).toBe('POST');
    csvReq.flush({
      importedCardCount: 1,
      createdColumnCount: 0,
      createdLabelCount: 0,
      skippedRowCount: 0,
      warnings: [],
    });
    await expect(csvPromise).resolves.toMatchObject({ importedCardCount: 1 });
  });
});
