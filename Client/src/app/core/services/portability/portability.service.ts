import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import type { BoardDetailDto } from '../../models/board.models';
import type {
  CsvImportResultDto,
  ImportBoardCsvRequest,
  ImportBoardJsonRequest,
} from '../../models/portability.models';

@Service()
export class PortabilityService {
  private readonly http = inject(HttpClient);

  exportBoardJson(boardId: string): Observable<Blob> {
    return this.http.get(apiUrl(`/boards/${boardId}/export/json`), { responseType: 'blob' });
  }

  exportBoardCsv(boardId: string): Observable<Blob> {
    return this.http.get(apiUrl(`/boards/${boardId}/export/csv`), { responseType: 'blob' });
  }

  exportBoardMarkdown(boardId: string): Observable<Blob> {
    return this.http.get(apiUrl(`/boards/${boardId}/export/markdown`), { responseType: 'blob' });
  }

  exportBoardZip(boardId: string): Observable<Blob> {
    return this.http.get(apiUrl(`/boards/${boardId}/export/zip`), { responseType: 'blob' });
  }

  importBoardJson(request: ImportBoardJsonRequest): Observable<BoardDetailDto> {
    return this.http.post<BoardDetailDto>(apiUrl('/boards/import/json'), request);
  }

  importBoardZip(
    file: File,
    options?: {
      titleOverride?: string | null;
      keyPrefixOverride?: string | null;
      folderId?: string | null;
    },
  ): Observable<BoardDetailDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    if (options?.titleOverride) {
      formData.append('titleOverride', options.titleOverride);
    }
    if (options?.keyPrefixOverride) {
      formData.append('keyPrefixOverride', options.keyPrefixOverride);
    }
    if (options?.folderId) {
      formData.append('folderId', options.folderId);
    }
    return this.http.post<BoardDetailDto>(apiUrl('/boards/import/zip'), formData);
  }

  importBoardCsv(boardId: string, request: ImportBoardCsvRequest): Observable<CsvImportResultDto> {
    return this.http.post<CsvImportResultDto>(apiUrl(`/boards/${boardId}/import/csv`), request);
  }
}
