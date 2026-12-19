import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { apiErrorMessage } from '../../../core/api/api-error';
import { DigestFrequencies, DigestFrequency } from '../../../core/models/notification.models';
import { NotificationService } from '../../../core/services/notification/notification.service';

@Component({
  selector: 'app-notification-preferences-panel',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSlideToggleModule,
  ],
  templateUrl: './notification-preferences-panel.component.html',
  styleUrl: './notification-preferences-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationPreferencesPanelComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly notificationService = inject(NotificationService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly digestFrequencies = DigestFrequencies;
  protected readonly utcHours = Array.from({ length: 24 }, (_, idx) => idx);
  private readonly detectedTimeZone =
    typeof Intl !== 'undefined' && Intl.DateTimeFormat().resolvedOptions().timeZone
      ? Intl.DateTimeFormat().resolvedOptions().timeZone
      : 'UTC';
  protected readonly timeZoneOptions = signal<string[]>(
    Array.from(
      new Set([
        this.detectedTimeZone,
        'UTC',
        'America/New_York',
        'America/Chicago',
        'America/Denver',
        'America/Los_Angeles',
        'America/Phoenix',
        'Europe/London',
        'Europe/Berlin',
        'Asia/Tokyo',
        'Australia/Sydney',
      ]),
    ),
  );

  readonly form = this.fb.nonNullable.group({
    notifyOnMention: [true],
    notifyOnAssignment: [true],
    notifyOnComment: [true],
    notifyOnDueSoon: [true],
    notifyOnDueToday: [true],
    dueTodayReminderTime: ['08:00'],
    timeZoneId: [this.detectedTimeZone as string | null],
    notifyOnBoardShare: [true],
    notifyOnAutomation: [true],
    enableWebPush: [true],
    enableEmailDigest: [false],
    digestFrequency: [DigestFrequencies.Daily as DigestFrequency],
    quietHoursStartUtc: [null as number | null],
    quietHoursEndUtc: [null as number | null],
  });

  ngOnInit(): void {
    this.notificationService
      .getPreferences()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (prefs) => {
          const tz = prefs.timeZoneId || this.detectedTimeZone;
          this.ensureTimeZoneOption(tz);
          this.form.patchValue({
            ...prefs,
            notifyOnDueToday: prefs.notifyOnDueToday ?? true,
            dueTodayReminderTime: prefs.dueTodayReminderTime || '08:00',
            timeZoneId: tz,
          });
          this.loading.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load notification preferences.'));
          this.loading.set(false);
        },
      });
  }

  protected save(): void {
    if (this.saving()) {
      return;
    }

    const raw = this.form.getRawValue();
    if ((raw.quietHoursStartUtc === null) !== (raw.quietHoursEndUtc === null)) {
      this.errorMessage.set('Select both Quiet Hours start and end UTC hours, or set both to Off.');
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    this.notificationService
      .updatePreferences(raw)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          const tz = updated.timeZoneId || this.detectedTimeZone;
          this.ensureTimeZoneOption(tz);
          this.form.patchValue({
            ...updated,
            notifyOnDueToday: updated.notifyOnDueToday ?? true,
            dueTodayReminderTime: updated.dueTodayReminderTime || '08:00',
            timeZoneId: tz,
          });
          this.saving.set(false);
          this.snackBar.open('Notification preferences saved.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to save notification preferences.'));
          this.saving.set(false);
        },
      });
  }

  private ensureTimeZoneOption(tz: string): void {
    if (!this.timeZoneOptions().includes(tz)) {
      this.timeZoneOptions.update((list) => [tz, ...list]);
    }
  }
}
