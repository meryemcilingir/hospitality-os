import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent } from '@hos/shared/ui';
import { AttentionItem } from '@hos/staff/data-access-operations';

const ICON: Readonly<Record<string, string>> = {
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

/** Short, actionable entries (design-tokens.md §6), most urgent first; selecting one opens the room. */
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
              (click)="selectRoom.emit(item.roomId)"
            >
              <hos-icon
                [name]="icon[item.kind] ?? 'info'"
                size="sm"
                [variant]="item.severity === 'critical' ? 'critical' : 'status'"
                class="mt-0.5"
                [class]="tone[item.severity]"
              />
              <span>
                <span class="data-text font-semibold">{{ item.number }}</span>
                — {{ 'commandCenter.attention.' + item.kind | transloco }}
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
