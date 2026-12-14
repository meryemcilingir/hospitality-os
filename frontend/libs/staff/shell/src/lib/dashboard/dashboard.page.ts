import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthStore, HasPermissionDirective } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import { EmptyStateComponent } from '@hos/shared/ui';

/**
 * Phase 0 exit (roadmap): a signed-in user of a tenant sees an empty dashboard. The front desk dashboard of task 1.13
 * (arrivals, departures, in-house, conflicts) replaces the empty state.
 */
@Component({
  selector: 'hos-dashboard-page',
  imports: [TranslocoPipe, EmptyStateComponent, HasPermissionDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1 class="mt-0 mb-1 text-hos-xl font-semibold">{{ 'dashboard.title' | transloco }}</h1>
    <p class="mt-0 mb-6 text-hos-sm text-hos-text-secondary">
      {{ 'dashboard.greeting' | transloco: { name: auth.user()?.displayName } }}
    </p>

    <hos-empty-state
      icon="space_dashboard"
      [title]="'dashboard.empty.title' | transloco"
      [description]="'dashboard.empty.description' | transloco"
    >
      <p class="data-text m-0 mt-2 text-hos-xs text-hos-text-muted" data-testid="permission-count">
        {{ 'dashboard.permissions' | transloco: { count: auth.permissions().length } }}
      </p>
      <p *hosHasPermission="'timeline.view'" class="m-0 text-hos-xs text-hos-text-muted">
        {{ 'dashboard.timelineHint' | transloco }}
      </p>
    </hos-empty-state>
  `,
})
export class DashboardPage {
  protected readonly auth = inject(AuthStore);
}
