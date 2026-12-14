import { EnvironmentProviders, inject, makeEnvironmentProviders, provideAppInitializer } from '@angular/core';
import { THEME_OPTIONS, ThemeOptions, ThemeService } from './theme.service';

/**
 * Applies the theme at startup (before the first render, so there is no light/dark flash after boot). Apps also add
 * the design-token stylesheets to their styles (see README).
 */
export function provideTheme(options?: ThemeOptions): EnvironmentProviders {
  return makeEnvironmentProviders([
    ...(options ? [{ provide: THEME_OPTIONS, useValue: options }] : []),
    provideAppInitializer(() => {
      inject(ThemeService);
    }),
  ]);
}
