import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  BoardCardSortDirection,
  BoardCardSortField,
  BoardColumnDto,
  BoardDetailDto,
  BoardFolderDto,
  BoardHubSummaryDto,
  BoardLabelDto,
  BoardSummaryDto,
  BoardSwimlaneDto,
  CreateBoardColumnRequest,
  CreateBoardFolderRequest,
  CreateBoardLabelRequest,
  CreateBoardRequest,
  CreateBoardSwimlaneRequest,
  MoveBoardColumnRequest,
  MoveBoardSwimlaneRequest,
  ReorderBoardLabelsRequest,
  UpdateBoardColumnRequest,
  UpdateBoardFolderRequest,
  UpdateBoardLabelRequest,
  UpdateBoardMembershipPreferencesRequest,
  UpdateBoardRequest,
  UpdateBoardSwimlaneRequest,
} from '../../models/board.models';

@Service()
export class BoardService {
  private readonly http = inject(HttpClient);

  getHub(): Observable<BoardHubSummaryDto> {
    const params = new HttpParams().set('tzOffsetMinutes', String(new Date().getTimezoneOffset()));
    return this.http.get<BoardHubSummaryDto>(apiUrl('/boards/hub'), { params });
  }

  listBoards(includeArchived = false): Observable<BoardSummaryDto[]> {
    const params = new HttpParams()
      .set('includeArchived', String(includeArchived))
      .set('tzOffsetMinutes', String(new Date().getTimezoneOffset()));
    return this.http.get<BoardSummaryDto[]>(apiUrl('/boards'), { params });
  }

  getBoard(
    boardId: string,
    includeArchivedCards = false,
    applyStageCardLimit = false,
    stageCardLimit?: number | null,
    sortBy?: BoardCardSortField | null,
    sortDir?: BoardCardSortDirection | null,
  ): Observable<BoardDetailDto> {
    let params = new HttpParams().set('includeArchivedCards', String(includeArchivedCards));
    if (applyStageCardLimit) {
      params = params.set('applyStageCardLimit', 'true');
      if (stageCardLimit !== undefined && stageCardLimit !== null) {
        params = params.set('stageCardLimit', String(stageCardLimit));
      }
    }
    if (sortBy) {
      params = params.set('sortBy', sortBy);
      if (sortDir) {
        params = params.set('sortDir', sortDir);
      }
    }
    return this.http.get<BoardDetailDto>(apiUrl(`/boards/${boardId}`), { params });
  }

  createBoard(request: CreateBoardRequest): Observable<BoardDetailDto> {
    return this.http.post<BoardDetailDto>(apiUrl('/boards'), request);
  }

  updateBoard(boardId: string, request: UpdateBoardRequest): Observable<BoardSummaryDto> {
    return this.http.put<BoardSummaryDto>(apiUrl(`/boards/${boardId}`), request);
  }

  updatePreferences(
    boardId: string,
    request: UpdateBoardMembershipPreferencesRequest,
  ): Observable<BoardSummaryDto> {
    return this.http.put<BoardSummaryDto>(apiUrl(`/boards/${boardId}/preferences`), request);
  }

  archiveBoard(boardId: string): Observable<BoardSummaryDto> {
    return this.http.post<BoardSummaryDto>(apiUrl(`/boards/${boardId}/archive`), {});
  }

  restoreBoard(boardId: string): Observable<BoardSummaryDto> {
    return this.http.post<BoardSummaryDto>(apiUrl(`/boards/${boardId}/restore`), {});
  }

