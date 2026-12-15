import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, type IconName } from '@hos/shared/ui';
import { AttentionItem } from '@hos/staff/data-access-operations';

const ICON: Readonly<Record<string, IconName>> = {
  conflict: 'error',
  arrivalDirty: 'warning',
  dndDirty: 'do_not_disturb_on',
  outOfOrder: 'block',
};

const TONE: Readonly<Record<string, string>> = {
  critical: 'text-hos-danger',
  warning: 'text-hos-warning',
  info: 'text-hos-text-secondary',
};

/**
 * Short, actionable entries (design-tokens.md §6), most urgent first; selecting one opens the room. A dirty arrival
 * shows the guest's ETA ("208 — due 15:20, still dirty") and an Overdue badge once that time has passed.
 */
@Component({
  selector: 'hos-attention-list',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    @if (items().length) {
      <ul class="m-0 list-none divide-y divide-hos-divider p-0">
        @for (item of items(); track item.roomId + item.kind) {
          <li>
            <button
              type="button"
              class="flex w-full cursor-pointer items-start gap-2.5 border-0 bg-transparent px-1 py-2.5 text-left text-hos-sm text-hos-text-primary hover:bg-hos-surface-hover"
              [attr.data-kind]="item.kind"
              [attr.data-overdue]="item.overdue || null"
              (click)="selectRoom.emit(item.roomId)"
            >
              <hos-icon
                [name]="item.overdue ? 'schedule' : (icon[item.kind] ?? 'info')"
                size="sm"
                [variant]="item.severity === 'critical' ? 'critical' : 'status'"
                class="mt-0.5"
                [class]="tone[item.severity]"
              />
              <span>
                <span class="data-text font-semibold">{{ item.number }}</span>
                —
                @if (item.eta) {
                  {{ 'commandCenter.attention.arrivalDirtyEta' | transloco: { eta: item.eta } }}
                } @else {
                  {{ 'commandCenter.attention.' + item.kind | transloco }}
                }
                @if (item.overdue) {
                  <span class="status-inline ms-1 rounded-hos-sm bg-hos-danger-bg px-1 text-hos-danger">
                    {{ 'commandCenter.attention.overdue' | transloco }}
                  </span>
                }
              </span>
            </button>
          </li>
        }
      </ul>
    } @else {
      <p class="m-0 flex items-center gap-2 py-3 text-hos-sm text-hos-text-secondary">
        <hos-icon name="check_circle" size="sm" class="text-hos-success" />
        {{ 'commandCenter.attention.none' | transloco }}
      </p>
    }
  `,
})
export class AttentionListComponent {
  readonly items = input.required<readonly AttentionItem[]>();
  readonly selectRoom = output<string>();
  protected readonly icon = ICON;
  protected readonly tone = TONE;
}
