import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  CreateSavedBoardViewRequest,
  SavedBoardViewDto,
  UpdateSavedBoardViewRequest,
} from '../../models/board.models';

@Service()
export class SavedViewService {
  private readonly http = inject(HttpClient);

  listViews(boardId: string): Observable<SavedBoardViewDto[]> {
    return this.http.get<SavedBoardViewDto[]>(apiUrl(`/boards/${boardId}/views`));
  }

  createView(boardId: string, request: CreateSavedBoardViewRequest): Observable<SavedBoardViewDto> {
    return this.http.post<SavedBoardViewDto>(apiUrl(`/boards/${boardId}/views`), request);
  }

  updateView(
    boardId: string,
    viewId: string,
    request: UpdateSavedBoardViewRequest,
  ): Observable<SavedBoardViewDto> {
    return this.http.put<SavedBoardViewDto>(apiUrl(`/boards/${boardId}/views/${viewId}`), request);
  }

  deleteView(boardId: string, viewId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/views/${viewId}`));
  }
}
