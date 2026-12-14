import { DOCUMENT } from '@angular/common';
import { DestroyRef, Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { Rgb, contrast, mix, parseHex, toHex } from './colour';

export type Theme = 'light' | 'dark';

export interface ThemeOptions {
  /** localStorage key of the user's explicit choice; without one the theme follows the system preference. */
  readonly storageKey: string;
}

export const THEME_OPTIONS = new InjectionToken<ThemeOptions>('THEME_OPTIONS', {
  factory: () => ({ storageKey: 'hos.theme' }),
});

/** A tenant's accent colour per theme (`#RRGGBB`). Without `dark`, the dark theme keeps the neutral default. */
export interface TenantAccent {
  readonly light: string;
  readonly dark?: string;
}

/** Why an accent was not applied to a theme; that theme keeps the neutral default accent. */
export type AccentRejection = 'invalid_colour' | 'low_contrast';

export type AccentResult = Readonly<Record<Theme, AccentRejection | 'applied' | 'default'>>;

/**
 * Backgrounds an accent must stand out from, per theme: `--color-bg` and `--color-surface` of
 * docs/design/design-tokens.md §1 and design-tokens.css (kept in sync by hand when those tokens change).
 */
const BACKGROUNDS: Readonly<Record<Theme, readonly Rgb[]>> = {
  light: [hex('#F6F2EB'), hex('#FFFFFF')],
  dark: [hex('#0F1114'), hex('#161A1F')],
};

/** Text on the accent (buttons, selected states): whichever of the two has the higher contrast. */
const ON_ACCENT: readonly Rgb[] = [hex('#FFFFFF'), hex('#111111')];

/** WCAG 2.2 AA: 4.5:1 for text on the accent (1.4.3), 3:1 for the accent as a UI component or focus ring (1.4.11). */
const MIN_TEXT_CONTRAST = 4.5;
const MIN_UI_CONTRAST = 3;

/**
 * Light/dark theme and tenant accent at runtime (frontend-architecture.md §6). Sets `data-theme` on <html>, which
 * switches every design token, the Material system variables and the Tailwind utilities at once.
 *
 * The tenant accent is validated before use: an unparsable colour or one without AA contrast is rejected and the
 * theme keeps the neutral default, so a tenant can never make buttons or focus rings unreadable. Semantic status
 * colours (room states, danger, …) are separate tokens and never derive from the accent.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly options = inject(THEME_OPTIONS);
  private readonly media = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)') ?? null;

  private readonly choice = signal<Theme | null>(this.readChoice());
  private readonly system = signal<Theme>(this.media?.matches ? 'dark' : 'light');

  /** The theme in effect: the user's explicit choice, otherwise the system preference. */
  readonly theme = computed<Theme>(() => this.choice() ?? this.system());

  constructor() {
    const onSystemChange = (event: MediaQueryListEvent) => {
      this.system.set(event.matches ? 'dark' : 'light');
      this.apply();
    };
    this.media?.addEventListener('change', onSystemChange);
    inject(DestroyRef).onDestroy(() => this.media?.removeEventListener('change', onSystemChange));
    this.apply();
  }

  /** Remembers an explicit choice for this browser. */
  use(theme: Theme): void {
    this.choice.set(theme);
    try {
      this.document.defaultView?.localStorage.setItem(this.options.storageKey, theme);
    } catch {
      // Storage unavailable (private mode, quota): the choice still applies for this session.
    }
    this.apply();
  }

  toggle(): void {
    this.use(this.theme() === 'dark' ? 'light' : 'dark');
  }

  /** Applies a tenant accent, or restores the neutral default with `null`. Returns the outcome per theme. */
  setTenantAccent(accent: TenantAccent | null): AccentResult {
    const style = this.document.documentElement.style;
    const result: Record<Theme, AccentRejection | 'applied' | 'default'> = { light: 'default', dark: 'default' };

    for (const theme of ['light', 'dark'] as const) {
      for (const role of ['accent', 'accent-hover', 'accent-active', 'on-accent']) {
        style.removeProperty(`--tenant-${role}-${theme}`);
      }

      const value = accent?.[theme];
      if (value === undefined) {
        continue;
      }

      const check = checkAccent(value, theme);
      if (typeof check === 'string') {
        result[theme] = check;
        continue;
      }

      // Hover and active move away from the background: darker in light mode, lighter in dark mode.
      const target = hex(theme === 'light' ? '#000000' : '#FFFFFF');
      style.setProperty(`--tenant-accent-${theme}`, toHex(check.accent));
      style.setProperty(`--tenant-accent-hover-${theme}`, toHex(mix(check.accent, target, 0.15)));
      style.setProperty(`--tenant-accent-active-${theme}`, toHex(mix(check.accent, target, 0.3)));
      style.setProperty(`--tenant-on-accent-${theme}`, toHex(check.onAccent));
      result[theme] = 'applied';
    }

    return result;
  }

  private apply(): void {
    this.document.documentElement.dataset['theme'] = this.theme();
  }

  private readChoice(): Theme | null {
    try {
      const stored = this.document.defaultView?.localStorage.getItem(this.options.storageKey);
      return stored === 'light' || stored === 'dark' ? stored : null;
    } catch {
      return null;
    }
  }
}

/** The accent and its text colour, or why the accent cannot be used in `theme`. */
export function checkAccent(value: string, theme: Theme): { accent: Rgb; onAccent: Rgb } | AccentRejection {
  const accent = parseHex(value);
  if (!accent) {
    return 'invalid_colour';
  }

  const onAccent = ON_ACCENT.reduce((best, candidate) =>
    contrast(accent, candidate) > contrast(accent, best) ? candidate : best,
  );
  const readable = contrast(accent, onAccent) >= MIN_TEXT_CONTRAST;
  const visible = BACKGROUNDS[theme].every((background) => contrast(accent, background) >= MIN_UI_CONTRAST);
  return readable && visible ? { accent, onAccent } : 'low_contrast';
}

function hex(value: string): Rgb {
  const rgb = parseHex(value);
  if (!rgb) {
    throw new Error(`Invalid colour constant ${value}`);
  }
  return rgb;
}
