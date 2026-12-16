import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent } from '../icon/icon.component';

/**
 * A page or list that could not be loaded (frontend-architecture.md §6): what failed in the user's words, announced as
 * an alert, and a retry button. One pattern for every screen, so an error never looks like an empty list or a page
 * that keeps loading. Translation key of the button: `common.retry`.
 */
@Component({
  selector: 'hos-load-error',
  imports: [TranslocoPipe, IconComponent, MatButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div class="critical-status flex flex-wrap items-center gap-x-3 gap-y-1 px-4 py-3 text-hos-sm" role="alert">
      <hos-icon name="error" size="sm" variant="critical" />
      <span class="min-w-0 flex-1">{{ message() }}</span>
      <button mat-button type="button" data-testid="load-error-retry" (click)="retry.emit()">
        {{ 'common.retry' | transloco }}
      </button>
    </div>
  `,
})
export class LoadErrorComponent {
  /** Translated sentence, e.g. "The room board could not be loaded." */
  readonly message = input.required<string>();
  readonly retry = output<void>();
}
