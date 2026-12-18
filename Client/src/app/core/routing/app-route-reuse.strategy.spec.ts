import { ActivatedRouteSnapshot, Route } from '@angular/router';
import { AppRouteReuseStrategy } from './app-route-reuse.strategy';

function makeSnapshot(
  routeConfig: Route | null,
  data: Record<string, unknown> = {},
): ActivatedRouteSnapshot {
  return {
    routeConfig,
    data,
  } as unknown as ActivatedRouteSnapshot;
}

describe('AppRouteReuseStrategy', () => {
  const strategy = new AppRouteReuseStrategy();

  it('reuses route when routeConfig matches', () => {
    const sharedRoute: Route = { path: 'boards' };
    expect(strategy.shouldReuseRoute(makeSnapshot(sharedRoute), makeSnapshot(sharedRoute))).toBe(
      true,
    );
  });

  it('reuses route across sibling configs sharing the same reuseGroup', () => {
    const boardRoute: Route = { path: 'boards/:boardId' };
    const cardRoute: Route = { path: 'boards/:boardId/cards/:cardKey' };
    expect(
      strategy.shouldReuseRoute(
        makeSnapshot(cardRoute, { reuseGroup: 'board-workspace' }),
        makeSnapshot(boardRoute, { reuseGroup: 'board-workspace' }),
      ),
    ).toBe(true);
  });

  it('does not reuse route across different configs without matching reuseGroup', () => {
    const boardRoute: Route = { path: 'boards/:boardId' };
    const hubRoute: Route = { path: 'boards' };
    expect(
      strategy.shouldReuseRoute(
        makeSnapshot(hubRoute, { mode: 'work' }),
        makeSnapshot(boardRoute, { reuseGroup: 'board-workspace' }),
      ),
    ).toBe(false);
  });
});
