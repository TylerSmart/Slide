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

    const zipExportPromise = firstValueFrom(service.exportBoardZip('b-1'));
    const zipExportReq = httpMock.expectOne('/api/boards/b-1/export/zip');
    expect(zipExportReq.request.method).toBe('GET');
    expect(zipExportReq.request.responseType).toBe('blob');
    zipExportReq.flush(new Blob(['zip']));
    await expect(zipExportPromise).resolves.toBeInstanceOf(Blob);

    const file = new File(['zip'], 'test.slide.zip', { type: 'application/zip' });
    const zipImportPromise = firstValueFrom(
      service.importBoardZip(file, { titleOverride: 'Zip Board', keyPrefixOverride: 'ZIP' }),
    );
    const zipImportReq = httpMock.expectOne('/api/boards/import/zip');
    expect(zipImportReq.request.method).toBe('POST');
    expect(zipImportReq.request.body).toBeInstanceOf(FormData);
    zipImportReq.flush({ id: 'b-zip', title: 'Zip Board' });
    await expect(zipImportPromise).resolves.toMatchObject({ id: 'b-zip', title: 'Zip Board' });
  });
});
