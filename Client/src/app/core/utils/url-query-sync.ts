import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { parseEnumParam, parseIsoDateParam } from './query-param-state';

/**
 * Extracts non-empty string values from an Angular `ParamMap` as a plain record.
 */
export function paramMapToRecord(paramMap: ParamMap | null | undefined): Record<string, string> {
  if (!paramMap) {
    return {};
  }
  const record: Record<string, string> = {};
  for (const key of paramMap.keys) {
    const val = paramMap.get(key);
    if (val !== null && val !== undefined && val !== '') {
      record[key] = val;
    }
  }
  return record;
}

/**
 * Serializes query parameters with sorted keys for deterministic equality comparisons.
 */
export function serializeQueryParams(params: Record<string, string>): string {
  const keys = Object.keys(params)
    .filter((key) => params[key] !== '')
    .sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));
  const search = new URLSearchParams();
  for (const key of keys) {
    search.set(key, params[key]);
  }
  return search.toString();
}

/**
 * Checks whether two query parameter records represent the exact same key/value pairs.
 */
export function areQueryParamsEqual(a: Record<string, string>, b: Record<string, string>): boolean {
  return serializeQueryParams(a) === serializeQueryParams(b);
}

/**
 * Reads an allowed string enum query parameter, returning `fallback` when missing or invalid.
 */
export function readEnumParam<T extends string>(
  paramMap: ParamMap | null | undefined,
  key: string,
  allowed: readonly T[],
  fallback: T,
): T {
  return parseEnumParam(paramMap?.get(key), allowed, fallback);
}

/**
 * Reads an integer query parameter restricted to `allowed` values (supports `0` cleanly).
 */
export function readIntParam<T extends number>(
  paramMap: ParamMap | null | undefined,
  key: string,
  allowed: readonly T[],
): T | null;
export function readIntParam<T extends number>(
  paramMap: ParamMap | null | undefined,
  key: string,
  allowed: readonly T[],
  fallback: T,
): T;
export function readIntParam<T extends number>(
  paramMap: ParamMap | null | undefined,
  key: string,
  allowed: readonly T[],
  fallback?: T,
): T | null {
  const raw = paramMap?.get(key)?.trim();
  if (!raw || !/^-?\d+$/.test(raw)) {
    return fallback !== undefined ? fallback : null;
  }
  const parsed = Number.parseInt(raw, 10);
  if ((allowed as readonly number[]).includes(parsed)) {
    return parsed as T;
  }
  return fallback !== undefined ? fallback : null;
}

/**
 * Reads a strict `YYYY-MM-DD` calendar date query parameter, or returns `''` when missing/invalid.
 */
export function readIsoDateParam(paramMap: ParamMap | null | undefined, key: string): string {
  return parseIsoDateParam(paramMap?.get(key)) ?? '';
}

/**
 * Updates query parameters on the current route while guarding partial `ActivatedRoute` stubs
 * used in unit tests.
 */
export function navigateWithQueryParams(
  router: Router,
  route: ActivatedRoute,
  queryParams: Record<string, string>,
  replaceUrl: boolean,
): Promise<boolean> {
  try {
    return router
      .navigate([], {
        relativeTo: route,
        queryParams,
        replaceUrl,
      })
      .catch(() => false);
  } catch {
    return Promise.resolve(false);
  }
}
