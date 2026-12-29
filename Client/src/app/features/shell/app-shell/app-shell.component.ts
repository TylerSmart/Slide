import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatRippleModule } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  ActivatedRouteSnapshot,
  ActivationEnd,
  NavigationEnd,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { EMPTY, catchError, filter, fromEvent, map, of, startWith } from 'rxjs';
import { APP_BRAND_ICON, APP_BRAND_MARK_SRC, APP_NAME } from '../../../app.branding';
import { AccountService } from '../../../core/services/account/account.service';
import { AuthService } from '../../../core/services/auth/auth.service';
import { PwaService } from '../../../core/services/pwa/pwa.service';
import { ThemeMode, ThemeService } from '../../../core/services/theme/theme.service';
import {
  TimeTrackingService,
  formatDurationSeconds,
} from '../../../core/services/time-tracking/time-tracking.service';
import { getAvatarColors, getAvatarInitials } from '../../../core/utils/avatar';
import { NotificationBellComponent } from '../../notifications/notification-bell/notification-bell.component';

const THEME_ICONS: Record<ThemeMode, string> = {
  light: 'light_mode',
  dark: 'dark_mode',
  system: 'brightness_auto',
};

const THEME_LABELS: Record<ThemeMode, string> = {
  light: 'Light',
  dark: 'Dark',
  system: 'System',
};

function hasRouteDataFlag(route: ActivatedRouteSnapshot, key: string): boolean {
  let current: ActivatedRouteSnapshot | null = route;
  while (current) {
    if (current.data[key] === true) {
      return true;
    }
    current = current.firstChild;
  }
  return false;
}

@Component({
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    MatRippleModule,
    MatIconModule,
    MatMenuModule,
    MatToolbarModule,
    MatTooltipModule,
    MatDividerModule,
    NotificationBellComponent,
  ],
  selector: 'app-shell',
  templateUrl: './app-shell.component.html',
  styleUrl: './app-shell.component.scss',
})
export class AppShellComponent {
  protected readonly appName = APP_NAME;
  protected readonly brandIcon = APP_BRAND_ICON;
  protected readonly brandMarkSrc = APP_BRAND_MARK_SRC;
  protected readonly avatarInitials = getAvatarInitials;
  protected readonly avatarColors = getAvatarColors;
  protected readonly accountService = inject(AccountService);
  protected readonly authService = inject(AuthService);
  protected readonly themeService = inject(ThemeService);
  protected readonly pwaService = inject(PwaService);
  protected readonly timeTrackingService = inject(TimeTrackingService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly isRemountingOutlet = signal<boolean>(false);
  protected readonly activeTimer = this.timeTrackingService.activeTimer;
  protected readonly timerStopping = signal(false);
  private readonly timerTickMs = signal(Date.now());
  private remountTimerId: ReturnType<typeof setTimeout> | null = null;

  protected readonly activeTimerElapsed = computed(() => {
    const timer = this.activeTimer();
    if (!timer) {
      return '';
    }
    const elapsedSec = Math.max(
      0,
      Math.floor((this.timerTickMs() - new Date(timer.startedAt).getTime()) / 1000),
    );
    return formatDurationSeconds(elapsedSec);
  });

  constructor() {
    if (this.authService.isAuthenticated()) {
      (this.timeTrackingService.refreshActiveTimer?.() ?? EMPTY)
        .pipe(
          catchError(() => of(null)),
          takeUntilDestroyed(this.destroyRef),
        )
        .subscribe();
    }

    effect((onCleanup) => {
      if (!this.activeTimer()) {
        return;
      }
      this.timerTickMs.set(Date.now());
      const id = setInterval(() => {
        this.timerTickMs.set(Date.now());
      }, 1000);
      onCleanup(() => clearInterval(id));
    });

    this.authService.backendRecovered$
      ?.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((bootedWhileOffline) => {
        if (this.authService.isAuthenticated()) {
          (this.timeTrackingService.refreshActiveTimer?.() ?? EMPTY)
            .pipe(
              catchError(() => of(null)),
              takeUntilDestroyed(this.destroyRef),
            )
            .subscribe();
        }
        if (bootedWhileOffline && this.dialog.openDialogs.length === 0) {
          this.remountActiveView();
        }
      });

    if (typeof window !== 'undefined') {
      fromEvent<KeyboardEvent>(window, 'keydown')
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((event) => {
          if (event.defaultPrevented) {
            return;
          }
          if (
            (event.ctrlKey || event.metaKey) &&
            !event.altKey &&
            event.key.toLowerCase() === 'k'
          ) {
            event.preventDefault();
            this.openCommandPalette();
          }
        });
    }

    this.destroyRef.onDestroy(() => {
      if (this.remountTimerId !== null) {
        clearTimeout(this.remountTimerId);
        this.remountTimerId = null;
      }
    });
  }

  /** Routes opt out of the centered max-width layout with `data: { fullWidth: true }`. */
  protected readonly isFullWidthRoute = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof ActivationEnd || event instanceof NavigationEnd),
      startWith(null),
      map(() => hasRouteDataFlag(this.router.routerState.snapshot.root, 'fullWidth')),
    ),
    { initialValue: false },
  );

  /** Workspace routes opt into edge-to-edge full-bleed canvas with `data: { fullBleed: true }`. */
  protected readonly isFullBleedRoute = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof ActivationEnd || event instanceof NavigationEnd),
      startWith(null),
      map(() => hasRouteDataFlag(this.router.routerState.snapshot.root, 'fullBleed')),
    ),
    { initialValue: false },
  );

  protected readonly themeIcon = computed(() => THEME_ICONS[this.themeService.mode()]);
  protected readonly themeLabel = computed(() => THEME_LABELS[this.themeService.mode()]);

  private commandPaletteRef: ReturnType<MatDialog['open']> | null = null;
  private commandPaletteLoading = false;

  protected openCommandPalette(): void {
    if (this.commandPaletteRef) {
      this.commandPaletteRef.close();
      return;
    }
    if (this.commandPaletteLoading) {
      return;
    }

    this.commandPaletteLoading = true;
    void import('../../command-palette/command-palette-dialog/command-palette-dialog.component')
      .then(({ CommandPaletteDialogComponent }) => {
        const ref = this.dialog.open(CommandPaletteDialogComponent, {
          width: '620px',
          maxWidth: '95vw',
          position: { top: 'min(8vh, 64px)' },
          panelClass: ['search-dialog-panel', 'command-palette-panel'],
          autoFocus: false,
        });
        this.commandPaletteRef = ref;
        ref?.afterClosed?.().subscribe(() => {
          if (this.commandPaletteRef === ref) {
            this.commandPaletteRef = null;
          }
        });
      })
      .finally(() => {
        this.commandPaletteLoading = false;
      });
  }

  onLogout(): void {
    this.authService.logout();
  }

  protected stopGlobalActiveTimer(): void {
    const timer = this.activeTimer();
    if (!timer || this.timerStopping()) {
      return;
    }
    this.timerStopping.set(true);
    this.timeTrackingService
      .stopTimer(timer.boardId, timer.cardId, timer.entryId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.timerStopping.set(false),
        error: () => this.timerStopping.set(false),
      });
  }

  private remountActiveView(): void {
    if (this.remountTimerId !== null) {
      clearTimeout(this.remountTimerId);
    }
    this.isRemountingOutlet.set(true);
    this.remountTimerId = setTimeout(() => {
      this.remountTimerId = null;
      this.isRemountingOutlet.set(false);
    }, 0);
  }
}
