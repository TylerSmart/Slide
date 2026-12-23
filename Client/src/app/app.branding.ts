/**
 * Project-specific branding constants.
 *
 * When initializing a new project from this template (or maintaining a downstream fork),
 * keep all frontend brand names, icons, and localStorage prefixes in this file so shared
 * components and services merge cleanly without conflicts.
 */
export const APP_NAME = 'Slide';
export const APP_STORAGE_PREFIX = 'slide';
export const APP_BRAND_ICON = 'view_kanban';
export const APP_BRAND_MARK_SRC: string | null = 'branding/mark-current-color.svg';
export const APP_BRAND_MARK_LIGHT_SRC: string | null = 'branding/mark-mono-black.svg';
export const APP_LOGIN_SUBTITLE = 'Sign in to manage your Kanban boards and workflow';
export const APP_REGISTER_SUBTITLE = 'Create an account to get started with Slide';
export const APP_PWA_SUBTITLE = 'Add to your Home Screen for quick, full-screen access';
export const APP_PUSH_DESCRIPTION =
  'Receive real-time push notifications on this device for card updates, mentions, and due dates.';
export const APP_PWA_SUPPRESS_UPDATE_URL_SEGMENTS: readonly string[] = [];

export const APP_PREVIEW_HEADING = 'Slide Workspace';
export const APP_PREVIEW_CHIP = 'In Progress';
export const APP_PREVIEW_BODY =
  'Preview how your Material 3 palette and typography look across boards, cards, and columns.';
export const APP_PREVIEW_PRIMARY_ICON = 'add';
export const APP_PREVIEW_PRIMARY_LABEL = 'New Card';
export const APP_PREVIEW_SECONDARY_ICON = 'view_kanban';
export const APP_PREVIEW_SECONDARY_LABEL = 'Move Card';

export const APP_FONT_SAMPLES: Readonly<
  Record<'roboto' | 'roboto-mono' | 'caveat' | 'share-tech' | 'pacifico', string>
> = {
  roboto: 'Move sprint blocker card to Review and tag QA',
  'roboto-mono': 'column: in-progress · wip: 3/5 · #SLD-42',
  caveat: 'Retrospective ideas & quick column notes',
  'share-tech': 'BOARD-01 // WIP 4/6 // 0 BLOCKED',
  pacifico: 'Welcome to Slide Boards',
};

export const APP_MCP_DESCRIPTION =
  'Personal access tokens allow external tools and AI agents (such as Antigravity, Claude Desktop, or Open WebUI) to securely connect to Slide via the Model Context Protocol (MCP).';
export const APP_MCP_PLACEHOLDER = 'e.g. Antigravity Agent';
export const APP_MCP_CAPABILITIES: readonly { readonly icon: string; readonly label: string }[] = [
  { icon: 'view_kanban', label: 'Boards, Cards & Search' },
  { icon: 'insights', label: 'Analytics & Focus' },
  { icon: 'auto_awesome', label: 'Prompts & Resources' },
  { icon: 'bolt', label: 'Real-Time Sync & Rules' },
];

export interface AppLegalScope {
  readonly scope: string;
  readonly purpose: string;
}

export interface AppLegalConfig {
  readonly appSummary: string;
  readonly features: readonly string[];
  readonly dataCollected: readonly string[];
  readonly googleApiScopes?: readonly AppLegalScope[];
  readonly thirdPartyServices: readonly string[];
  readonly repositoryUrl: string;
  readonly lastUpdated: string;
}

export const APP_LEGAL: AppLegalConfig = {
  appSummary:
    'Self-hosted Kanban project and workflow platform featuring real-time boards, cards, WIP limits, Focus workspaces, automation rules, and Model Context Protocol (MCP) integration.',
  features: [
    'Organize work across Kanban boards, customizable columns, card hierarchies, and WIP limits',
    'Track personal priorities in My Focus, share read-only public boards, and view workflow analytics',
    'Automate board updates with real-time synchronization, workflow rules, and Web Push alerts',
    'Connect AI assistants and CLI workflows using scoped OAuth / personal access tokens via MCP',
  ],
  dataCollected: [
    'Account profile information (username, email address, and external sign-in provider identifier)',
    'Boards, columns, cards, comments, automation rules, public share tokens, and theme preferences',
    'Optional Web Push subscription endpoints and personal access / OAuth client tokens created in account settings',
  ],
  thirdPartyServices: [
    'Optional OIDC/OAuth identity providers configured by your instance administrator (such as Google or Microsoft)',
    'Google Fonts stylesheets loaded by the web client unless customized or disabled by your deployment',
  ],
  repositoryUrl: 'https://github.com/TylerSmart/Slide',
  lastUpdated: 'December 23, 2026',
};
