import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Observable, of } from 'rxjs';
import {
  DigestFrequencies,
  UserNotificationPreferenceDto,
} from '../../../core/models/notification.models';
import { NotificationService } from '../../../core/services/notification/notification.service';
import { NotificationPreferencesPanelComponent } from './notification-preferences-panel.component';

describe('NotificationPreferencesPanelComponent', () => {
  let fixture: ComponentFixture<NotificationPreferencesPanelComponent>;
  let component: NotificationPreferencesPanelComponent;
  const mockNotificationService = {
    getPreferences: vi.fn<() => Observable<UserNotificationPreferenceDto>>(() =>
      of({
        notifyOnMention: true,
        notifyOnAssignment: true,
        notifyOnComment: true,
        notifyOnDueSoon: true,
        notifyOnOverdue: true,
        notifyOnBoardShare: true,
        notifyOnAutomation: true,
        enableWebPush: true,
        enableEmailDigest: false,
        digestFrequency: DigestFrequencies.Daily,
        quietHoursStartUtc: null,
        quietHoursEndUtc: null,
      }),
    ),
    updatePreferences: vi.fn((req) => of(req)),
  };
  const mockSnackBar = { open: vi.fn() };

  beforeEach(async () => {
    mockNotificationService.getPreferences.mockClear();
    mockNotificationService.updatePreferences.mockClear();

    await TestBed.configureTestingModule({
      imports: [NotificationPreferencesPanelComponent],
      providers: [
        { provide: NotificationService, useValue: mockNotificationService },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(NotificationPreferencesPanelComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads and saves notification preferences', () => {
    expect(mockNotificationService.getPreferences).toHaveBeenCalledTimes(1);

    expect(fixture.nativeElement.querySelector('[data-testid="pref-due-toggle"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="pref-overdue-toggle"]')).toBeTruthy();

    component.form.controls.notifyOnMention.setValue(false);
    component.form.controls.notifyOnOverdue.setValue(false);
    component.form.controls.quietHoursStartUtc.setValue(22);
    component.form.controls.quietHoursEndUtc.setValue(6);
    component['save']();

    expect(mockNotificationService.updatePreferences).toHaveBeenCalledWith(
      expect.objectContaining({
        notifyOnMention: false,
        notifyOnDueSoon: true,
        notifyOnOverdue: false,
        quietHoursStartUtc: 22,
        quietHoursEndUtc: 6,
      }),
    );
  });

  it('loads and saves multiple daily due-today reminder times and time zone', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-due-today-toggle"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="pref-due-today-time"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-add-reminder-time-btn"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-timezone-select"]'),
    ).toBeTruthy();

    // Default/legacy load initializes a single 08:00 chip with no remove button
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-reminder-time-chip-08:00"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-remove-reminder-time-08:00"]'),
    ).toBeNull();

    // Duplicate draft time cannot be added
    const timeInput = fixture.nativeElement.querySelector(
      '[data-testid="pref-due-today-time"]',
    ) as HTMLInputElement;
    const addBtn = fixture.nativeElement.querySelector(
      '[data-testid="pref-add-reminder-time-btn"]',
    ) as HTMLButtonElement;

    timeInput.value = '08:00';
    timeInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(component['canAddDraftReminderTime']()).toBe(false);
    expect(addBtn.disabled).toBe(true);

    // Add 20:00 and 07:30 -> sorted chronologically
    timeInput.value = '20:00';
    timeInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    addBtn.click();
    fixture.detectChanges();

    timeInput.value = '07:30';
    timeInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    addBtn.click();
    fixture.detectChanges();

    expect(component['reminderTimes']()).toEqual(['07:30', '08:00', '20:00']);
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-remove-reminder-time-08:00"]'),
    ).toBeTruthy();

    component.form.patchValue({
      notifyOnDueToday: true,
      timeZoneId: 'America/Denver',
    });
    component['save']();

    expect(mockNotificationService.updatePreferences).toHaveBeenCalledWith(
      expect.objectContaining({
        notifyOnDueToday: true,
        dueTodayReminderTime: '07:30',
        dueTodayReminderTimes: ['07:30', '08:00', '20:00'],
        timeZoneId: 'America/Denver',
      }),
    );

    // Remove 08:00 -> leaves 07:30 and 20:00
    (
      fixture.nativeElement.querySelector(
        '[data-testid="pref-remove-reminder-time-08:00"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component['reminderTimes']()).toEqual(['07:30', '20:00']);

    // Removing down to 1 chip hides remove button and prevents emptying the list
    (
      fixture.nativeElement.querySelector(
        '[data-testid="pref-remove-reminder-time-07:30"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component['reminderTimes']()).toEqual(['20:00']);
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-remove-reminder-time-20:00"]'),
    ).toBeNull();
    component['removeReminderTime']('20:00');
    expect(component['reminderTimes']()).toEqual(['20:00']);
  });

  it('falls back notifyOnOverdue to notifyOnDueSoon when omitted in legacy response', () => {
    mockNotificationService.getPreferences.mockReturnValueOnce(
      of({
        notifyOnMention: true,
        notifyOnAssignment: true,
        notifyOnComment: true,
        notifyOnDueSoon: false,
        notifyOnBoardShare: true,
        notifyOnAutomation: true,
        enableWebPush: true,
        enableEmailDigest: false,
        digestFrequency: DigestFrequencies.Daily,
        quietHoursStartUtc: null,
        quietHoursEndUtc: null,
      }),
    );

    const legacyFixture = TestBed.createComponent(NotificationPreferencesPanelComponent);
    const legacyComponent = legacyFixture.componentInstance;
    legacyFixture.detectChanges();

    expect(legacyComponent.form.controls.notifyOnDueSoon.value).toBe(false);
    expect(legacyComponent.form.controls.notifyOnOverdue.value).toBe(false);
  });

  it('renders multiple chips immediately when loaded from dueTodayReminderTimes', () => {
    mockNotificationService.getPreferences.mockReturnValueOnce(
      of({
        notifyOnMention: true,
        notifyOnAssignment: true,
        notifyOnComment: true,
        notifyOnDueSoon: true,
        notifyOnOverdue: true,
        notifyOnBoardShare: true,
        notifyOnAutomation: true,
        enableWebPush: true,
        enableEmailDigest: false,
        digestFrequency: DigestFrequencies.Daily,
        quietHoursStartUtc: null,
        quietHoursEndUtc: null,
        notifyOnDueToday: true,
        dueTodayReminderTime: '08:00',
        dueTodayReminderTimes: ['08:00', '20:00'],
        timeZoneId: 'UTC',
      }),
    );

    const localFixture = TestBed.createComponent(NotificationPreferencesPanelComponent);
    const localComponent = localFixture.componentInstance;
    localFixture.detectChanges();

    expect(localComponent['reminderTimes']()).toEqual(['08:00', '20:00']);
    expect(
      localFixture.nativeElement.querySelector('[data-testid="pref-reminder-time-chip-08:00"]'),
    ).toBeTruthy();
    expect(
      localFixture.nativeElement.querySelector('[data-testid="pref-reminder-time-chip-20:00"]'),
    ).toBeTruthy();
  });
});
