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
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { apiErrorMessage } from '../../../core/api/api-error';
import type { CalendarFeedTokenDto } from '../../../core/models/calendar-feed.models';
import { CalendarFeedService } from '../../../core/services/calendar-feed/calendar-feed.service';

@Component({
  selector: 'app-calendar-feed-panel',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './calendar-feed-panel.component.html',
  styleUrl: './calendar-feed-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CalendarFeedPanelComponent implements OnInit {
  private readonly calendarFeedService = inject(CalendarFeedService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly status = signal<CalendarFeedTokenDto | null>(null);

  protected readonly fullFeedUrl = computed(() => {
    const path = this.status()?.feedPath;
    if (!path) {
      return '';
    }
    const origin = typeof window !== 'undefined' ? window.location.origin : '';
    return `${origin}${path}`;
  });

  ngOnInit(): void {
    this.calendarFeedService
      .getFeedStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (dto) => {
          this.status.set(dto);
          this.loading.set(false);
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to load iCalendar feed status.'));
          this.loading.set(false);
        },
      });
  }

  protected generateOrRotate(): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);

    this.calendarFeedService
      .generateOrRotateToken()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (dto) => {
          this.status.set(dto);
          this.busy.set(false);
          this.snackBar.open('iCalendar subscription URL updated.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to generate calendar feed token.'));
          this.busy.set(false);
        },
      });
  }

  protected revoke(): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);

    this.calendarFeedService
      .revokeToken()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.status.set({
            hasToken: false,
            isActive: false,
            token: null,
            feedPath: null,
            updatedAt: null,
          });
          this.busy.set(false);
          this.snackBar.open('iCalendar subscription feed revoked.', 'Close', { duration: 2500 });
        },
        error: (err) => {
          this.errorMessage.set(apiErrorMessage(err, 'Unable to revoke calendar feed token.'));
          this.busy.set(false);
        },
      });
  }

  protected async copyFeedUrl(): Promise<void> {
    const url = this.fullFeedUrl();
    if (!url) {
      return;
    }

    try {
      await navigator.clipboard?.writeText(url);
      this.snackBar.open('Copied .ics URL to clipboard.', 'Close', { duration: 2000 });
    } catch {
      this.snackBar.open('Copy failed; please copy the URL manually.', 'Close', {
        duration: 2500,
      });
    }
  }
}