  deleteBoardPermanently(boardId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}`));
  }

  createFolder(request: CreateBoardFolderRequest): Observable<BoardFolderDto> {
    return this.http.post<BoardFolderDto>(apiUrl('/folders'), request);
  }

  updateFolder(folderId: string, request: UpdateBoardFolderRequest): Observable<BoardFolderDto> {
    return this.http.put<BoardFolderDto>(apiUrl(`/folders/${folderId}`), request);
  }

  deleteFolder(folderId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/folders/${folderId}`));
  }

  createColumn(boardId: string, request: CreateBoardColumnRequest): Observable<BoardColumnDto> {
    return this.http.post<BoardColumnDto>(apiUrl(`/boards/${boardId}/columns`), request);
  }

  updateColumn(
    boardId: string,
    columnId: string,
    request: UpdateBoardColumnRequest,
  ): Observable<BoardColumnDto> {
    return this.http.put<BoardColumnDto>(apiUrl(`/boards/${boardId}/columns/${columnId}`), request);
  }

  moveColumn(
    boardId: string,
    columnId: string,
    request: MoveBoardColumnRequest,
  ): Observable<BoardColumnDto> {
    return this.http.post<BoardColumnDto>(
      apiUrl(`/boards/${boardId}/columns/${columnId}/move`),
      request,
    );
  }

  archiveColumn(boardId: string, columnId: string): Observable<BoardColumnDto> {
    return this.http.post<BoardColumnDto>(
      apiUrl(`/boards/${boardId}/columns/${columnId}/archive`),
      {},
    );
  }

  restoreColumn(boardId: string, columnId: string): Observable<BoardColumnDto> {
    return this.http.post<BoardColumnDto>(
      apiUrl(`/boards/${boardId}/columns/${columnId}/restore`),
      {},
    );
  }

  deleteColumnPermanently(boardId: string, columnId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/columns/${columnId}`));
  }

  createSwimlane(
    boardId: string,
    request: CreateBoardSwimlaneRequest,
  ): Observable<BoardSwimlaneDto> {
    return this.http.post<BoardSwimlaneDto>(apiUrl(`/boards/${boardId}/swimlanes`), request);
  }

  updateSwimlane(
    boardId: string,
    swimlaneId: string,
    request: UpdateBoardSwimlaneRequest,
  ): Observable<BoardSwimlaneDto> {
    return this.http.put<BoardSwimlaneDto>(
      apiUrl(`/boards/${boardId}/swimlanes/${swimlaneId}`),
      request,
    );
  }

  moveSwimlane(
    boardId: string,
    swimlaneId: string,
    request: MoveBoardSwimlaneRequest,
  ): Observable<BoardSwimlaneDto> {
    return this.http.post<BoardSwimlaneDto>(
      apiUrl(`/boards/${boardId}/swimlanes/${swimlaneId}/move`),
      request,
    );
  }

  archiveSwimlane(boardId: string, swimlaneId: string): Observable<BoardSwimlaneDto> {
    return this.http.post<BoardSwimlaneDto>(
      apiUrl(`/boards/${boardId}/swimlanes/${swimlaneId}/archive`),
      {},
    );
  }

  restoreSwimlane(boardId: string, swimlaneId: string): Observable<BoardSwimlaneDto> {
    return this.http.post<BoardSwimlaneDto>(
      apiUrl(`/boards/${boardId}/swimlanes/${swimlaneId}/restore`),
      {},
    );
  }

  deleteSwimlanePermanently(boardId: string, swimlaneId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/swimlanes/${swimlaneId}`));
  }

  createLabel(boardId: string, request: CreateBoardLabelRequest): Observable<BoardLabelDto> {
    return this.http.post<BoardLabelDto>(apiUrl(`/boards/${boardId}/labels`), request);
  }

  updateLabel(
    boardId: string,
    labelId: string,
    request: UpdateBoardLabelRequest,
  ): Observable<BoardLabelDto> {
    return this.http.put<BoardLabelDto>(apiUrl(`/boards/${boardId}/labels/${labelId}`), request);
  }

  deleteLabel(boardId: string, labelId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/labels/${labelId}`));
  }

  reorderLabels(boardId: string, request: ReorderBoardLabelsRequest): Observable<BoardLabelDto[]> {
    return this.http.put<BoardLabelDto[]>(apiUrl(`/boards/${boardId}/labels/reorder`), request);
  }
}
