import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import type { BoardAnalyticsQuery, BoardFlowAnalyticsDto } from '../../models/analytics.models';

@Service()
export class AnalyticsService {
  private readonly http = inject(HttpClient);

  getBoardAnalytics(
    boardId: string,
    daysOrQuery: number | BoardAnalyticsQuery = 30,
  ): Observable<BoardFlowAnalyticsDto> {
    const query: BoardAnalyticsQuery =
      typeof daysOrQuery === 'number' ? { windowDays: daysOrQuery } : daysOrQuery;

    let params = new HttpParams().set('days', String(query.windowDays ?? 30));
    if (query.projectBoardId) {
      params = params.set('projectBoardId', query.projectBoardId);
    }
    if (query.workItemTypeId) {
      params = params.set('workItemTypeId', query.workItemTypeId);
    }
    if (query.assigneeId) {
      params = params.set('assigneeId', query.assigneeId);
    }
    if (query.labelId) {
      params = params.set('labelId', query.labelId);
    }
    if (query.excludeWeekends) {
      params = params.set('excludeWeekends', 'true');
    }
    if (query.windowRelativeCfd) {
      params = params.set('windowRelativeCfd', 'true');
    }

    return this.http.get<BoardFlowAnalyticsDto>(apiUrl(`/boards/${boardId}/analytics`), {
      params,
    });
  }
}
