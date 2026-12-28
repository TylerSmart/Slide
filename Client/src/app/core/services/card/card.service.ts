import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import { BoardCardSortDirection, BoardCardSortField } from '../../models/board.models';
import {
  ApplyBoardSortOrderRequest,
  ApplyBoardSortOrderResultDto,
  BulkCardActionRequest,
  BulkCardActionResultDto,
  BulkEditCardsRequest,
  CardActivitiesPageDto,
  CardChecklistDto,
  CardChecklistItemDto,
  CardCommentDto,
  CardDetailDto,
  CardSummaryDto,
  ColumnCardsPageDto,
  CreateCardRequest,
  CreateChecklistItemRequest,
  CreateChecklistRequest,
  CreateCommentRequest,
  MoveCardRequest,
  SetCardFlagRequest,
  UpdateCardRequest,
  UpdateChecklistItemRequest,
  UpdateChecklistRequest,
  UpdateCommentRequest,
} from '../../models/card.models';

@Service()
export class CardService {
  private readonly http = inject(HttpClient);

  getCard(boardId: string, cardId: string): Observable<CardDetailDto> {
    return this.http.get<CardDetailDto>(apiUrl(`/boards/${boardId}/cards/${cardId}`));
  }

  getCardByKey(boardId: string, cardKey: string): Observable<CardDetailDto> {
    return this.http.get<CardDetailDto>(
      apiUrl(`/boards/${boardId}/cards/by-key/${encodeURIComponent(cardKey)}`),
    );
  }

  listArchivedCards(boardId: string, skip?: number, take?: number): Observable<CardSummaryDto[]> {
    let params = new HttpParams();
    if (skip !== undefined) {
      params = params.set('skip', String(skip));
    }
    if (take !== undefined) {
      params = params.set('take', String(take));
    }
    return this.http.get<CardSummaryDto[]>(apiUrl(`/boards/${boardId}/cards/archived`), { params });
  }

