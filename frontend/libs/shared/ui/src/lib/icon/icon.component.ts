import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { IconName } from '@hos/shared/design-tokens';

export type { IconName };

export type IconSize = 'xs' | 'sm' | 'md' | 'lg';

/** `status`: room and alert states (weight 500); `critical`: filled, for states that need attention (OOO, errors). */
export type IconVariant = 'default' | 'status' | 'critical';

/**
 * Material Symbols Outlined icon (docs/design/design-tokens.md §3), self-hosted (Q16). Always decorative: it is
 * hidden from assistive technology and must sit next to a text label or inside a control with an accessible name,
 * because colour and shape are never the only signal. The ligature name is rendered through generated content, so it
 * never becomes part of the surrounding text.
 */
@Component({
  selector: 'hos-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'hos-icon',
    'aria-hidden': 'true',
    '[attr.data-icon]': 'name()',
    '[attr.data-size]': 'size()',
    '[attr.data-variant]': 'variant()',
  },
  template: '',
})
export class IconComponent {
  /**
   * Material Symbols name, e.g. `cleaning_services`. Typed as `IconName` (every icon of the font) so that a misspelt
   * name or one built from pieces at runtime fails to compile: the build-time font subset keeps only names written as
   * literals in the sources (ADR-0017).
   */
  readonly name = input.required<IconName>();
  readonly size = input<IconSize>('md');
  readonly variant = input<IconVariant>('default');
}
