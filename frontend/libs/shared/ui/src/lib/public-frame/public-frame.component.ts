import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { PRODUCT_NAME } from '@hos/shared/util';
import { ThemeToggleComponent } from '../theme-toggle/theme-toggle.component';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';

/**
 * Frame of the pages before the shell (login, property picker): brand, the page's card, language and theme. Warm
 * neutral background, no photography in staff interfaces (design-tokens.md §6).
 */
@Component({
  selector: 'hos-public-frame',
  imports: [TranslocoPipe, LanguageSwitcherComponent, ThemeToggleComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex min-h-dvh flex-col bg-hos-bg text-hos-text-primary' },
  template: `
    <main class="flex flex-1 flex-col items-center px-4 pt-[12vh] pb-10">
      <div class="w-full max-w-md">
        <div class="mb-8 text-center">
          <p class="brand-wordmark m-0 text-[28px] leading-8">{{ productName }}</p>
          <p class="mt-1 mb-0 text-hos-sm text-hos-text-muted">{{ 'public.tagline' | transloco }}</p>
        </div>
        <ng-content />
      </div>
    </main>
    <footer class="flex items-center justify-center gap-2 px-4 pb-6">
      <hos-language-switcher />
      <span class="h-5 w-px bg-hos-divider" aria-hidden="true"></span>
      <hos-theme-toggle />
    </footer>
  `,
})
export class PublicFrameComponent {
  protected readonly productName = PRODUCT_NAME;
}
