export interface AvatarColors {
  readonly bg: string;
  readonly fg: string;
}

const AVATAR_PALETTE: readonly AvatarColors[] = [
  { bg: '#1d4ed8', fg: '#ffffff' },
  { bg: '#0f766e', fg: '#ffffff' },
  { bg: '#7c3aed', fg: '#ffffff' },
  { bg: '#b45309', fg: '#ffffff' },
  { bg: '#be123c', fg: '#ffffff' },
  { bg: '#0369a1', fg: '#ffffff' },
  { bg: '#4338ca', fg: '#ffffff' },
  { bg: '#15803d', fg: '#ffffff' },
  { bg: '#9a3412', fg: '#ffffff' },
  { bg: '#6d28d9', fg: '#ffffff' },
  { bg: '#047857', fg: '#ffffff' },
  { bg: '#a21caf', fg: '#ffffff' },
];

/** Extracts 1–2 uppercase initials cleanly from a username or display name. */
export function getAvatarInitials(name: string | null | undefined): string {
  const trimmed = (name ?? '').trim();
  if (!trimmed) {
    return '?';
  }
  const parts = trimmed.split(/[\s._-]+/).filter((p) => p.length > 0);
  if (parts.length >= 2) {
    return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
  }
  if (parts.length === 1 && parts[0].length >= 2) {
    return parts[0].slice(0, 2).toUpperCase();
  }
  return trimmed.charAt(0).toUpperCase();
}

/** Deterministically maps a username/display name to an accessible high-contrast avatar badge palette. */
export function getAvatarColors(name: string | null | undefined): AvatarColors {
  const normalized = (name ?? '').trim().toLowerCase();
  if (!normalized) {
    return AVATAR_PALETTE[0];
  }
  let hash = 2166136261;
  for (const ch of normalized) {
    hash ^= ch.charCodeAt(0);
    hash = Math.imul(hash, 16777619);
  }
  const index = (hash >>> 0) % AVATAR_PALETTE.length;
  return AVATAR_PALETTE[index];
}
