import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  IconComponent,
  MatButton,
  MatFormField,
  MatLabel,
  MatOption,
  MatSelect,
  MatSidenav,
  MatSidenavContainer,
  MatSidenavContent,
} from '@hos/shared/ui';
import {
  BoardFilter,
  CLEANLINESS_STATES,
  EMPTY_FILTER,
  floorsOf,
  isFiltered,
  matchesFilter,
  OCCUPANCY_STATES,
  OPERATIONAL_STATES,
  PRIVACY_STATES,
  RoomBoardStore,
} from '@hos/staff/data-access-operations';
import { RoomPanelComponent } from '../shared/room-panel.component';
import { RackLegendComponent } from '../shared/rack-legend.component';
import { RoomRackComponent } from '../shared/room-rack.component';

/**
 * Live Room Board (task 2.5): the floor grid with filters by floor, room type and every dimension, and the selected
 * room's details in a panel that opens from the end side. Live changes highlight their cell; after a reconnect the
 * board reloads (RoomBoardStore).
 */
@Component({
  selector: 'hos-room-board-page',
  imports: [
    TranslocoPipe,
    MatButton,
    MatFormField,
    MatLabel,
    MatSelect,
    MatOption,
    MatSidenavContainer,
    MatSidenav,
    MatSidenavContent,
    IconComponent,
    RoomRackComponent,
    RackLegendComponent,
    RoomPanelComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <mat-sidenav-container class="min-h-[calc(100dvh-var(--header-height)-3rem)] bg-transparent" [hasBackdrop]="true">
      <mat-sidenav
        #drawer
        position="end"
        mode="over"
        class="w-[min(360px,90vw)] p-4"
        [opened]="selectedRoom() !== null"
        (closedStart)="selectedId.set(null)"
        role="dialog"
        aria-labelledby="room-panel-heading"
      >
        <hos-room-panel
          [room]="selectedRoom()"
          [closable]="true"
          headingId="room-panel-heading"
          (closed)="selectedId.set(null)"
        />
      </mat-sidenav>

      <mat-sidenav-content class="flex flex-col gap-4">
        <div class="flex flex-wrap items-baseline gap-x-4 gap-y-1">
          <h1 class="m-0 text-hos-xl font-semibold">{{ 'roomBoard.title' | transloco }}</h1>
          @if (board.status() === 'ready') {
            <p class="m-0 text-hos-sm text-hos-text-secondary" role="status" data-testid="board-count">
              {{ 'roomBoard.showing' | transloco: { shown: visibleCount(), total: board.list().length } }}
            </p>
          }
        </div>

        <form class="flex flex-wrap items-center gap-3" [attr.aria-label]="'roomBoard.filters.label' | transloco">
          <mat-form-field class="w-36" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.floor' | transloco }}</mat-label>
            <mat-select [value]="filter().floor" (valueChange)="set('floor', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (group of allFloors(); track group.floor) {
                <mat-option [value]="group.floor">{{ 'board.floorLabel' | transloco: group }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="w-36" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.roomType' | transloco }}</mat-label>
            <mat-select [value]="filter().roomTypeId" (valueChange)="set('roomTypeId', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (type of board.roomTypes(); track type.id) {
                <mat-option [value]="type.id">{{ type.code }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="w-40" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.occupancy' | transloco }}</mat-label>
            <mat-select [value]="filter().occupancy" (valueChange)="set('occupancy', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (state of occupancyStates; track state) {
                <mat-option [value]="state">{{ 'board.occupancy.' + state | transloco }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="w-40" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.cleanliness' | transloco }}</mat-label>
            <mat-select [value]="filter().cleanliness" (valueChange)="set('cleanliness', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (state of cleanlinessStates; track state) {
                <mat-option [value]="state">{{ 'board.cleanliness.' + state | transloco }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="w-44" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.operational' | transloco }}</mat-label>
            <mat-select [value]="filter().operational" (valueChange)="set('operational', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (state of operationalStates; track state) {
                <mat-option [value]="state">{{ 'board.operational.' + state | transloco }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field class="w-44" subscriptSizing="dynamic">
            <mat-label>{{ 'roomBoard.filters.privacy' | transloco }}</mat-label>
            <mat-select [value]="filter().privacy" (valueChange)="set('privacy', $event)">
              <mat-option [value]="null">{{ 'roomBoard.filters.all' | transloco }}</mat-option>
              @for (state of privacyStates; track state) {
                <mat-option [value]="state">{{ 'board.privacy.' + state | transloco }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          @if (filtered()) {
            <button mat-button type="button" (click)="filter.set(empty)">
              <hos-icon matButtonIcon name="close" size="sm" class="me-1" />{{ 'roomBoard.filters.clear' | transloco }}
            </button>
          }
        </form>

        @switch (board.status()) {
          @case ('ready') {
            <section
              class="rounded-hos-md border border-hos-border bg-hos-surface p-4"
              [attr.aria-label]="'roomBoard.rack' | transloco"
            >
              <hos-rack-legend class="mb-4" />
              @if (visibleCount()) {
                <hos-room-rack
                  [floors]="floors()"
                  [selectedId]="selectedId()"
                  [pulses]="board.pulses()"
                  (selectRoom)="select($event)"
                />
              } @else {
                <div class="flex flex-col items-center gap-2 py-10 text-center text-hos-text-secondary">
                  <hos-icon name="filter_alt_off" size="lg" />
                  <p class="m-0 text-hos-sm">{{ 'roomBoard.noMatch' | transloco }}</p>
                  <button mat-button type="button" (click)="filter.set(empty)">
                    {{ 'roomBoard.filters.clear' | transloco }}
                  </button>
                </div>
              }
            </section>
          }
          @case ('error') {
            <div class="critical-status flex items-center gap-3 px-4 py-3 text-hos-sm" role="alert">
              <hos-icon name="error" size="sm" variant="critical" />
              <span class="flex-1">{{ 'roomBoard.loadFailed' | transloco }}</span>
              <button mat-button type="button" (click)="board.load()">{{ 'common.retry' | transloco }}</button>
            </div>
          }
          @default {
            <div
              class="h-96 animate-pulse rounded-hos-md bg-hos-skeleton motion-reduce:animate-none"
              role="status"
              [attr.aria-label]="'common.loading' | transloco"
            ></div>
          }
        }
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
})
export class RoomBoardPage {
  protected readonly board = inject(RoomBoardStore);

  protected readonly empty = EMPTY_FILTER;
  protected readonly occupancyStates = OCCUPANCY_STATES;
  protected readonly cleanlinessStates = CLEANLINESS_STATES;
  protected readonly operationalStates = OPERATIONAL_STATES;
  protected readonly privacyStates = PRIVACY_STATES;

  protected readonly filter = signal<BoardFilter>(EMPTY_FILTER);
  protected readonly filtered = computed(() => isFiltered(this.filter()));
  protected readonly visible = computed(() => this.board.list().filter((room) => matchesFilter(room, this.filter())));
  protected readonly visibleCount = computed(() => this.visible().length);
  protected readonly floors = computed(() => floorsOf(this.visible()));
  protected readonly allFloors = computed(() => this.board.floors().filter((group) => group.floor !== null));

  protected readonly selectedId = signal<string | null>(null);
  protected readonly selectedRoom = computed(() => {
    const id = this.selectedId();
    return id ? (this.board.rooms()[id] ?? null) : null;
  });

  protected set<K extends keyof BoardFilter>(key: K, value: BoardFilter[K]): void {
    this.filter.update((filter) => ({ ...filter, [key]: value }));
  }

  protected select(roomId: string): void {
    this.selectedId.set(roomId);
  }
}
