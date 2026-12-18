import { ActivatedRouteSnapshot, BaseRouteReuseStrategy } from '@angular/router';

export class AppRouteReuseStrategy extends BaseRouteReuseStrategy {
  override shouldReuseRoute(future: ActivatedRouteSnapshot, curr: ActivatedRouteSnapshot): boolean {
    if (future.routeConfig === curr.routeConfig) {
      return true;
    }
    const futureGroup = future.data?.['reuseGroup'];
    const currGroup = curr.data?.['reuseGroup'];
    return Boolean(futureGroup && currGroup && futureGroup === currGroup);
  }
}
