import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, type IconName } from '@hos/shared/ui';
import { CLEANLINESS_ICON, CLEANLINESS_TEXT, PRIVACY_ICON, PRIVACY_TEXT } from './room-state';

interface LegendItem {
  readonly icon: IconName;
  readonly short: string;
  readonly full: string;
  readonly tone: string;
}

/** Legend of the rack (design 05): every icon with its label, and the abbreviations spelled out on hover and for AT. */
@Component({
  selector: 'hos-rack-legend',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <ul
      class="m-0 flex list-none flex-wrap items-center gap-x-3 gap-y-1 p-0"
      [attr.aria-label]="'board.legend' | transloco"
    >
      @for (item of items; track item.full; let index = $index) {
        @if (index === 2 || index === 6 || index === 8 || index === 10) {
          <li class="h-4 w-px bg-hos-divider" aria-hidden="true"></li>
        }
        <li class="status-inline" [class]="item.tone" [attr.title]="item.full | transloco">
          <hos-icon [name]="item.icon" size="sm" variant="status" />
          @if (item.short === item.full) {
            {{ item.full | transloco }}
          } @else {
            <span aria-hidden="true">{{ item.short | transloco }}</span>
            <span class="sr-only">{{ item.full | transloco }}</span>
          }
        </li>
      }
    </ul>
  `,
})
export class RackLegendComponent {
  protected readonly items: readonly LegendItem[] = [
    {
      icon: 'person',
      short: 'board.occupancy.short.Occupied',
      full: 'board.occupancy.Occupied',
      tone: 'text-hos-text-secondary',
    },
    {
      icon: 'bed',
      short: 'board.occupancy.short.Vacant',
      full: 'board.occupancy.Vacant',
      tone: 'text-hos-text-secondary',
    },
    ...(['Dirty', 'Cleaning', 'Clean', 'Inspected'] as const).map((state) => ({
      icon: CLEANLINESS_ICON[state] ?? 'help',
      short: `board.cleanliness.${state}`,
      full: `board.cleanliness.${state}`,
      tone: CLEANLINESS_TEXT[state] ?? '',
    })),
    ...(['DoNotDisturb', 'MakeUpRoom'] as const).map((state) => ({
      icon: PRIVACY_ICON[state] ?? 'remove',
      short: `board.privacy.short.${state}`,
      full: `board.privacy.${state}`,
      tone: PRIVACY_TEXT[state] ?? '',
    })),
    {
      icon: 'block',
      short: 'board.operational.short.OutOfOrder',
      full: 'board.operational.OutOfOrder',
      tone: 'text-hos-ops-ooo',
    },
    {
      icon: 'build',
      short: 'board.operational.short.OutOfService',
      full: 'board.operational.OutOfService',
      tone: 'text-hos-ops-oos',
    },
    // Corner marks of a cell (icons only there): explained here.
    { icon: 'login', short: 'board.dueIn', full: 'board.dueInToday', tone: 'text-hos-text-secondary' },
    { icon: 'logout', short: 'board.dueOut', full: 'board.dueOutToday', tone: 'text-hos-text-secondary' },
    { icon: 'star', short: 'board.flags.vip', full: 'board.flags.vip', tone: 'text-hos-text-secondary' },
    { icon: 'warning', short: 'board.flags.conflictShort', full: 'board.flags.conflict', tone: 'text-hos-danger' },
  ];
}
