/**
 * Deterministic ASCII/ordinal comparison matching `FractionalIndex` (`0-9 < A-Z < a-z`)
 * and C# `StringComparer.Ordinal`, avoiding locale/case folding in `localeCompare`.
 */
export function compareOrdinal(a: string, b: string): number {
  if (a === b) {
    return 0;
  }
  return a < b ? -1 : 1;
}
