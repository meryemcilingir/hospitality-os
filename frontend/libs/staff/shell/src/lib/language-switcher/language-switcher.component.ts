import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LanguageService } from '@hos/shared/i18n';

/** Runtime language switch without reload (frontend-architecture.md §7). Labels are endonyms, never translated. */
@Component({
  selector: 'hos-language-switcher',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex gap-1', role: 'group', 'aria-label': 'Language / Dil' },
  template: `
    @for (language of languages.available; track language) {
      <button
        type="button"
        class="min-h-9 min-w-11 cursor-pointer rounded-md border border-transparent bg-transparent px-2 text-sm hover:border-zinc-300"
        [class.font-semibold]="language === languages.current()"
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
  protected readonly labels: Readonly<Record<string, string>> = { en: 'English', tr: 'Türkçe' };
}
