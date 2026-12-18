export function toDateOnly(date: Date): string {
  const year = String(date.getFullYear());
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function fromDateOnly(value: string | null | undefined): Date | null {
  if (!value) {
    return null;
  }

  const [year, month, day] = value.split('-').map(Number);
  if (!year || !month || !day) {
    return null;
  }

  return new Date(year, month - 1, day);
}

export function formatDateOnly(value: string | null | undefined, fallback = 'Open-ended'): string {
  const date = fromDateOnly(value);
  if (!date) {
    return fallback;
  }

  return date.toLocaleDateString(undefined, {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });
}

export function fromIsoDateString(iso: string | null | undefined): Date | null {
  if (!iso) {
    return null;
  }
  return fromDateOnly(iso.slice(0, 10));
}

export function toMiddayUtcIso(date: Date | null | undefined): string | null {
  if (!date || Number.isNaN(date.getTime())) {
    return null;
  }
  return `${toDateOnly(date)}T12:00:00.000Z`;
}

const ISO_DATE_PREFIX_RE = /^(\d{4}-\d{2}-\d{2})(?:$|T)/;

function extractIsoDateOnly(iso: string | null | undefined): string | null {
  if (!iso) {
    return null;
  }
  const match = ISO_DATE_PREFIX_RE.exec(iso.trim());
  return match ? match[1] : null;
}

export function isIsoDateToday(
  iso: string | null | undefined,
  nowMs: number = Date.now(),
): boolean {
  const day = extractIsoDateOnly(iso);
  const today = toDateOnly(new Date(nowMs));
  if (day) {
    return day === today;
  }
  if (!iso) {
    return false;
  }
  const parsedMs = Date.parse(iso);
  return !Number.isNaN(parsedMs) && toDateOnly(new Date(parsedMs)) === today;
}

export function isIsoDateOverdue(
  iso: string | null | undefined,
  nowMs: number = Date.now(),
): boolean {
  const day = extractIsoDateOnly(iso);
  if (day) {
    return day < toDateOnly(new Date(nowMs));
  }
  if (!iso) {
    return false;
  }
  const parsedMs = Date.parse(iso);
  return !Number.isNaN(parsedMs) && parsedMs < nowMs;
}

export function isIsoDateDueSoon(
  iso: string | null | undefined,
  withinDays = 7,
  nowMs: number = Date.now(),
): boolean {
  const day = extractIsoDateOnly(iso);
  if (day) {
    const today = toDateOnly(new Date(nowMs));
    const endDate = new Date(nowMs);
    endDate.setDate(endDate.getDate() + withinDays);
    return day >= today && day <= toDateOnly(endDate);
  }
  if (!iso) {
    return false;
  }
  const parsedMs = Date.parse(iso);
  return (
    !Number.isNaN(parsedMs) && parsedMs >= nowMs && parsedMs <= nowMs + withinDays * 86_400_000
  );
}

export function toApiTime(value: Date): string {
  const hours = String(value.getHours()).padStart(2, '0');
  const minutes = String(value.getMinutes()).padStart(2, '0');
  return `${hours}:${minutes}:00`;
}

export function fromApiTime(value: string): Date {
  const [hours, minutes] = value.split(':').map(Number);
  const date = new Date();
  date.setHours(hours, minutes, 0, 0);
  return date;
}

export function formatApiTime(value: string): string {
  return fromApiTime(value).toLocaleTimeString(undefined, {
    hour: 'numeric',
    minute: '2-digit',
  });
}
