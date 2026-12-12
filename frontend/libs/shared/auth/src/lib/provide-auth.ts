import { EnvironmentProviders, inject, makeEnvironmentProviders, provideAppInitializer } from '@angular/core';
import { AuthStore } from './auth.store';

/**
 * Restores the session before the first navigation (refresh with the httpOnly cookie), so guards see the real state.
 * Register `correlationIdInterceptor` and `authInterceptor` with `provideHttpClient(withInterceptors([...]))`.
 */
export function provideAuth(): EnvironmentProviders {
  return makeEnvironmentProviders([provideAppInitializer(() => inject(AuthStore).restore())]);
}
