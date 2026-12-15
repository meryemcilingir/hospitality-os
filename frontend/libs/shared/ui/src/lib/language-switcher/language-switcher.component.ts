import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LanguageService } from '@hos/shared/i18n';

/** Language names as endonyms: never translated, so a user always finds their own language. */
export const LANGUAGE_LABELS: Readonly<Record<string, string>> = { en: 'English', tr: 'Türkçe' };

/** Runtime language switch without reload (frontend-architecture.md §7), for pages outside the shell (login, picker). */
@Component({
  selector: 'hos-language-switcher',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex gap-1', role: 'group', 'aria-label': 'Language / Dil' },
  template: `
    @for (language of languages.available; track language) {
      <button
        type="button"
        class="min-h-9 min-w-11 cursor-pointer rounded-hos-md border border-transparent bg-transparent px-2 text-hos-sm text-hos-text-secondary hover:border-hos-border-strong hover:text-hos-text-primary aria-pressed:font-semibold aria-pressed:text-hos-text-primary"
        [attr.aria-pressed]="language === languages.current()"
        [attr.lang]="language"
        (click)="languages.use(language)"
      >
        {{ labels[language] ?? language }}
      </button>
    }
  `,
})
export class LanguageSwitcherComponent {
  protected readonly languages = inject(LanguageService);
  protected readonly labels = LANGUAGE_LABELS;
}
