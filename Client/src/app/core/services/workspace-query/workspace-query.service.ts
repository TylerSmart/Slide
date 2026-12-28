import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  GlobalSearchResultDto,
  MyFocusResponseDto,
  PinFocusCardRequest,
  ReorderFocusPinsRequest,
  SearchCardsFilter,
} from '../../models/workspace.models';

@Service()
export class WorkspaceQueryService {
  private readonly http = inject(HttpClient);

  search(
    query: string,
    boardId?: string,
    limit = 30,
    filter?: SearchCardsFilter | null,
    skip = 0,
  ): Observable<GlobalSearchResultDto> {
    let params = new HttpParams().set('limit', String(limit));
    if (skip > 0) {
      params = params.set('skip', String(skip));
    }
    if (query.trim()) {
      params = params.set('q', query.trim());
    }
    if (boardId) {
      params = params.set('boardId', boardId);
    }
    if (filter?.priority !== undefined && filter.priority !== null) {
      params = params.set('priority', String(filter.priority));
    }
    if (filter?.assigneeId) {
      params = params.set('assigneeId', filter.assigneeId);
    }
    if (filter?.labelId) {
      params = params.set('labelId', filter.labelId);
    }
    if (filter?.stage !== undefined && filter.stage !== null) {
      params = params.set('stage', String(filter.stage));
    }
    if (filter?.isOverdue !== undefined && filter.isOverdue !== null) {
      params = params.set('isOverdue', String(filter.isOverdue));
    }
    if (filter?.isFlagged !== undefined && filter.isFlagged !== null) {
      params = params.set('isFlagged', String(filter.isFlagged));
    }
    if (filter?.workItemTypeId) {
      params = params.set('workItemTypeId', filter.workItemTypeId);
    }
    return this.http.get<GlobalSearchResultDto>(apiUrl('/search'), { params });
  }

  getMyFocus(tzOffsetMinutes = new Date().getTimezoneOffset()): Observable<MyFocusResponseDto> {
    const params = new HttpParams().set('tzOffsetMinutes', String(tzOffsetMinutes));
    return this.http.get<MyFocusResponseDto>(apiUrl('/focus'), { params });
  }

  pinFocusCard(
    cardId: string,
    tzOffsetMinutes = new Date().getTimezoneOffset(),
  ): Observable<MyFocusResponseDto> {
    const request: PinFocusCardRequest = { cardId, tzOffsetMinutes };
    return this.http.post<MyFocusResponseDto>(apiUrl('/focus/pins'), request);
  }

  unpinFocusCard(
    cardId: string,
    tzOffsetMinutes = new Date().getTimezoneOffset(),
  ): Observable<MyFocusResponseDto> {
    const params = new HttpParams().set('tzOffsetMinutes', String(tzOffsetMinutes));
    return this.http.delete<MyFocusResponseDto>(apiUrl(`/focus/pins/${cardId}`), { params });
  }

  reorderFocusPins(
    orderedCardIds: readonly string[],
    tzOffsetMinutes = new Date().getTimezoneOffset(),
  ): Observable<MyFocusResponseDto> {
    const request: ReorderFocusPinsRequest = { orderedCardIds, tzOffsetMinutes };
    return this.http.put<MyFocusResponseDto>(apiUrl('/focus/pins/reorder'), request);
  }
}
