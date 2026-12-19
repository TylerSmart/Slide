import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { DigestFrequencies } from '../../../core/models/notification.models';
import { NotificationService } from '../../../core/services/notification/notification.service';
import { NotificationPreferencesPanelComponent } from './notification-preferences-panel.component';

describe('NotificationPreferencesPanelComponent', () => {
  let fixture: ComponentFixture<NotificationPreferencesPanelComponent>;
  let component: NotificationPreferencesPanelComponent;
  const mockNotificationService = {
    getPreferences: vi.fn(() =>
      of({
        notifyOnMention: true,
        notifyOnAssignment: true,
        notifyOnComment: true,
        notifyOnDueSoon: true,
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

    component.form.controls.notifyOnMention.setValue(false);
    component.form.controls.quietHoursStartUtc.setValue(22);
    component.form.controls.quietHoursEndUtc.setValue(6);
    component['save']();

    expect(mockNotificationService.updatePreferences).toHaveBeenCalledWith(
      expect.objectContaining({
        notifyOnMention: false,
        quietHoursStartUtc: 22,
        quietHoursEndUtc: 6,
      }),
    );
  });

  it('loads and saves daily due-today reminder time and time zone', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-due-today-toggle"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="pref-due-today-time"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="pref-timezone-select"]'),
    ).toBeTruthy();

    component.form.patchValue({
      notifyOnDueToday: true,
      dueTodayReminderTime: '07:30',
      timeZoneId: 'America/Denver',
    });
    component['save']();

    expect(mockNotificationService.updatePreferences).toHaveBeenCalledWith(
      expect.objectContaining({
        notifyOnDueToday: true,
        dueTodayReminderTime: '07:30',
        timeZoneId: 'America/Denver',
      }),
    );
  });
});
