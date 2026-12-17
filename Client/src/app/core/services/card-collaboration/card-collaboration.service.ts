import { HttpClient } from '@angular/common/http';
import { DestroyRef, Service, inject } from '@angular/core';
import { Observable, map, of, tap } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  CardAttachmentDto,
  CardLinkViewDto,
  CardSummaryDto,
  CreateCardLinkRequest,
} from '../../models/card.models';

@Service()
export class CardCollaborationService {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly thumbnailCache = new Map<string, string>();

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.clearCache();
    });
  }

  uploadAttachment(boardId: string, cardId: string, file: File): Observable<CardAttachmentDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<CardAttachmentDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/attachments`),
      formData,
    );
  }

  downloadAttachment(boardId: string, cardId: string, attachmentId: string): Observable<Blob> {
    return this.http.get(
      apiUrl(`/boards/${boardId}/cards/${cardId}/attachments/${attachmentId}/download`),
      { responseType: 'blob' },
    );
  }

  getThumbnailObjectUrl(boardId: string, cardId: string, attachmentId: string): Observable<string> {
    const key = `${boardId}:${cardId}:${attachmentId}`;
    const existing = this.thumbnailCache.get(key);
    if (existing) {
      return of(existing);
    }

    return this.http
      .get(apiUrl(`/boards/${boardId}/cards/${cardId}/attachments/${attachmentId}/thumbnail`), {
        responseType: 'blob',
      })
      .pipe(
        map((blob) => URL.createObjectURL(blob)),
        tap((objectUrl) => {
          this.thumbnailCache.set(key, objectUrl);
        }),
      );
  }

  setCardCover(boardId: string, cardId: string, attachmentId: string): Observable<CardSummaryDto> {
    return this.http.put<CardSummaryDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/attachments/${attachmentId}/cover`),
      {},
    );
  }

  clearCardCover(boardId: string, cardId: string): Observable<CardSummaryDto> {
    return this.http.delete<CardSummaryDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/attachments/cover`),
    );
  }

  deleteAttachment(boardId: string, cardId: string, attachmentId: string): Observable<void> {
    this.revokeCachedThumbnail(boardId, cardId, attachmentId);
    return this.http.delete<void>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/attachments/${attachmentId}`),
    );
  }

  createLink(
    boardId: string,
    cardId: string,
    request: CreateCardLinkRequest,
  ): Observable<CardLinkViewDto> {
    return this.http.post<CardLinkViewDto>(
      apiUrl(`/boards/${boardId}/cards/${cardId}/links`),
      request,
    );
  }

  deleteLink(boardId: string, cardId: string, linkId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/cards/${cardId}/links/${linkId}`));
  }

  clearCache(): void {
    for (const objectUrl of this.thumbnailCache.values()) {
      URL.revokeObjectURL(objectUrl);
    }
    this.thumbnailCache.clear();
  }

  private revokeCachedThumbnail(boardId: string, cardId: string, attachmentId: string): void {
    const key = `${boardId}:${cardId}:${attachmentId}`;
    const existing = this.thumbnailCache.get(key);
    if (existing) {
      URL.revokeObjectURL(existing);
      this.thumbnailCache.delete(key);
    }
  }
}
