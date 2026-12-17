import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import type { BoardDetailDto } from '../../models/board.models';
import type { CardDetailDto } from '../../models/card.models';
import {
  BoardTemplateDto,
  CardTemplateDto,
  CreateBoardFromTemplateRequest,
  CreateCardTemplateRequest,
  InstantiateCardTemplateRequest,
  SaveBoardAsTemplateRequest,
  UpdateCardTemplateRequest,
} from '../../models/template.models';

@Service()
export class TemplateService {
  private readonly http = inject(HttpClient);

  listBoardTemplates(): Observable<BoardTemplateDto[]> {
    return this.http.get<BoardTemplateDto[]>(apiUrl('/templates/boards'));
  }

  saveBoardAsTemplate(
    boardId: string,
    request: SaveBoardAsTemplateRequest,
  ): Observable<BoardTemplateDto> {
    return this.http.post<BoardTemplateDto>(
      apiUrl(`/templates/boards/from-board/${boardId}`),
      request,
    );
  }

  createBoardFromTemplate(request: CreateBoardFromTemplateRequest): Observable<BoardDetailDto> {
    return this.http.post<BoardDetailDto>(apiUrl('/templates/boards/instantiate'), request);
  }

  deleteBoardTemplate(templateId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/templates/boards/${templateId}`));
  }

  listCardTemplates(boardId: string): Observable<CardTemplateDto[]> {
    return this.http.get<CardTemplateDto[]>(apiUrl(`/boards/${boardId}/card-templates`));
  }

  createCardTemplate(
    boardId: string,
    request: CreateCardTemplateRequest,
  ): Observable<CardTemplateDto> {
    return this.http.post<CardTemplateDto>(apiUrl(`/boards/${boardId}/card-templates`), request);
  }

  updateCardTemplate(
    boardId: string,
    templateId: string,
    request: UpdateCardTemplateRequest,
  ): Observable<CardTemplateDto> {
    return this.http.put<CardTemplateDto>(
      apiUrl(`/boards/${boardId}/card-templates/${templateId}`),
      request,
    );
  }

  deleteCardTemplate(boardId: string, templateId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/card-templates/${templateId}`));
  }

  instantiateCardTemplate(
    boardId: string,
    templateId: string,
    request: InstantiateCardTemplateRequest,
  ): Observable<CardDetailDto> {
    return this.http.post<CardDetailDto>(
      apiUrl(`/boards/${boardId}/card-templates/${templateId}/instantiate`),
      request,
    );
  }
}
