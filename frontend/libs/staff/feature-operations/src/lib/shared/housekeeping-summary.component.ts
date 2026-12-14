import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent } from '@hos/shared/ui';
import { CLEANLINESS_STATES, HousekeepingCounts } from '@hos/staff/data-access-operations';
import { CLEANLINESS_ICON, CLEANLINESS_TEXT } from './room-state';

/** Rooms per cleanliness state today, with the total (and rooms not reported yet, when there are any). */
@Component({
  selector: 'hos-housekeeping-summary',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <dl class="m-0 divide-y divide-hos-divider text-hos-sm">
      @for (state of states; track state) {
        <div class="flex items-center gap-2.5 py-2">
          <dt class="flex flex-1 items-center gap-2.5 font-medium" [class]="text[state]">
            <hos-icon [name]="icon[state] ?? 'help'" size="sm" variant="status" />{{
              'board.cleanliness.' + state | transloco
            }}
          </dt>
          <dd class="data-text m-0 font-semibold" [attr.data-testid]="'hk-' + state">{{ counts()[state] }}</dd>
        </div>
      }
      @if (counts().notReported) {
        <div class="flex items-center gap-2.5 py-2">
          <dt class="flex flex-1 items-center gap-2.5 text-hos-text-muted">
            <hos-icon name="help" size="sm" />{{ 'board.cleanliness.unknown' | transloco }}
          </dt>
          <dd class="data-text m-0 font-semibold">{{ counts().notReported }}</dd>
        </div>
      }
      <div class="flex items-center gap-2.5 border-t border-hos-border-strong py-2">
        <dt class="flex-1 font-semibold">{{ 'commandCenter.housekeeping.total' | transloco }}</dt>
        <dd class="data-text m-0 font-semibold">{{ counts().total }}</dd>
      </div>
    </dl>
  `,
})
export class HousekeepingSummaryComponent {
  readonly counts = input.required<HousekeepingCounts>();
  protected readonly states = CLEANLINESS_STATES;
  protected readonly icon = CLEANLINESS_ICON;
  protected readonly text = CLEANLINESS_TEXT;
}
