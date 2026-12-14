import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { FloorGroup } from '@hos/staff/data-access-operations';
import { RoomCellComponent } from './room-cell.component';

/**
 * The room rack: one row per floor (top floor first), every room a cell. Cells keep their minimum size (72 px,
 * design-tokens.md) and wrap onto a second line on narrow screens instead of shrinking text below 12 px.
 */
@Component({
  selector: 'hos-room-rack',
  imports: [TranslocoPipe, RoomCellComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-3' },
  template: `
    @for (group of floors(); track group.floor) {
      <section
        class="flex flex-col gap-1.5 md:flex-row md:gap-3"
        [attr.aria-label]="floorLabel(group) | transloco: group"
      >
        <div class="shrink-0 md:w-16 md:pt-1">
          <div class="text-hos-sm font-semibold">
            {{ group.floor === null ? ('board.noFloor' | transloco) : ('board.floorShort' | transloco: group) }}
          </div>
          <div class="data-text text-hos-xs text-hos-text-muted">{{ group.first }}–{{ group.last }}</div>
        </div>
        <ul
          class="m-0 grid flex-1 list-none grid-cols-[repeat(auto-fill,minmax(var(--room-card-min-width),1fr))] gap-hos-room-gap p-0"
        >
          @for (room of group.rooms; track room.roomId) {
            <li>
              <hos-room-cell
                [room]="room"
                [selected]="room.roomId === selectedId()"
                [pulse]="pulses()[room.roomId]"
                (selectRoom)="selectRoom.emit($event)"
              />
            </li>
          }
        </ul>
      </section>
    }
  `,
})
export class RoomRackComponent {
  readonly floors = input.required<readonly FloorGroup[]>();
  readonly selectedId = input<string | null>(null);
  readonly pulses = input<Readonly<Record<string, number>>>({});
  readonly selectRoom = output<string>();

  protected floorLabel(group: FloorGroup): string {
    return group.floor === null ? 'board.noFloor' : 'board.floorLabel';
  }
}
