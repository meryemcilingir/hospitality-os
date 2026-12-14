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
 * One room of the rack: number, occupancy (neutral), cleanliness (stripe + icon + label), and separate indicators for
 * out of order / out of service, privacy, arrival/departure today, VIP and conflicts. A button: selecting it opens the
 * room's details. Colour is never the only signal; the full state is in the accessible name.
 */
@Component({
  selector: 'hos-room-cell',
  imports: [TranslocoPipe, IconComponent, LiveHighlightDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <button
      type="button"
      class="flex h-full min-h-hos-room-height w-full min-w-hos-room-width cursor-pointer flex-col gap-0.5 rounded-hos-sm border border-s-(length:--room-state-stripe) px-1.5 py-1 text-left text-hos-text-primary transition-colors duration-(--duration-fast) hover:border-hos-border-strong"
      [class]="cellClass()"
      [attr.aria-pressed]="selected()"
      [attr.data-room]="room().number"
      [attr.data-occupancy]="room().occupancy"
      [attr.data-cleanliness]="room().cleanliness"
      [attr.data-operational]="room().operational"
      [hosLiveHighlight]="pulse()"
      (click)="selectRoom.emit(room().roomId)"
    >
      <span class="flex items-center gap-1">
        <span class="data-text text-hos-base font-medium">{{ room().number }}</span>
        <span class="ms-auto flex items-center gap-0.5">
          @if (conflict()) {
            <hos-icon name="warning" size="xs" variant="critical" class="text-hos-danger" />
            <span class="sr-only">{{ 'board.flags.conflict' | transloco }}</span>
          }
          @if (vip()) {
            <hos-icon name="star" size="xs" variant="status" class="text-hos-text-secondary" />
            <span class="sr-only">{{ 'board.flags.vip' | transloco }}</span>
          }
        </span>
      </span>

      @if (room().operational === 'OutOfOrder') {
        <span class="status-inline rounded-hos-sm text-hos-ops-ooo">
          <hos-icon name="block" size="sm" variant="critical" />{{ 'board.operational.short.OutOfOrder' | transloco }}
          <span class="sr-only">— {{ 'board.operational.OutOfOrder' | transloco }}</span>
        </span>
      } @else if (room().operational === 'OutOfService') {
        <span class="status-inline text-hos-ops-oos">
          <hos-icon name="build" size="sm" variant="status" />{{ 'board.operational.short.OutOfService' | transloco }}
          <span class="sr-only">— {{ 'board.operational.OutOfService' | transloco }}</span>
        </span>
      }

      <span class="status-inline text-hos-text-secondary">
        <hos-icon [name]="occupancyIcon()" size="sm" variant="status" />
        <span aria-hidden="true">{{ 'board.occupancy.short.' + room().occupancy | transloco }}</span>
        <span class="sr-only">{{ 'board.occupancy.' + room().occupancy | transloco }}</span>
      </span>

      <span class="status-inline" [class]="cleanlinessText()">
        <hos-icon [name]="cleanlinessIcon()" size="sm" variant="status" />{{
          'board.cleanliness.' + cleanliness() | transloco
        }}
      </span>

      @if (room().privacy !== 'None') {
        <span class="status-inline" [class]="privacyText()">
          <hos-icon [name]="privacyIcon()" size="sm" variant="status" />
          <span aria-hidden="true">{{ 'board.privacy.short.' + room().privacy | transloco }}</span>
          <span class="sr-only">{{ 'board.privacy.' + room().privacy | transloco }}</span>
        </span>
      }

      @if (room().arrivalToday) {
        <span class="status-inline text-hos-text-secondary">
          <hos-icon name="login" size="sm" variant="status" />{{ 'board.dueIn' | transloco }}
        </span>
      }
      @if (room().departureToday) {
        <span class="status-inline text-hos-text-secondary">
          <hos-icon name="logout" size="sm" variant="status" />{{ 'board.dueOut' | transloco }}
        </span>
      }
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
