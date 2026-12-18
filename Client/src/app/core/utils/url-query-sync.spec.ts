import { convertToParamMap } from '@angular/router';
import {
  areQueryParamsEqual,
  paramMapToRecord,
  readEnumParam,
  readIntParam,
  readIsoDateParam,
  serializeQueryParams,
} from './url-query-sync';

describe('url-query-sync', () => {
  it('extracts non-empty params and serializes keys in deterministic sorted order', () => {
    const map = convertToParamMap({ view: 'list', q: 'bug', empty: '' });
    expect(paramMapToRecord(map)).toEqual({ view: 'list', q: 'bug' });
    expect(paramMapToRecord(null)).toEqual({});

    expect(serializeQueryParams({ z: '1', a: 'hello world' })).toBe('a=hello+world&z=1');
    expect(areQueryParamsEqual({ view: 'list', q: 'bug' }, { q: 'bug', view: 'list' })).toBe(true);
    expect(areQueryParamsEqual({ view: 'list' }, { view: 'board' })).toBe(false);
  });

  it('parses allowed enum params with fallback', () => {
    const map = convertToParamMap({ view: 'analytics', bad: 'unknown' });
    expect(
      readEnumParam(map, 'view', ['board', 'list', 'calendar', 'analytics'] as const, 'board'),
    ).toBe('analytics');
    expect(
      readEnumParam(map, 'bad', ['board', 'list', 'calendar', 'analytics'] as const, 'board'),
    ).toBe('board');
    expect(readEnumParam(null, 'view', ['board', 'list'] as const, 'board')).toBe('board');
  });

  it('parses allowed integer params including 0 and falls back cleanly', () => {
    const map = convertToParamMap({ p: '0', days: '90', bad: '45', txt: 'abc', float: '7.5' });
    expect(readIntParam(map, 'p', [0, 1, 2, 3, 4] as const)).toBe(0);
    expect(readIntParam(map, 'days', [7, 30, 90] as const, 30)).toBe(90);
    expect(readIntParam(map, 'bad', [7, 30, 90] as const, 30)).toBe(30);
    expect(readIntParam(map, 'txt', [7, 30, 90] as const, 30)).toBe(30);
    expect(readIntParam(map, 'float', [7, 30, 90] as const)).toBeNull();
    expect(readIntParam(map, 'missing', [0, 1, 2] as const)).toBeNull();
  });

  it('validates ISO YYYY-MM-DD dates strictly', () => {
    const map = convertToParamMap({
      date: '2026-12-18',
      leapInvalid: '2026-02-29',
      malformed: '12/18/2026',
    });
    expect(readIsoDateParam(map, 'date')).toBe('2026-12-18');
    expect(readIsoDateParam(map, 'leapInvalid')).toBe('');
    expect(readIsoDateParam(map, 'malformed')).toBe('');
    expect(readIsoDateParam(map, 'missing')).toBe('');
  });
});
