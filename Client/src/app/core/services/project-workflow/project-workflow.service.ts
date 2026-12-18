import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  CreateProjectBoardRequest,
  CreateWorkItemTypeRequest,
  ProjectBoardDto,
  UpdateProjectBoardRequest,
  UpdateWorkItemTypeRequest,
  WorkItemTypeDto,
} from '../../models/board.models';

@Service()
export class ProjectWorkflowService {
  private readonly http = inject(HttpClient);

  listWorkItemTypes(boardId: string): Observable<WorkItemTypeDto[]> {
    return this.http.get<WorkItemTypeDto[]>(apiUrl(`/boards/${boardId}/work-types`));
  }

  createWorkItemType(
    boardId: string,
    request: CreateWorkItemTypeRequest,
  ): Observable<WorkItemTypeDto> {
    return this.http.post<WorkItemTypeDto>(apiUrl(`/boards/${boardId}/work-types`), request);
  }

  updateWorkItemType(
    boardId: string,
    workItemTypeId: string,
    request: UpdateWorkItemTypeRequest,
  ): Observable<WorkItemTypeDto> {
    return this.http.put<WorkItemTypeDto>(
      apiUrl(`/boards/${boardId}/work-types/${workItemTypeId}`),
      request,
    );
  }

  deleteWorkItemType(
    boardId: string,
    workItemTypeId: string,
    replacementTypeId?: string | null,
  ): Observable<void> {
    let params = new HttpParams();
    if (replacementTypeId) {
      params = params.set('replacementTypeId', replacementTypeId);
    }
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/work-types/${workItemTypeId}`), {
      params,
    });
  }

  listSubBoards(boardId: string): Observable<ProjectBoardDto[]> {
    return this.http.get<ProjectBoardDto[]>(apiUrl(`/boards/${boardId}/sub-boards`));
  }

  createSubBoard(boardId: string, request: CreateProjectBoardRequest): Observable<ProjectBoardDto> {
    return this.http.post<ProjectBoardDto>(apiUrl(`/boards/${boardId}/sub-boards`), request);
  }

  updateSubBoard(
    boardId: string,
    projectBoardId: string,
    request: UpdateProjectBoardRequest,
  ): Observable<ProjectBoardDto> {
    return this.http.put<ProjectBoardDto>(
      apiUrl(`/boards/${boardId}/sub-boards/${projectBoardId}`),
      request,
    );
  }

  deleteSubBoard(boardId: string, projectBoardId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/sub-boards/${projectBoardId}`));
  }
}
