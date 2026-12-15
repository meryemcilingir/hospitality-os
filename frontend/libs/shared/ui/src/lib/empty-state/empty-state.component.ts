import type { IconName } from '@hos/shared/design-tokens';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { IconComponent } from '../icon/icon.component';

/** Placeholder for a list or page without content yet (frontend-architecture.md §6: every list has an empty state). */
@Component({
  selector: 'hos-empty-state',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div
      class="flex flex-col items-center justify-center gap-2 rounded-hos-md border border-dashed border-hos-border-strong bg-hos-surface px-6 py-16 text-center"
    >
      @if (icon(); as name) {
        <span class="mb-1 text-hos-text-muted"><hos-icon [name]="name" size="lg" /></span>
      }
      <h2 class="m-0 text-hos-md font-semibold text-hos-text-primary">{{ title() }}</h2>
      @if (description()) {
        <p class="m-0 max-w-prose text-hos-sm text-hos-text-secondary">{{ description() }}</p>
      }
      <ng-content />
    </div>
  `,
})
export class EmptyStateComponent {
  readonly title = input.required<string>();
  readonly description = input<string>();
  /** Optional Material Symbols name shown above the title. */
  readonly icon = input<IconName>();
}
