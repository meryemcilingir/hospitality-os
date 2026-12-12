import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Placeholder for a list or page without content yet (frontend-architecture.md §6: every list has an empty state). */
@Component({
  selector: 'hos-empty-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div
      class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-zinc-300 px-6 py-16 text-center"
    >
      <h2 class="m-0 text-lg font-medium">{{ title() }}</h2>
      @if (description()) {
        <p class="m-0 max-w-prose text-sm opacity-75">{{ description() }}</p>
      }
      <ng-content />
    </div>
  `,
})
export class EmptyStateComponent {
  readonly title = input.required<string>();
  readonly description = input<string>();
}
