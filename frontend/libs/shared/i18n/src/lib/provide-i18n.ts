import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  EnvironmentProviders,
  inject,
  Injectable,
  InjectionToken,
  isDevMode,
  makeEnvironmentProviders,
  provideAppInitializer,
  signal,
} from '@angular/core';
import { provideTransloco, Translation, TranslocoLoader, TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { directionOf, resolveInitialLanguage } from './language';

export interface I18nOptions {
  /** e.g. `['en', 'tr']` for staff (frontend-architecture.md §7). */
  readonly availableLanguages: readonly string[];
  readonly defaultLanguage: string;
  /** localStorage key of the user's choice (not personal data: a language code). */
  readonly storageKey: string;
  /** Where `<lang>.json` files are served from, e.g. `/i18n`. */
  readonly basePath?: string;
}

export const I18N_OPTIONS = new InjectionToken<I18nOptions>('I18N_OPTIONS');

/** Loads `/i18n/<lang>.json` (feature scopes later add `/i18n/<scope>/<lang>.json`). */
@Injectable({ providedIn: 'root' })
export class HttpTranslationLoader implements TranslocoLoader {
  private readonly http = inject(HttpClient);
  private readonly options = inject(I18N_OPTIONS);

  getTranslation(path: string) {
    return this.http.get<Translation>(`${this.options.basePath ?? '/i18n'}/${path}.json`);
  }
}

/** The active language at runtime: switching needs no reload; `<html lang dir>` follows it. */
@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly transloco = inject(TranslocoService);
  private readonly options = inject(I18N_OPTIONS);
  private readonly document = inject(DOCUMENT);
  private readonly currentSignal = signal(this.options.defaultLanguage);

  readonly current = this.currentSignal.asReadonly();
  readonly available = this.options.availableLanguages;

  /** Picks the start language and loads its translations before the first render (no untranslated flash). */
  async initialize(): Promise<void> {
    const saved = this.readSaved();
    const navigatorLanguages = this.document.defaultView?.navigator.languages ?? [];
    await this.use(
      resolveInitialLanguage(saved, navigatorLanguages, this.available, this.options.defaultLanguage),
      false,
    );
  }

  async use(language: string, remember = true): Promise<void> {
    if (!this.available.includes(language)) {
      return;
    }

    await firstValueFrom(this.transloco.load(language));
    this.transloco.setActiveLang(language);
    this.currentSignal.set(language);
    this.document.documentElement.lang = language;
    this.document.documentElement.dir = directionOf(language);
    if (remember) {
      try {
        this.document.defaultView?.localStorage.setItem(this.options.storageKey, language);
      } catch {
        // Storage may be unavailable (private mode); the choice then lasts for this page only.
      }
    }
  }

  private readSaved(): string | null {
    try {
      return this.document.defaultView?.localStorage.getItem(this.options.storageKey) ?? null;
    } catch {
      return null;
    }
  }
}

/** Transloco with runtime language switching (Q6) and the start language resolved before the first render. */
export function provideI18n(options: I18nOptions): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: I18N_OPTIONS, useValue: options },
    provideTransloco({
      config: {
        availableLangs: [...options.availableLanguages],
        defaultLang: options.defaultLanguage,
        fallbackLang: options.defaultLanguage,
        missingHandler: { useFallbackTranslation: true, logMissingKey: isDevMode() },
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      loader: HttpTranslationLoader,
    }),
    provideAppInitializer(() => inject(LanguageService).initialize()),
  ]);
}
