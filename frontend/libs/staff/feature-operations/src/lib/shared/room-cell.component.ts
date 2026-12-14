import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RoomBoardEntry } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, LiveHighlightDirective } from '@hos/shared/ui';
import { FLAG_CONFLICT, FLAG_VIP } from '@hos/staff/data-access-operations';
import {
  CLEANLINESS_ICON,
  CLEANLINESS_STRIPE,
  CLEANLINESS_TEXT,
  cleanlinessKey,
  OCCUPANCY_ICON,
  PRIVACY_ICON,
  PRIVACY_TEXT,
} from './room-state';

/**
 * One room of the rack, always the same size (design-tokens.md §6, "colour = meaning"):
 *
 * ```
 * 204          ⚠ ★     number; conflict and VIP in the top corner
 * 👤 Occ         ⊖     occupancy (neutral); privacy request as a coloured icon
 * 🧹 Dirty             cleanliness: short label, icon and the leading stripe
 * ⊘ OOO        → ←     out of order / out of service; due in / due out in the bottom corner
 * ```
 *
 * Normal states stay quiet: Clean has a neutral stripe and muted text, Inspected only a slightly stronger neutral stripe
 * and a secondary label; Dirty, Cleaning, OOO, OOS, DND and MUR carry colour. Only OOO fills the background. Short labels never
 * truncate; the full state is the tooltip and the accessible name (screen-reader text; the
 * abbreviated lines are hidden from assistive technology). A button: selecting it opens the room.
 */
@Component({
  selector: 'hos-room-cell',
  imports: [TranslocoPipe, IconComponent, LiveHighlightDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    @let r = room();
    @let description =
      ('board.room' | transloco: { number: r.number }) +
      ', ' +
      ('board.occupancy.' + r.occupancy | transloco) +
      ', ' +
      ('board.cleanliness.' + cleanliness() | transloco) +
      (r.operational !== 'InService' ? ', ' + ('board.operational.' + r.operational | transloco) : '') +
      (r.privacy !== 'None' ? ', ' + ('board.privacy.' + r.privacy | transloco) : '') +
      (conflict() ? ', ' + ('board.flags.conflict' | transloco) : '') +
      (vip() ? ', ' + ('board.flags.vip' | transloco) : '') +
      (r.arrivalToday ? ', ' + ('board.dueInToday' | transloco) : '') +
      (r.departureToday ? ', ' + ('board.dueOutToday' | transloco) : '');
    <button
      type="button"
      class="grid h-hos-room-height w-full min-w-hos-room-width cursor-pointer grid-rows-[20px_16px_16px_16px] content-center rounded-hos-sm border border-s-(length:--room-state-stripe) px-1.5 text-left text-hos-xs text-hos-text-primary transition-colors duration-(--duration-fast) hover:border-hos-border-strong"
      [class]="cellClass()"
      [attr.aria-pressed]="selected()"
      [attr.title]="description"
      [attr.data-room]="r.number"
      [attr.data-occupancy]="r.occupancy"
      [attr.data-cleanliness]="r.cleanliness"
      [attr.data-operational]="r.operational"
      [hosLiveHighlight]="pulse()"
      (click)="selectRoom.emit(r.roomId)"
    >
      <span class="sr-only">{{ description }}</span>
      <span class="flex items-center gap-0.5" aria-hidden="true">
        <span class="data-text text-hos-base font-medium">{{ r.number }}</span>
        <span class="ms-auto flex items-center gap-0.5">
          @if (conflict()) {
            <hos-icon name="warning" size="xs" variant="critical" class="text-hos-danger" data-corner="conflict" />
          }
          @if (vip()) {
            <hos-icon name="star" size="xs" variant="status" class="text-hos-text-secondary" data-corner="vip" />
          }
        </span>
      </span>

      <span class="flex items-center gap-1 whitespace-nowrap" aria-hidden="true">
        <span class="status-inline text-hos-text-secondary">
          <hos-icon [name]="occupancyIcon()" size="sm" variant="status" />{{
            'board.occupancy.short.' + r.occupancy | transloco
          }}
        </span>
        @if (r.privacy !== 'None') {
          <hos-icon
            [name]="privacyIcon()"
            size="sm"
            variant="status"
            class="ms-auto"
            [class]="privacyText()"
            [attr.data-corner]="r.privacy"
          />
        }
      </span>

      <span class="status-inline" [class]="cleanlinessText()" aria-hidden="true">
        <hos-icon [name]="cleanlinessIcon()" size="sm" variant="status" />{{
          'board.cleanliness.short.' + cleanliness() | transloco
        }}
      </span>

      <span class="flex items-center gap-0.5 whitespace-nowrap" aria-hidden="true">
        @if (r.operational === 'OutOfOrder') {
          <span class="status-inline text-hos-ops-ooo">
            <hos-icon name="block" size="sm" variant="critical" />{{
              'board.operational.short.OutOfOrder' | transloco
            }}
          </span>
        } @else if (r.operational === 'OutOfService') {
          <span class="status-inline text-hos-ops-oos">
            <hos-icon name="build" size="sm" variant="status" />{{
              'board.operational.short.OutOfService' | transloco
            }}
          </span>
        }
        <span class="ms-auto flex items-center gap-0.5 text-hos-text-secondary">
          @if (r.arrivalToday) {
            <hos-icon name="login" size="xs" variant="status" data-corner="due-in" />
          }
          @if (r.departureToday) {
            <hos-icon name="logout" size="xs" variant="status" data-corner="due-out" />
          }
        </span>
      </span>
    </button>
  `,
})
export class RoomCellComponent {
  readonly room = input.required<RoomBoardEntry>();
  readonly selected = input(false);
  /** Live change counter of the room (highlight). */
  readonly pulse = input<number>();
  readonly selectRoom = output<string>();

  protected readonly cleanliness = computed(() => cleanlinessKey(this.room()));
  protected readonly occupancyIcon = computed(() => OCCUPANCY_ICON[this.room().occupancy] ?? 'bed');
  protected readonly cleanlinessIcon = computed(() => CLEANLINESS_ICON[this.cleanliness()] ?? 'help');
  protected readonly cleanlinessText = computed(() => CLEANLINESS_TEXT[this.cleanliness()] ?? 'text-hos-text-muted');
  protected readonly privacyIcon = computed(() => PRIVACY_ICON[this.room().privacy] ?? 'remove');
  protected readonly privacyText = computed(() => PRIVACY_TEXT[this.room().privacy] ?? 'text-hos-text-secondary');
  protected readonly vip = computed(() => this.room().flags.includes(FLAG_VIP));
  protected readonly conflict = computed(() => this.room().flags.includes(FLAG_CONFLICT));

  protected readonly cellClass = computed(() => {
    const room = this.room();
    const stripe = CLEANLINESS_STRIPE[this.cleanliness()] ?? 'border-s-hos-border';
    // Only out of order fills the cell; every other state is a stripe, an icon and a label on a neutral surface.
    const background =
      room.operational === 'OutOfOrder'
        ? 'bg-hos-ops-ooo-bg border-hos-ops-ooo-border'
        : room.occupancy === 'Occupied'
          ? 'bg-hos-occupancy-occupied-bg border-hos-border'
          : 'bg-hos-occupancy-vacant-bg border-hos-border';
    const selected = this.selected() ? 'outline-2 outline-offset-1 outline-hos-focus' : '';
    return `${stripe} ${background} ${selected}`;
  });
}
