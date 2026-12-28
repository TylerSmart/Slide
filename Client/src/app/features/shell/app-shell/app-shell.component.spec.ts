import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';
import { APP_BRAND_ICON, APP_BRAND_MARK_SRC, APP_NAME } from '../../../app.branding';
import { AccountService } from '../../../core/services/account/account.service';
import { AuthService } from '../../../core/services/auth/auth.service';
import { PwaService } from '../../../core/services/pwa/pwa.service';
import { NotificationService } from '../../../core/services/notification/notification.service';
import { ThemeService } from '../../../core/services/theme/theme.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import { ActiveTimerDto } from '../../../core/models/card.models';
import { AppShellComponent } from './app-shell.component';

describe('AppShellComponent', () => {
  let component: AppShellComponent;
  let fixture: ComponentFixture<AppShellComponent>;
  let mockDialog: { open: ReturnType<typeof vi.fn>; openDialogs: unknown[] };

  const mockIsBackendUnreachable = signal<boolean>(false);
  const mockIsRetryingConnection = signal<boolean>(false);
  const mockBackendRecovered$ = new Subject<boolean>();
  const mockAuthService = {
    isAuthenticated: () => true,
    currentUser: () => ({ id: '1', username: 'alice', email: 'alice@example.com' }),
    isBackendUnreachable: mockIsBackendUnreachable.asReadonly(),
    isRetryingConnection: mockIsRetryingConnection.asReadonly(),
    backendRecovered$: mockBackendRecovered$,
    retryConnectionNow: vi.fn(),
    logout: vi.fn(),
  };

  const mockAccountService = {
    openAccountSettingsDialog: vi.fn(),
  };

  const mockThemeService = {
    mode: () => 'light',
    setMode: vi.fn(),
    openThemeSettingsDialog: vi.fn(),
  };

  const mockCanShowInstallOption = signal<boolean>(false);
  const mockUpdateAvailable = signal<boolean>(false);
  const mockIsApplyingUpdate = signal<boolean>(false);
  const mockCanCheckForUpdate = signal<boolean>(false);
  const mockIsCheckingForUpdate = signal<boolean>(false);
  const mockPwaService = {
    canShowInstallOption: mockCanShowInstallOption.asReadonly(),
    updateAvailable: mockUpdateAvailable.asReadonly(),
    isApplyingUpdate: mockIsApplyingUpdate.asReadonly(),
    canCheckForUpdate: mockCanCheckForUpdate.asReadonly(),
    isCheckingForUpdate: mockIsCheckingForUpdate.asReadonly(),
    promptInstall: vi.fn(),
    applyUpdate: vi.fn(),
    checkForUpdateManually: vi.fn(),
  };

  const mockActiveTimer = signal<ActiveTimerDto | null>(null);
  const mockTimeTrackingService = {
    activeTimer: mockActiveTimer.asReadonly(),
    refreshActiveTimer: vi.fn().mockReturnValue(of(null)),
    stopTimer: vi.fn().mockReturnValue(of({})),
  };

  beforeEach(async () => {
    mockActiveTimer.set(null);
    mockTimeTrackingService.refreshActiveTimer.mockClear();
    mockTimeTrackingService.stopTimer.mockClear();
    mockIsBackendUnreachable.set(false);
    mockIsRetryingConnection.set(false);
    mockCanShowInstallOption.set(false);
    mockUpdateAvailable.set(false);
    mockIsApplyingUpdate.set(false);
    mockCanCheckForUpdate.set(false);
    mockIsCheckingForUpdate.set(false);
    mockAuthService.retryConnectionNow.mockClear();
    mockPwaService.promptInstall.mockClear();
    mockPwaService.applyUpdate.mockClear();
    mockPwaService.checkForUpdateManually.mockClear();
    mockDialog = {
      open: vi.fn(),
      openDialogs: [],
    };

    await TestBed.configureTestingModule({
      imports: [AppShellComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: mockAuthService },
        { provide: AccountService, useValue: mockAccountService },
        { provide: ThemeService, useValue: mockThemeService },
        { provide: PwaService, useValue: mockPwaService },
        { provide: TimeTrackingService, useValue: mockTimeTrackingService },
        {
          provide: NotificationService,
          useValue: {
            unreadCount: signal(0).asReadonly(),
            refreshUnreadCountSafe: vi.fn(),
            getFeed: vi.fn(),
            markRead: vi.fn(),
            markAllRead: vi.fn(),
          },
        },
        { provide: MatDialog, useValue: mockDialog },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AppShellComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders branding and navigation links', () => {
    expect(component).toBeTruthy();

    const text = fixture.nativeElement.textContent;
    expect(text).toContain(APP_NAME);
    expect(text).toContain('Your Work');
    expect(text).toContain('Projects');
    expect(text).toContain('Focus');
    expect(
      fixture.nativeElement.querySelector('[data-testid="command-palette-trigger"]'),
    ).toBeTruthy();

    if (APP_BRAND_MARK_SRC) {
      const brandImg = fixture.nativeElement.querySelector(
        '.brand-badge img.brand-icon',
      ) as HTMLImageElement | null;
      expect(brandImg?.getAttribute('src')).toBe(APP_BRAND_MARK_SRC);
    } else {
      const brandIcon = fixture.nativeElement.querySelector('.brand-badge mat-icon');
      expect(brandIcon?.textContent?.trim()).toBe(APP_BRAND_ICON);
    }
  });

  it('calls authService.logout on onLogout', () => {
    component.onLogout();
    expect(mockAuthService.logout).toHaveBeenCalled();
  });

  it('shows reconnection banner when backend is unreachable and retries on button click', () => {
    expect(fixture.nativeElement.querySelector('[data-testid="connection-banner"]')).toBeNull();

    mockIsBackendUnreachable.set(true);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector('[data-testid="connection-banner"]');
    expect(banner).toBeTruthy();
    expect(banner.textContent).toContain("you're still signed in");

    const retryBtn = banner.querySelector('button') as HTMLButtonElement;
    retryBtn.click();
    expect(mockAuthService.retryConnectionNow).toHaveBeenCalledTimes(1);
  });

  it('renders account menu trigger as a mat-icon-button matching the theme switcher', () => {
    const accountBtn = fixture.nativeElement.querySelector(
      'button.user-profile-btn',
    ) as HTMLButtonElement | null;
    expect(accountBtn).toBeTruthy();
    expect(accountBtn?.hasAttribute('mat-icon-button')).toBe(true);
    expect(accountBtn?.querySelector('mat-icon')?.textContent?.trim()).toBe('account_circle');
    expect(accountBtn?.querySelector('.user-name')?.textContent?.trim()).toBe('alice');
  });

  it('shows Install and Update actions in user menu when PWA service exposes them', () => {
    mockCanShowInstallOption.set(true);
    mockUpdateAvailable.set(true);
    fixture.detectChanges();

    const userMenuBtn = fixture.nativeElement.querySelector(
      'button.user-profile-btn',
    ) as HTMLButtonElement;
    userMenuBtn.click();
    fixture.detectChanges();

    const installBtn = document.querySelector(
      '[data-testid="pwa-install-menu-item"]',
    ) as HTMLButtonElement | null;
    const updateBtn = document.querySelector(
      '[data-testid="pwa-update-menu-item"]',
    ) as HTMLButtonElement | null;

    expect(installBtn?.textContent).toContain(`Install ${APP_NAME}`);
    expect(updateBtn?.textContent).toContain('Update App');

    installBtn?.click();
    expect(mockPwaService.promptInstall).toHaveBeenCalledTimes(1);

    userMenuBtn.click();
    fixture.detectChanges();
    const updateBtnAgain = document.querySelector(
      '[data-testid="pwa-update-menu-item"]',
    ) as HTMLButtonElement | null;
    updateBtnAgain?.click();
    expect(mockPwaService.applyUpdate).toHaveBeenCalledTimes(1);
  });

  it('shows Check for Updates in user menu when installed without an update and swaps to Update App when ready', () => {
    mockCanCheckForUpdate.set(true);
    mockUpdateAvailable.set(false);
    fixture.detectChanges();

    const userMenuBtn = fixture.nativeElement.querySelector(
      'button.user-profile-btn',
    ) as HTMLButtonElement;
    userMenuBtn.click();
    fixture.detectChanges();

    const checkBtn = document.querySelector(
      '[data-testid="pwa-check-update-menu-item"]',
    ) as HTMLButtonElement | null;
    expect(checkBtn).toBeTruthy();
    expect(checkBtn?.disabled).toBe(false);
    expect(checkBtn?.textContent).toContain('Check for Updates');
    expect(document.querySelector('[data-testid="pwa-update-menu-item"]')).toBeNull();

    checkBtn?.click();
    expect(mockPwaService.checkForUpdateManually).toHaveBeenCalledTimes(1);

    mockIsCheckingForUpdate.set(true);
    fixture.detectChanges();
    userMenuBtn.click();
    fixture.detectChanges();

    const checkingBtn = document.querySelector(
      '[data-testid="pwa-check-update-menu-item"]',
    ) as HTMLButtonElement | null;
    expect(checkingBtn?.disabled).toBe(true);
    expect(checkingBtn?.textContent).toContain('Checking for Updates...');

    (document.querySelector('.cdk-overlay-backdrop') as HTMLElement | null)?.click();
    fixture.detectChanges();

    mockUpdateAvailable.set(true);
    fixture.detectChanges();
    userMenuBtn.click();
    fixture.detectChanges();

    expect(document.querySelector('[data-testid="pwa-check-update-menu-item"]')).toBeNull();
    expect(document.querySelector('[data-testid="pwa-update-menu-item"]')).toBeTruthy();
  });

  it('toggles the Spotlight command palette on repeat open calls and renders mobile bottom tabs', async () => {
    const mockClose = vi.fn();
    const afterClosed$ = new Subject<void>();
    mockDialog.open.mockImplementation(() => {
      const paletteStub = Object.create(
        (component as unknown as { openCommandPalette: () => void }).constructor,
      );
      void paletteStub;
      return { close: mockClose, afterClosed: () => afterClosed$.asObservable() };
    });

    (component as unknown as { openCommandPalette: () => void }).openCommandPalette();
    await vi.waitFor(
      () => {
        expect(mockDialog.open).toHaveBeenCalledTimes(1);
      },
      { timeout: 5000 },
    );

    const openConfig = mockDialog.open.mock.calls[0]?.[1];
    expect(openConfig?.width).toBe('620px');
    expect(openConfig?.autoFocus).toBe(false);
    expect(openConfig?.panelClass).toEqual(['search-dialog-panel', 'command-palette-panel']);

    (component as unknown as { openCommandPalette: () => void }).openCommandPalette();
    expect(mockDialog.open).toHaveBeenCalledTimes(1);
    expect(mockClose).toHaveBeenCalledTimes(1);

    afterClosed$.next();
    afterClosed$.complete();

    const tabs = fixture.nativeElement.querySelectorAll('[data-testid="mobile-bottom-nav"] a');
    expect(tabs.length).toBe(3);
  });

  it('displays a global active timer pill and stops the timer on click', () => {
    expect(mockTimeTrackingService.refreshActiveTimer).toHaveBeenCalledTimes(1);
    expect(
      fixture.nativeElement.querySelector('[data-testid="global-active-timer-pill"]'),
    ).toBeNull();

    mockActiveTimer.set({
      entryId: 'e-1',
      boardId: 'b-1',
      boardTitle: 'Core',
      cardId: 'c-1',
      cardKey: 'CORE-9',
      cardTitle: 'Fix latency',
      startedAt: new Date(Date.now() - 65000).toISOString(),
      note: null,
    });
    fixture.detectChanges();

    const pill = fixture.nativeElement.querySelector('[data-testid="global-active-timer-pill"]');
    expect(pill).toBeTruthy();
    expect(pill.textContent).toContain('CORE-9');

    mockTimeTrackingService.stopTimer.mockImplementation(() => {
      mockActiveTimer.set(null);
      return of({});
    });

    (
      fixture.nativeElement.querySelector(
        '[data-testid="global-active-timer-stop-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(mockTimeTrackingService.stopTimer).toHaveBeenCalledWith('b-1', 'c-1', 'e-1');
    expect(
      fixture.nativeElement.querySelector('[data-testid="global-active-timer-pill"]'),
    ).toBeNull();
  });
});
