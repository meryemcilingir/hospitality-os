import { EnvironmentProviders, effect, inject, provideEnvironmentInitializer } from '@angular/core';
import { AuthStore } from '@hos/shared/auth';
import { ThemeService } from '@hos/shared/design-tokens';

/**
 * Applies the selected tenant's accent colour from the session (task 2.9) through the contrast-checked accent mechanism
 * of the theme (frontend-architecture.md §6): a colour without AA contrast is ignored and the neutral default stays.
 * Follows every change of session and tenant, and returns to the neutral default after sign-out.
 */
export function provideTenantAccent(): EnvironmentProviders {
  return provideEnvironmentInitializer(() => {
    const auth = inject(AuthStore);
    const theme = inject(ThemeService);
    effect(() => {
      const accent = auth.currentTenant()?.accent;
      theme.setTenantAccent(accent ? { light: accent.light, dark: accent.dark ?? undefined } : null);
    });
  });
}
