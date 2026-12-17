import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import {
  AutomationActionTypes,
  AutomationTriggerTypes,
  RecurrenceFrequencies,
  WebhookFormats,
} from '../../models/automation.models';
import { CardPriorities } from '../../models/board.models';
import { NotificationService } from '../notification/notification.service';
import { AutomationService } from './automation.service';

describe('AutomationService', () => {
  let service: AutomationService;
  let httpMock: HttpTestingController;
  const mockNotificationService = {
    refreshUnreadCountSafe: vi.fn(),
  };

  beforeEach(() => {
    mockNotificationService.refreshUnreadCountSafe.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        AutomationService,
        { provide: NotificationService, useValue: mockNotificationService },
      ],
    });
    service = TestBed.inject(AutomationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('creates and runs recurring card rules', async () => {
    const createPromise = firstValueFrom(
      service.createRecurringRule('b-1', {
        name: 'Weekly Ops',
        titlePattern: 'Ops {{date}}',
        priority: CardPriorities.High,
        targetColumnId: 'col-1',
        frequency: RecurrenceFrequencies.Weekly,
        intervalDays: 7,
      }),
    );
    const req = httpMock.expectOne('/api/boards/b-1/recurring-rules');
    expect(req.request.method).toBe('POST');
    req.flush({ id: 'r-1', name: 'Weekly Ops' });
    await expect(createPromise).resolves.toMatchObject({ id: 'r-1' });

    const runPromise = firstValueFrom(service.runRecurringRuleNow('b-1', 'r-1'));
    const runReq = httpMock.expectOne('/api/boards/b-1/recurring-rules/r-1/run-now');
    expect(runReq.request.method).toBe('POST');
    runReq.flush({ id: 'c-1', cardKey: 'OPS-1' });
    await expect(runPromise).resolves.toMatchObject({ id: 'c-1' });
    expect(mockNotificationService.refreshUnreadCountSafe).toHaveBeenCalledTimes(1);
  });

  it('manages automation rules and tests webhooks', async () => {
    const autoPromise = firstValueFrom(
      service.createAutomationRule('b-1', {
        name: 'Set Urgent',
        isEnabled: true,
        triggerType: AutomationTriggerTypes.CardCreated,
        actionType: AutomationActionTypes.SetPriority,
        actionPriority: CardPriorities.Urgent,
      }),
    );
    const autoReq = httpMock.expectOne('/api/boards/b-1/automations');
    expect(autoReq.request.method).toBe('POST');
    autoReq.flush({ id: 'a-1', name: 'Set Urgent' });
    await expect(autoPromise).resolves.toMatchObject({ id: 'a-1' });

    const whPromise = firstValueFrom(
      service.createWebhook('b-1', {
        name: 'Discord',
        url: 'https://hooks.example.com/1',
        format: WebhookFormats.Discord,
        isEnabled: true,
      }),
    );
    const whReq = httpMock.expectOne('/api/boards/b-1/webhooks');
    expect(whReq.request.method).toBe('POST');
    whReq.flush({ id: 'w-1', name: 'Discord', hasSecret: false });
    await expect(whPromise).resolves.toMatchObject({ id: 'w-1' });

    const testPromise = firstValueFrom(service.sendTestWebhook('b-1', 'w-1'));
    const testReq = httpMock.expectOne('/api/boards/b-1/webhooks/w-1/test');
    expect(testReq.request.method).toBe('POST');
    testReq.flush({ success: true, statusCode: 200, error: null });
    await expect(testPromise).resolves.toMatchObject({ success: true, statusCode: 200 });
  });
});
