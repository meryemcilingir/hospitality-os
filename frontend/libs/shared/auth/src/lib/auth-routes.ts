import { InjectionToken } from '@angular/core';

/** Where the guards send a user. Apps override it when their routes differ. */
export interface AuthRoutes {
  readonly login: string;
  readonly selectProperty: string;
  readonly home: string;
}

export const AUTH_ROUTES = new InjectionToken<AuthRoutes>('AUTH_ROUTES', {
  providedIn: 'root',
  factory: () => ({ login: '/login', selectProperty: '/select-property', home: '/' }),
});
