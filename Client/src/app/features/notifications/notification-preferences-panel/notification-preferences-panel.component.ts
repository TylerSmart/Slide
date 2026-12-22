import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { apiErrorMessage } from '../../../core/api/api-error';
import { formatApiTime } from '../../../core/api/iso-date';
import {
  DigestFrequencies,
  DigestFrequency,
  UserNotificationPreferenceDto,
} from '../../../core/models/notification.models';
import { NotificationService } from '../../../core/services/notification/notification.service';

const MAX_REMINDER_TIMES = 12;
const DEFAULT_REMINDER_TIME = '08:00';
const SUGGESTED_REMINDER_TIMES: readonly string[] = [
  '08:00',
  '20:00',
  '12:00',
  '17:00',
  '09:00',
  '18:00',
];
const HHMM_RE = /^([01]\d|2[0-3]):([0-5]\d)$/;

@Component({
  selector: 'app-notification-preferences-panel',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatTooltipModule,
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
  protected readonly maxReminderTimes = MAX_REMINDER_TIMES;
  protected readonly reminderTimes = signal<string[]>([DEFAULT_REMINDER_TIME]);
  protected readonly draftReminderTime = signal<string>('20:00');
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

  protected readonly canAddDraftReminderTime = computed(() => {
    const normalized = this.normalizeTimeValue(this.draftReminderTime());
    return (
      normalized !== null &&
      !this.reminderTimes().includes(normalized) &&
      this.reminderTimes().length < MAX_REMINDER_TIMES
    );
  });

  protected readonly draftAddHint = computed(() => {
    if (this.reminderTimes().length >= MAX_REMINDER_TIMES) {
      return `Maximum of ${MAX_REMINDER_TIMES} reminder times reached`;
    }
    const normalized = this.normalizeTimeValue(this.draftReminderTime());
    if (normalized !== null && this.reminderTimes().includes(normalized)) {
      return 'Already scheduled';
    }
    return '';
  });

  readonly form = this.fb.nonNullable.group({
    notifyOnMention: [true],
    notifyOnAssignment: [true],
    notifyOnComment: [true],
    notifyOnDueSoon: [true],
    notifyOnOverdue: [true],
    notifyOnDueToday: [true],
    dueTodayReminderTime: [DEFAULT_REMINDER_TIME],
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
          this.applyLoadedPreferences(prefs);
          this.loading.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load notification preferences.'));
          this.loading.set(false);
        },
      });
  }

  protected onDraftReminderTimeInput(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    this.draftReminderTime.set(input?.value ?? '');
  }

  protected addReminderTime(): void {
    const normalized = this.normalizeTimeValue(this.draftReminderTime());
    const current = this.reminderTimes();
    if (!normalized || current.includes(normalized) || current.length >= MAX_REMINDER_TIMES) {
      return;
    }

    const next = [...current, normalized].sort((a, b) => a.localeCompare(b));
    this.reminderTimes.set(next);
    this.form.controls.dueTodayReminderTime.setValue(next[0]);
    this.errorMessage.set(null);

    const nextSuggestion = SUGGESTED_REMINDER_TIMES.find((t) => !next.includes(t));
    if (nextSuggestion) {
      this.draftReminderTime.set(nextSuggestion);
    }
  }

  protected removeReminderTime(time: string): void {
    const current = this.reminderTimes();
    if (current.length <= 1) {
      return;
    }

    const next = current.filter((t) => t !== time);
    this.reminderTimes.set(next);
    this.form.controls.dueTodayReminderTime.setValue(next[0]);
    this.errorMessage.set(null);
  }

  protected formatReminderTimeLabel(time: string): string {
    return HHMM_RE.test(time) ? formatApiTime(time) : time;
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

    const times = this.reminderTimes().length > 0 ? this.reminderTimes() : [DEFAULT_REMINDER_TIME];

    this.saving.set(true);
    this.errorMessage.set(null);

    this.notificationService
      .updatePreferences({
        ...raw,
        dueTodayReminderTime: times[0],
        dueTodayReminderTimes: [...times],
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.applyLoadedPreferences(updated);
          this.saving.set(false);
          this.snackBar.open('Notification preferences saved.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to save notification preferences.'));
          this.saving.set(false);
        },
      });
  }

  private applyLoadedPreferences(prefs: UserNotificationPreferenceDto): void {
    const rawList =
      prefs.dueTodayReminderTimes && prefs.dueTodayReminderTimes.length > 0
        ? prefs.dueTodayReminderTimes
        : (prefs.dueTodayReminderTime ?? '').split(',');
    const uniqueSorted = Array.from(
      new Set(
        rawList.map((t) => this.normalizeTimeValue(t)).filter((t): t is string => t !== null),
      ),
    ).sort((a, b) => a.localeCompare(b));
    const times =
      uniqueSorted.length > 0 ? uniqueSorted.slice(0, MAX_REMINDER_TIMES) : [DEFAULT_REMINDER_TIME];

    this.reminderTimes.set(times);
    const nextSuggestion = SUGGESTED_REMINDER_TIMES.find((t) => !times.includes(t));
    if (nextSuggestion) {
      this.draftReminderTime.set(nextSuggestion);
    }

    const tz = prefs.timeZoneId || this.detectedTimeZone;
    this.ensureTimeZoneOption(tz);
    this.form.patchValue({
      ...prefs,
      notifyOnOverdue: prefs.notifyOnOverdue ?? prefs.notifyOnDueSoon ?? true,
      notifyOnDueToday: prefs.notifyOnDueToday ?? true,
      dueTodayReminderTime: times[0],
      timeZoneId: tz,
    });
  }

  private normalizeTimeValue(raw: string | null | undefined): string | null {
    if (!raw) {
      return null;
    }
    const trimmed = raw.trim();
    return HHMM_RE.test(trimmed) ? trimmed : null;
  }

  private ensureTimeZoneOption(tz: string): void {
    if (!this.timeZoneOptions().includes(tz)) {
      this.timeZoneOptions.update((list) => [tz, ...list]);
    }
  }
}