  listCardActivitiesPage(
    boardId: string,
    cardId: string,
    skip = 0,
    take = 50,
  ): Observable<CardActivitiesPageDto> {
    const params = new HttpParams().set('skip', String(skip)).set('take', String(take));
    return this.http.get<CardActivitiesPageDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/activities`),
      { params },
    );
  }

  listColumnCardsPage(
    boardId: string,
    columnIds: readonly string[],
    skip = 0,
    take = 20,
    sortBy?: BoardCardSortField | null,
    sortDir?: BoardCardSortDirection | null,
    excludeExpiredDone = false,
  ): Observable<ColumnCardsPageDto> {
    let params = new HttpParams().set('skip', String(skip)).set('take', String(take));
    for (const columnId of columnIds) {
      params = params.append('columnIds', columnId);
    }
    if (sortBy) {
      params = params.set('sortBy', sortBy);
      if (sortDir) {
        params = params.set('sortDir', sortDir);
      }
    }
    if (excludeExpiredDone) {
      params = params.set('excludeExpiredDone', 'true');
    }
    return this.http.get<ColumnCardsPageDto>(apiUrl(`/boards/${boardId}/cards`), { params });
  }

  applyBoardSortOrder(
    boardId: string,
    request: ApplyBoardSortOrderRequest,
  ): Observable<ApplyBoardSortOrderResultDto> {
    return this.http.post<ApplyBoardSortOrderResultDto>(
      apiUrl(`/boards/${boardId}/cards/apply-sort`),
      request,
    );
  }

  createCard(boardId: string, request: CreateCardRequest): Observable<CardDetailDto> {
    return this.http.post<CardDetailDto>(apiUrl(`/boards/${boardId}/cards`), request);
  }

  updateCard(
    boardId: string,
    cardId: string,
    request: UpdateCardRequest,
  ): Observable<CardDetailDto> {
    return this.http.put<CardDetailDto>(apiUrl(`/boards/${boardId}/cards/${cardId}`), request);
  }

  moveCard(boardId: string, cardId: string, request: MoveCardRequest): Observable<CardSummaryDto> {
    return this.http.post<CardSummaryDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/move`),
      request,
    );
  }

  requeueCard(boardId: string, cardId: string): Observable<CardDetailDto> {
    return this.http.post<CardDetailDto>(apiUrl(`/boards/${boardId}/cards/${cardId}/requeue`), {});
  }

  setCardFlag(
    boardId: string,
    cardId: string,
    request: SetCardFlagRequest,
  ): Observable<CardDetailDto> {
    return this.http.post<CardDetailDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/flag`),
      request,
    );
  }

  archiveCard(boardId: string, cardId: string): Observable<CardSummaryDto> {
    return this.http.post<CardSummaryDto>(apiUrl(`/boards/${boardId}/cards/${cardId}/archive`), {});
  }

  restoreCard(boardId: string, cardId: string): Observable<CardSummaryDto> {
    return this.http.post<CardSummaryDto>(apiUrl(`/boards/${boardId}/cards/${cardId}/restore`), {});
  }

  deleteCardPermanently(boardId: string, cardId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/cards/${cardId}`));
  }

  createChecklist(
    boardId: string,
    cardId: string,
    request: CreateChecklistRequest,
  ): Observable<CardChecklistDto> {
    return this.http.post<CardChecklistDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists`),
      request,
    );
  }

  updateChecklist(
    boardId: string,
    cardId: string,
    checklistId: string,
    request: UpdateChecklistRequest,
  ): Observable<CardChecklistDto> {
    return this.http.put<CardChecklistDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists/${checklistId}`),
      request,
    );
  }

  deleteChecklist(boardId: string, cardId: string, checklistId: string): Observable<void> {
    return this.http.delete<void>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists/${checklistId}`),
    );
  }

  createChecklistItem(
    boardId: string,
    cardId: string,
    checklistId: string,
    request: CreateChecklistItemRequest,
  ): Observable<CardChecklistItemDto> {
    return this.http.post<CardChecklistItemDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists/${checklistId}/items`),
      request,
    );
  }

  updateChecklistItem(
    boardId: string,
    cardId: string,
    checklistId: string,
    itemId: string,
    request: UpdateChecklistItemRequest,
  ): Observable<CardChecklistItemDto> {
    return this.http.put<CardChecklistItemDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists/${checklistId}/items/${itemId}`),
      request,
    );
  }

  deleteChecklistItem(
    boardId: string,
    cardId: string,
    checklistId: string,
    itemId: string,
  ): Observable<void> {
    return this.http.delete<void>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/checklists/${checklistId}/items/${itemId}`),
    );
  }

  createComment(
    boardId: string,
    cardId: string,
    request: CreateCommentRequest,
  ): Observable<CardCommentDto> {
    return this.http.post<CardCommentDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/comments`),
      request,
    );
  }

  updateComment(
    boardId: string,
    cardId: string,
    commentId: string,
    request: UpdateCommentRequest,
  ): Observable<CardCommentDto> {
    return this.http.put<CardCommentDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/comments/${commentId}`),
      request,
    );
  }

  deleteComment(boardId: string, cardId: string, commentId: string): Observable<void> {
    return this.http.delete<void>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/comments/${commentId}`),
    );
  }

  bulkAction(boardId: string, request: BulkCardActionRequest): Observable<BulkCardActionResultDto> {
    return this.http.post<BulkCardActionResultDto>(
      apiUrl(`/boards/${boardId}/cards/bulk`),
      request,
    );
  }

  bulkEditCards(
    boardId: string,
    request: BulkEditCardsRequest,
  ): Observable<BulkCardActionResultDto> {
    return this.http.post<BulkCardActionResultDto>(
      apiUrl(`/boards/${boardId}/cards/bulk-edit`),
      request,
    );
  }
}
