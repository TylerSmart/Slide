import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import type { CalendarFeedTokenDto } from '../../models/calendar-feed.models';

@Service()
export class CalendarFeedService {
  private readonly http = inject(HttpClient);

  getFeedStatus(): Observable<CalendarFeedTokenDto> {
    return this.http.get<CalendarFeedTokenDto>(apiUrl('/calendar/feed'));
  }

  generateOrRotateToken(): Observable<CalendarFeedTokenDto> {
    return this.http.post<CalendarFeedTokenDto>(apiUrl('/calendar/feed/token'), {});
  }

  revokeToken(): Observable<void> {
    return this.http.delete<void>(apiUrl('/calendar/feed/token'));
  }
}
