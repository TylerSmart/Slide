import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiUrl } from '../../api/api-url';
import {
  BoardAutomationRuleDto,
  BoardWebhookDto,
  CreateBoardAutomationRuleRequest,
  CreateBoardWebhookRequest,
  CreateRecurringCardRuleRequest,
  RecurringCardRuleDto,
  UpdateBoardAutomationRuleRequest,
  UpdateBoardWebhookRequest,
  UpdateRecurringCardRuleRequest,
  WebhookSendResult,
} from '../../models/automation.models';
import type { CardDetailDto } from '../../models/card.models';
import { NotificationService } from '../notification/notification.service';

@Service()
export class AutomationService {
  private readonly http = inject(HttpClient);
  private readonly notificationService = inject(NotificationService);

  listRecurringRules(boardId: string): Observable<RecurringCardRuleDto[]> {
    return this.http.get<RecurringCardRuleDto[]>(apiUrl(`/boards/${boardId}/recurring-rules`));
  }

  createRecurringRule(
    boardId: string,
    request: CreateRecurringCardRuleRequest,
  ): Observable<RecurringCardRuleDto> {
    return this.http.post<RecurringCardRuleDto>(
      apiUrl(`/boards/${boardId}/recurring-rules`),
      request,
    );
  }

  updateRecurringRule(
    boardId: string,
    ruleId: string,
    request: UpdateRecurringCardRuleRequest,
  ): Observable<RecurringCardRuleDto> {
    return this.http.put<RecurringCardRuleDto>(
      apiUrl(`/boards/${boardId}/recurring-rules/${ruleId}`),
      request,
    );
  }

  deleteRecurringRule(boardId: string, ruleId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/recurring-rules/${ruleId}`));
  }

  runRecurringRuleNow(boardId: string, ruleId: string): Observable<CardDetailDto> {
    return this.http
      .post<CardDetailDto>(apiUrl(`/boards/${boardId}/recurring-rules/${ruleId}/run-now`), {})
      .pipe(tap(() => this.notificationService.refreshUnreadCountSafe()));
  }

  listAutomationRules(boardId: string): Observable<BoardAutomationRuleDto[]> {
    return this.http.get<BoardAutomationRuleDto[]>(apiUrl(`/boards/${boardId}/automations`));
  }

  createAutomationRule(
    boardId: string,
    request: CreateBoardAutomationRuleRequest,
  ): Observable<BoardAutomationRuleDto> {
    return this.http.post<BoardAutomationRuleDto>(
      apiUrl(`/boards/${boardId}/automations`),
      request,
    );
  }

  updateAutomationRule(
    boardId: string,
    ruleId: string,
    request: UpdateBoardAutomationRuleRequest,
  ): Observable<BoardAutomationRuleDto> {
    return this.http.put<BoardAutomationRuleDto>(
      apiUrl(`/boards/${boardId}/automations/${ruleId}`),
      request,
    );
  }

  deleteAutomationRule(boardId: string, ruleId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/automations/${ruleId}`));
  }

  listWebhooks(boardId: string): Observable<BoardWebhookDto[]> {
    return this.http.get<BoardWebhookDto[]>(apiUrl(`/boards/${boardId}/webhooks`));
  }

  createWebhook(boardId: string, request: CreateBoardWebhookRequest): Observable<BoardWebhookDto> {
    return this.http.post<BoardWebhookDto>(apiUrl(`/boards/${boardId}/webhooks`), request);
  }

  updateWebhook(
    boardId: string,
    webhookId: string,
    request: UpdateBoardWebhookRequest,
  ): Observable<BoardWebhookDto> {
    return this.http.put<BoardWebhookDto>(
      apiUrl(`/boards/${boardId}/webhooks/${webhookId}`),
      request,
    );
  }

  deleteWebhook(boardId: string, webhookId: string): Observable<void> {
    return this.http.delete<void>(apiUrl(`/boards/${boardId}/webhooks/${webhookId}`));
  }

  sendTestWebhook(boardId: string, webhookId: string): Observable<WebhookSendResult> {
    return this.http.post<WebhookSendResult>(
      apiUrl(`/boards/${boardId}/webhooks/${webhookId}/test`),
      {},
    );
  }
}
