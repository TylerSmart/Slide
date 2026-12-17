import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router } from '@angular/router';
import { catchError, of } from 'rxjs';
import type { UserNotificationDto } from '../../../core/models/notification.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { NotificationService } from '../../../core/services/notification/notification.service';

@Component({
  selector: 'app-notification-bell',
  imports: [
    DatePipe,
    MatButtonModule,
    MatDividerModule,
    MatIconModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
  ],
  templateUrl: './notification-bell.component.html',
  styleUrl: './notification-bell.component.scss',
})
export class NotificationBellComponent implements OnInit {
  private readonly notificationService = inject(NotificationService);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly unreadCount = this.notificationService.unreadCount;
  protected readonly loading = signal(false);
  protected readonly items = signal<readonly UserNotificationDto[]>([]);

  ngOnInit(): void {
    if (this.authService.isAuthenticated()) {
      this.notificationService.refreshUnreadCountSafe();
    }
  }

  protected loadFeed(): void {
    if (!this.authService.isAuthenticated()) {
      return;
    }

    this.loading.set(true);
    this.notificationService
      .getFeed(false, 25)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        catchError(() => of(null)),
      )
      .subscribe((feed) => {
        if (feed) {
          this.items.set(feed.items);
        }
        this.loading.set(false);
      });
  }

  protected markAllRead(): void {
    this.notificationService
      .markAllRead()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.items.update((list) => list.map((item) => ({ ...item, isRead: true })));
        },
      });
  }

  protected openNotification(item: UserNotificationDto): void {
    if (!item.isRead) {
      this.notificationService
        .markRead(item.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.items.update((list) =>
              list.map((entry) => (entry.id === item.id ? { ...entry, isRead: true } : entry)),
            );
          },
        });
    }

    if (item.actionUrl) {
      void this.router.navigateByUrl(item.actionUrl);
    }
  }
}
