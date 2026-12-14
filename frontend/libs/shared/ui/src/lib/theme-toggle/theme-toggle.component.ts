import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatIconButton } from '@angular/material/button';
import { ThemeService } from '@hos/shared/design-tokens';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent } from '../icon/icon.component';

/**
 * Light/dark switch (dark mode from day one: night shift and kitchen, frontend-architecture.md §6). The label names
 * the action; the icon shows the theme it switches to. Translation keys: `ui.theme.toLight`, `ui.theme.toDark`.
 */
@Component({
  selector: 'hos-theme-toggle',
  imports: [MatIconButton, IconComponent, TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      mat-icon-button
      type="button"
      [attr.aria-label]="label() | transloco"
      [attr.title]="label() | transloco"
      (click)="theme.toggle()"
    >
      <hos-icon [name]="dark() ? 'light_mode' : 'dark_mode'" />
    </button>
  `,
})
export class ThemeToggleComponent {
  protected readonly theme = inject(ThemeService);
  protected readonly dark = computed(() => this.theme.theme() === 'dark');
  protected readonly label = computed(() => (this.dark() ? 'ui.theme.toLight' : 'ui.theme.toDark'));
}
