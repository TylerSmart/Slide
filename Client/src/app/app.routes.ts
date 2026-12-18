import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';
import { AppShellComponent } from './features/shell/app-shell/app-shell.component';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent),
    canActivate: [guestGuard],
  },
  {
    path: 'share/:token',
    loadComponent: () =>
      import('./features/boards/public-board/public-board.component').then(
        (m) => m.PublicBoardComponent,
      ),
  },
  {
    path: 'oauth/authorize',
    loadComponent: () =>
      import('./features/oauth-consent/oauth-consent/oauth-consent.component').then(
        (m) => m.OAuthConsentComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'boards',
      },
      {
        path: 'dashboard',
        redirectTo: 'boards',
      },
      {
        path: 'boards',
        loadComponent: () =>
          import('./features/boards/boards-hub/boards-hub.component').then(
            (m) => m.BoardsHubComponent,
          ),
        data: { mode: 'work' },
      },
      {
        path: 'projects',
        loadComponent: () =>
          import('./features/boards/boards-hub/boards-hub.component').then(
            (m) => m.BoardsHubComponent,
          ),
        data: { mode: 'projects' },
      },
      {
        path: 'focus',
        loadComponent: () =>
          import('./features/focus/my-focus/my-focus.component').then((m) => m.MyFocusComponent),
      },
      {
        path: 'boards/:boardId',
        loadComponent: () =>
          import('./features/boards/board-workspace/board-workspace.component').then(
            (m) => m.BoardWorkspaceComponent,
          ),
        data: { fullWidth: true, fullBleed: true, reuseGroup: 'board-workspace' },
      },
      {
        path: 'boards/:boardId/cards/:cardKey',
        loadComponent: () =>
          import('./features/boards/board-workspace/board-workspace.component').then(
            (m) => m.BoardWorkspaceComponent,
          ),
        data: { fullWidth: true, fullBleed: true, reuseGroup: 'board-workspace' },
      },
    ],
  },
  {
    path: '**',
    redirectTo: 'boards',
  },
];
