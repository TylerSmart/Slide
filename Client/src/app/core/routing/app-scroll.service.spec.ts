import { ViewportScroller } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router, Scroll } from '@angular/router';
import { Subject } from 'rxjs';
import { AppScrollService, normalizeScrollRouteKey } from './app-scroll.service';

describe('AppScrollService', () => {
  it('normalizes card drawer URLs to their parent board route key', () => {
    expect(normalizeScrollRouteKey('/boards/abc-123/cards/SLD-42?view=board')).toBe(
      '/boards/abc-123',
    );
    expect(normalizeScrollRouteKey('/boards/abc-123?view=list')).toBe('/boards/abc-123');
    expect(normalizeScrollRouteKey('/boards/abc-123/')).toBe('/boards/abc-123');
    expect(normalizeScrollRouteKey('/projects')).toBe('/projects');
  });

  it('preserves scroll position when opening or closing a card on the same board', () => {
    const events$ = new Subject<Scroll>();
    const scrollToPosition = vi.fn();
    const scrollToAnchor = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        AppScrollService,
        { provide: Router, useValue: { events: events$.asObservable() } },
        { provide: ViewportScroller, useValue: { scrollToPosition, scrollToAnchor } },
      ],
    });

    TestBed.inject(AppScrollService);

    events$.next(new Scroll(new NavigationEnd(1, '/boards/b1', '/boards/b1'), null, null));
    expect(scrollToPosition).toHaveBeenCalledTimes(1);
    expect(scrollToPosition).toHaveBeenLastCalledWith([0, 0]);

    scrollToPosition.mockClear();
    events$.next(
      new Scroll(
        new NavigationEnd(2, '/boards/b1/cards/SLD-9', '/boards/b1/cards/SLD-9'),
        null,
        null,
      ),
    );
    expect(scrollToPosition).not.toHaveBeenCalled();

    events$.next(new Scroll(new NavigationEnd(3, '/boards/b1', '/boards/b1'), null, null));
    expect(scrollToPosition).not.toHaveBeenCalled();

    events$.next(new Scroll(new NavigationEnd(4, '/boards/b2', '/boards/b2'), null, null));
    expect(scrollToPosition).toHaveBeenCalledTimes(1);
    expect(scrollToPosition).toHaveBeenLastCalledWith([0, 0]);

    events$.next(new Scroll(new NavigationEnd(5, '/boards/b1', '/boards/b1'), [0, 420], null));
    expect(scrollToPosition).toHaveBeenLastCalledWith([0, 420]);

    events$.next(new Scroll(new NavigationEnd(6, '/boards/b1#sec', '/boards/b1#sec'), null, 'sec'));
    expect(scrollToAnchor).toHaveBeenCalledWith('sec');
  });
});
