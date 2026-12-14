import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { ConnectionStatus } from '@hos/shared/util';
import { IconComponent } from '../icon/icon.component';

const ICONS: Readonly<Record<ConnectionStatus, string>> = {
  connected: 'sensors',
  connecting: 'sync',
  reconnecting: 'sync',
  disconnected: 'cloud_off',
};

/**
 * Live connection indicator for the shell (frontend-architecture.md §4). Colour is never the only signal: an icon and
 * a text label carry the state, announced politely when it changes. Colours are the connection tokens
 * (`--color-live`, `--color-reconnecting`, `--color-offline`). Translation keys: `ui.connection.<status>`.
 */
@Component({
  selector: 'hos-connection-status',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class:
      'inline-flex h-hos-control-sm shrink-0 items-center gap-1.5 rounded-hos-pill border px-2.5 text-hos-xs font-medium whitespace-nowrap',
    role: 'status',
    'aria-live': 'polite',
    '[attr.data-status]': 'status()',
    '[class]': 'toneClass()',
  },
  template: `
    <hos-icon [name]="icon()" size="sm" variant="status" />
    <!-- On narrow screens the icon (distinct per state) stays visible and the label is kept for screen readers. -->
    <span [class]="compact() ? 'max-sm:sr-only' : ''">{{ 'ui.connection.' + status() | transloco }}</span>
  `,
})
export class ConnectionStatusComponent {
  readonly status = input.required<ConnectionStatus>();
  /** Below the `sm` breakpoint show only the icon (the text stays available to assistive technology). */
  readonly compact = input(false);

  protected readonly icon = computed(() => ICONS[this.status()]);

  protected readonly toneClass = computed(() => {
    switch (this.status()) {
      case 'connected':
        // Text in --color-success: --color-live on --color-success-bg is 4.49:1 in light mode, below AA for 12px.
        return 'border-hos-success-border bg-hos-success-bg text-hos-success';
      case 'connecting':
      case 'reconnecting':
        return 'border-hos-warning-border bg-hos-warning-bg text-hos-reconnecting';
      default:
        return 'border-hos-danger-border bg-hos-danger-bg text-hos-offline';
    }
  });
}
