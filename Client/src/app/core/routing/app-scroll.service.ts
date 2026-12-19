import { ViewportScroller } from '@angular/common';
import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, Scroll } from '@angular/router';
import { filter } from 'rxjs';

export function normalizeScrollRouteKey(url: string): string {
  const pathOnly = url.split(/[?#]/, 1)[0] || '/';
  const normalized =
    pathOnly.length > 1 && pathOnly.endsWith('/') ? pathOnly.slice(0, -1) : pathOnly;
  const cardMatch = /^(\/boards\/[^/]+)\/cards\/[^/]+$/i.exec(normalized);
  return cardMatch ? cardMatch[1] : normalized;
}

@Injectable({ providedIn: 'root' })
export class AppScrollService {
  private readonly router = inject(Router);
  private readonly viewportScroller = inject(ViewportScroller);
  private readonly destroyRef = inject(DestroyRef);
  private lastRouteKey: string | null = null;

  constructor() {
    this.router.events
      .pipe(
        filter((event): event is Scroll => event instanceof Scroll),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((event) => {
        const targetUrl =
          'urlAfterRedirects' in event.routerEvent
            ? event.routerEvent.urlAfterRedirects || event.routerEvent.url
            : event.routerEvent.url;
        const nextKey = normalizeScrollRouteKey(targetUrl);
        const prevKey = this.lastRouteKey;
        this.lastRouteKey = nextKey;

        if (event.anchor) {
          this.viewportScroller.scrollToAnchor(event.anchor);
          return;
        }

        if (prevKey !== null && nextKey === prevKey) {
          return;
        }

        if (event.position) {
          this.viewportScroller.scrollToPosition(event.position);
          return;
        }

        this.viewportScroller.scrollToPosition([0, 0]);
      });
  }
}
