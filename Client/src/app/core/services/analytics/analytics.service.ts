import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import type { BoardFlowAnalyticsDto } from '../../models/analytics.models';

@Service()
export class AnalyticsService {
  private readonly http = inject(HttpClient);

  getBoardAnalytics(boardId: string, days = 30): Observable<BoardFlowAnalyticsDto> {
    const params = new HttpParams().set('days', String(days));
    return this.http.get<BoardFlowAnalyticsDto>(apiUrl(`/boards/${boardId}/analytics`), {
      params,
    });
  }
}
