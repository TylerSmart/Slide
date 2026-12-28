import { HttpClient } from '@angular/common/http';
import { Service, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  ActiveTimerDto,
  BoardTimeSummaryDto,
  CardTimeEntryDto,
  CreateManualTimeEntryRequest,
  StartTimerRequest,
  UpdateTimeEntryRequest,
} from '../../models/card.models';

export function formatDurationSeconds(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(safe / 3600);
  const minutes = Math.floor((safe % 3600) / 60);
  const seconds = safe % 60;

  if (hours > 0) {
    return `${hours}h ${String(minutes).padStart(2, '0')}m`;
  }
  if (minutes > 0) {
    return `${minutes}m ${String(seconds).padStart(2, '0')}s`;
  }
  return `${seconds}s`;
}

@Service()
export class TimeTrackingService {
  private readonly http = inject(HttpClient);
  private readonly activeTimerState = signal<ActiveTimerDto | null>(null);

  readonly activeTimer = this.activeTimerState.asReadonly();

  refreshActiveTimer(): Observable<ActiveTimerDto | null> {
    return this.http
      .get<ActiveTimerDto | null>(apiUrl('/time-entries/active'))
      .pipe(tap((active) => this.activeTimerState.set(active ?? null)));
  }

  startTimer(
    boardId: string,
    cardId: string,
    request?: StartTimerRequest,
    meta?: { boardTitle: string; cardKey: string; cardTitle: string },
  ): Observable<CardTimeEntryDto> {
    return this.http
      .post<CardTimeEntryDto>(
        apiUrl(`/boards/${boardId}/cards/${cardId}/time-entries/start`),
        request ?? {},
      )
      .pipe(
        tap((entry) => {
          this.activeTimerState.set({
            entryId: entry.id,
            boardId: entry.boardId,
            boardTitle: meta?.boardTitle ?? '',
            cardId: entry.cardId,
            cardKey: meta?.cardKey ?? '',
            cardTitle: meta?.cardTitle ?? '',
            startedAt: entry.startedAt,
            note: entry.note,
          });
        }),
      );
  }

  stopTimer(boardId: string, cardId: string, entryId: string): Observable<CardTimeEntryDto> {
    return this.http
      .post<CardTimeEntryDto>(
        apiUrl(`/boards/${boardId}/cards/${cardId}/time-entries/${entryId}/stop`),
        {},
      )
      .pipe(
        tap(() => {
          if (this.activeTimerState()?.entryId === entryId) {
            this.activeTimerState.set(null);
          }
        }),
      );
  }

  logManualTime(
    boardId: string,
    cardId: string,
    request: CreateManualTimeEntryRequest,
  ): Observable<CardTimeEntryDto> {
    return this.http.post<CardTimeEntryDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/time-entries/manual`),
      request,
    );
  }

  updateTimeEntry(
    boardId: string,
    cardId: string,
    entryId: string,
    request: UpdateTimeEntryRequest,
  ): Observable<CardTimeEntryDto> {
    return this.http.put<CardTimeEntryDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/time-entries/${entryId}`),
      request,
    );
  }

  getBoardTimeSummary(boardId: string, days?: number): Observable<BoardTimeSummaryDto> {
    const query = days && days > 0 ? `?days=${days}` : '';
    return this.http.get<BoardTimeSummaryDto>(
      apiUrl(`/boards/${boardId}/time-entries/summary${query}`),
    );
  }

  deleteTimeEntry(boardId: string, cardId: string, entryId: string): Observable<void> {
    return this.http
      .delete<void>(apiUrl(`/boards/${boardId}/cards/${cardId}/time-entries/${entryId}`))
      .pipe(
        tap(() => {
          if (this.activeTimerState()?.entryId === entryId) {
            this.activeTimerState.set(null);
          }
        }),
      );
  }

  setActiveTimerSnapshot(active: ActiveTimerDto | null): void {
    this.activeTimerState.set(active);
  }
}
