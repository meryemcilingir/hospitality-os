import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AUTH_ROUTES } from './auth-routes';
import { AuthStore } from './auth.store';

/** Signed in, else to the login page (with the requested URL to come back to). */
export const authGuard: CanActivateFn = (_route, state) =>
  inject(AuthStore).isAuthenticated() ||
  inject(Router).createUrlTree([inject(AUTH_ROUTES).login], { queryParams: { returnUrl: state.url } });

/** Not signed in (the login page), else home. */
export const anonymousGuard: CanActivateFn = () =>
  !inject(AuthStore).isAuthenticated() || inject(Router).createUrlTree([inject(AUTH_ROUTES).home]);

/**
 * A usable context is selected (a property, or a tenant with an organisation-level role), else the property picker.
 * Use after {@link authGuard}.
 */
export const contextSelectedGuard: CanActivateFn = () =>
  inject(AuthStore).contextSelected() || inject(Router).createUrlTree([inject(AUTH_ROUTES).selectProperty]);

/** The user holds the permission in the current context, else home. The API enforces it again. */
export function permissionGuard(permission: string): CanActivateFn {
  return () =>
    inject(AuthStore).permissionSet().has(permission) || inject(Router).createUrlTree([inject(AUTH_ROUTES).home]);
}

/** Like {@link permissionGuard} for pages open to several roles: any one of `permissions` lets the user in. */
export function anyPermissionGuard(...permissions: string[]): CanActivateFn {
  return () => {
    const granted = inject(AuthStore).permissionSet();
    return (
      permissions.some((permission) => granted.has(permission)) ||
      inject(Router).createUrlTree([inject(AUTH_ROUTES).home])
    );
  };
}
