export const COMMON_TIME_ZONES: readonly string[] = [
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
];

export function detectBrowserTimeZone(): string {
  try {
    const resolved =
      typeof Intl !== 'undefined' ? Intl.DateTimeFormat().resolvedOptions().timeZone : '';
    return resolved && resolved.trim() ? resolved.trim() : 'UTC';
  } catch {
    return 'UTC';
  }
}

export function buildTimeZoneOptions(...extraTimeZones: (string | null | undefined)[]): string[] {
  const ordered = new Set<string>();
  const detected = detectBrowserTimeZone();
  if (detected) {
    ordered.add(detected);
  }
  for (const tz of extraTimeZones) {
    if (tz && tz.trim()) {
      ordered.add(tz.trim());
    }
  }
  for (const tz of COMMON_TIME_ZONES) {
    ordered.add(tz);
  }
  return Array.from(ordered);
}
