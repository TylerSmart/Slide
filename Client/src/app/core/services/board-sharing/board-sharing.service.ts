import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  AddBoardMemberRequest,
  BoardMemberDetailDto,
  BoardShareLinkDto,
  PublicBoardDto,
  UpdateBoardMemberRoleRequest,
  UpsertBoardShareLinkRequest,
} from '../../models/board.models';

@Service()
export class BoardSharingService {
  private readonly http = inject(HttpClient);

  listMembers(boardId: string): Observable<readonly BoardMemberDetailDto[]> {
    return this.http.get<readonly BoardMemberDetailDto[]>(
      apiUrl(`/boards/${boardId}/sharing/members`),
    );
  }

  addMember(boardId: string, request: AddBoardMemberRequest): Observable<BoardMemberDetailDto> {
    return this.http.post<BoardMemberDetailDto>(
      apiUrl(`/boards/${boardId}/sharing/members`),
      request,
    );
  }

  updateMemberRole(
    boardId: string,
    targetUserId: string,
    request: UpdateBoardMemberRoleRequest,
  ): Observable<BoardMemberDetailDto> {
    return this.http.put<BoardMemberDetailDto>(
      apiUrl(`/boards/${boardId}/sharing/members/${targetUserId}`),
      request,
    );
  }

  removeMember(boardId: string, targetUserId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/sharing/members/${targetUserId}`));
  }

  getShareLink(boardId: string): Observable<BoardShareLinkDto | null> {
    return this.http.get<BoardShareLinkDto | null>(apiUrl(`/boards/${boardId}/sharing/link`));
  }

  upsertShareLink(
    boardId: string,
    request: UpsertBoardShareLinkRequest,
  ): Observable<BoardShareLinkDto> {
    return this.http.put<BoardShareLinkDto>(apiUrl(`/boards/${boardId}/sharing/link`), request);
  }

  rotateShareLink(boardId: string): Observable<BoardShareLinkDto> {
    return this.http.post<BoardShareLinkDto>(apiUrl(`/boards/${boardId}/sharing/link/rotate`), {});
  }

  revokeShareLink(boardId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/sharing/link`));
  }

  getPublicBoard(token: string): Observable<PublicBoardDto> {
    return this.http.get<PublicBoardDto>(apiUrl(`/share/${encodeURIComponent(token)}`));
  }

  getPublicCoverThumbnailUrl(token: string, cardId: string, attachmentId: string): string {
    return apiUrl(
      `/share/${encodeURIComponent(token)}/cards/${cardId}/attachments/${attachmentId}/thumbnail`,
    );
  }
}
