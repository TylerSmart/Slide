import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  BoardCustomFieldDto,
  CreateBoardCustomFieldRequest,
  UpdateBoardCustomFieldRequest,
} from '../../models/board.models';
import { CardCustomFieldValueDto, SetCardCustomFieldValuesRequest } from '../../models/card.models';

@Service()
export class CustomFieldService {
  private readonly http = inject(HttpClient);

  listFields(boardId: string): Observable<BoardCustomFieldDto[]> {
    return this.http.get<BoardCustomFieldDto[]>(apiUrl(`/boards/${boardId}/custom-fields`));
  }

  createField(
    boardId: string,
    request: CreateBoardCustomFieldRequest,
  ): Observable<BoardCustomFieldDto> {
    return this.http.post<BoardCustomFieldDto>(apiUrl(`/boards/${boardId}/custom-fields`), request);
  }

  updateField(
    boardId: string,
    fieldId: string,
    request: UpdateBoardCustomFieldRequest,
  ): Observable<BoardCustomFieldDto> {
    return this.http.put<BoardCustomFieldDto>(
      apiUrl(`/boards/${boardId}/custom-fields/${fieldId}`),
      request,
    );
  }

  deleteField(boardId: string, fieldId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/custom-fields/${fieldId}`));
  }

  setCardValues(
    boardId: string,
    cardId: string,
    request: SetCardCustomFieldValuesRequest,
  ): Observable<CardCustomFieldValueDto[]> {
    return this.http.put<CardCustomFieldValueDto[]>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/custom-fields`),
      request,
    );
  }
}
