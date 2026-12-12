import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { ConnectionStatus } from '@hos/shared/util';

/**
 * Live connection indicator for the shell (frontend-architecture.md §4). Colour is never the only signal: the dot
 * carries a text label, announced politely when it changes. Translation keys: `ui.connection.<status>`.
 */
@Component({
  selector: 'hos-connection-status',
  imports: [TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'inline-flex items-center gap-2 text-sm',
    role: 'status',
    'aria-live': 'polite',
    '[attr.data-status]': 'status()',
  },
  template: `
    <span class="size-2.5 rounded-full" [class]="dotClass()" aria-hidden="true"></span>
    <span>{{ 'ui.connection.' + status() | transloco }}</span>
  `,
})
export class ConnectionStatusComponent {
  readonly status = input.required<ConnectionStatus>();

  protected readonly dotClass = computed(() => {
    switch (this.status()) {
      case 'connected':
        return 'bg-green-600';
      case 'connecting':
      case 'reconnecting':
        return 'bg-amber-500 animate-pulse motion-reduce:animate-none';
      default:
        return 'bg-zinc-400';
    }
  });
}
