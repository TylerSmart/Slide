import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import { GlobalSearchResultDto, MyFocusResponseDto } from '../../models/workspace.models';

@Service()
export class WorkspaceQueryService {
  private readonly http = inject(HttpClient);

  search(query: string, boardId?: string, limit = 30): Observable<GlobalSearchResultDto> {
    let params = new HttpParams().set('limit', String(limit));
    if (query.trim()) {
      params = params.set('q', query.trim());
    }
    if (boardId) {
      params = params.set('boardId', boardId);
    }
    return this.http.get<GlobalSearchResultDto>(apiUrl('/search'), { params });
  }

  getMyFocus(tzOffsetMinutes = new Date().getTimezoneOffset()): Observable<MyFocusResponseDto> {
    const params = new HttpParams().set('tzOffsetMinutes', String(tzOffsetMinutes));
    return this.http.get<MyFocusResponseDto>(apiUrl('/focus'), { params });
  }
}
