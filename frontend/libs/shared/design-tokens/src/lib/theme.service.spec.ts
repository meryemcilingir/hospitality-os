import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { contrast, parseHex } from './colour';
import { THEME_OPTIONS, ThemeService, checkAccent } from './theme.service';

describe('ThemeService', () => {
  const storageKey = 'test.theme';
  let systemDark = false;
  let listeners: ((event: MediaQueryListEvent) => void)[] = [];

  beforeEach(() => {
    localStorage.clear();
    listeners = [];
    systemDark = false;
    vi.spyOn(window, 'matchMedia').mockImplementation(
      (query: string) =>
        ({
          matches: systemDark,
          media: query,
          addEventListener: (_: string, listener: (event: MediaQueryListEvent) => void) => listeners.push(listener),
          removeEventListener: vi.fn(),
        }) as unknown as MediaQueryList,
    );
    TestBed.configureTestingModule({ providers: [{ provide: THEME_OPTIONS, useValue: { storageKey } }] });
  });

  afterEach(() => {
    const root = TestBed.inject(DOCUMENT).documentElement;
    delete root.dataset['theme'];
    root.removeAttribute('style');
    vi.restoreAllMocks();
  });

  const root = () => TestBed.inject(DOCUMENT).documentElement;

  it('follows_the_system_preference_without_a_stored_choice', () => {
    systemDark = true;
    const theme = TestBed.inject(ThemeService);

    expect(theme.theme()).toBe('dark');
    expect(root().dataset['theme']).toBe('dark');

    listeners.forEach((listener) => listener({ matches: false } as MediaQueryListEvent));
    expect(root().dataset['theme']).toBe('light');
  });

  it('an_explicit_choice_wins_over_the_system_and_is_remembered', () => {
    systemDark = true;
    TestBed.inject(ThemeService).toggle();

    expect(root().dataset['theme']).toBe('light');
    expect(localStorage.getItem(storageKey)).toBe('light');

    // A later system change does not override the user's choice.
    listeners.forEach((listener) => listener({ matches: true } as MediaQueryListEvent));
    expect(root().dataset['theme']).toBe('light');
  });

  it('a_stored_choice_applies_at_startup', () => {
    localStorage.setItem(storageKey, 'dark');

    expect(TestBed.inject(ThemeService).theme()).toBe('dark');
    expect(root().dataset['theme']).toBe('dark');
  });

  it('a_valid_tenant_accent_sets_the_runtime_properties_with_a_readable_text_colour', () => {
    const result = TestBed.inject(ThemeService).setTenantAccent({ light: '#0b2545', dark: '#8db8ff' });

    expect(result).toEqual({ light: 'applied', dark: 'applied' });
    const style = root().style;
    expect(style.getPropertyValue('--tenant-accent-light')).toBe('#0B2545');
    expect(style.getPropertyValue('--tenant-on-accent-light')).toBe('#FFFFFF');
    expect(style.getPropertyValue('--tenant-accent-dark')).toBe('#8DB8FF');
    expect(style.getPropertyValue('--tenant-on-accent-dark')).toBe('#111111');
    // Hover moves away from the background: darker in light mode, lighter in dark mode.
    expect(style.getPropertyValue('--tenant-accent-hover-light')).not.toBe('#0B2545');
    expect(style.getPropertyValue('--tenant-accent-active-dark')).not.toBe('#8DB8FF');
  });

  it('an_accent_without_aa_contrast_is_rejected_and_the_default_stays', () => {
    const theme = TestBed.inject(ThemeService);
    theme.setTenantAccent({ light: '#0b2545' });

    // Pale yellow on the light background, navy on the dark background: both unusable.
    const result = theme.setTenantAccent({ light: '#f5e7a1', dark: '#0b2545' });

    expect(result).toEqual({ light: 'low_contrast', dark: 'low_contrast' });
    expect(root().style.getPropertyValue('--tenant-accent-light')).toBe('');
    expect(root().style.getPropertyValue('--tenant-accent-dark')).toBe('');
  });

  it('an_unparsable_accent_is_rejected_and_null_restores_the_default', () => {
    const theme = TestBed.inject(ThemeService);

    expect(theme.setTenantAccent({ light: 'red; background: url(x)' }).light).toBe('invalid_colour');

    theme.setTenantAccent({ light: '#0b2545' });
    expect(theme.setTenantAccent(null)).toEqual({ light: 'default', dark: 'default' });
    expect(root().style.getPropertyValue('--tenant-accent-light')).toBe('');
  });
});

describe('checkAccent', () => {
  it('accepts_the_neutral_default_accents_of_the_design_tokens', () => {
    expect(checkAccent('#2A3038', 'light')).not.toBeTypeOf('string');
    expect(checkAccent('#E7EAEE', 'dark')).not.toBeTypeOf('string');
  });

  it('picks_the_text_colour_with_at_least_4_5_to_1_contrast', () => {
    for (const value of ['#2A3038', '#0B2545', '#7A1F2B', '#1B5E3A']) {
      const check = checkAccent(value, 'light');
      if (typeof check === 'string') {
        throw new Error(`${value} rejected: ${check}`);
      }
      const accent = parseHex(value);
      expect(accent && contrast(accent, check.onAccent)).toBeGreaterThanOrEqual(4.5);
    }
  });
});
