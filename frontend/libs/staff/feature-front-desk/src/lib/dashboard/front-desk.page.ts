import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import { EmptyStateComponent, IconComponent, MatButton } from '@hos/shared/ui';
import { ArrivalItem, FrontDeskStore, InHouseItem } from '@hos/staff/data-access-front-desk';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { FrontDeskActions } from '../shared/front-desk-actions';
import { FrontDeskFormat } from '../shared/front-desk-format';
import { FrontDeskPermissions } from '../shared/permissions';

/**
 * Front desk dashboard (task 1.13, apps-pages-and-flows.md): today's arrivals — also those still without a room —,
 * departures, guests in house, conflicts and rooms ready to sell, with the day's actions (check-in, check-out, walk-in,
 * new reservation). Lists update live through the board and the timeline.
 */
@Component({
  selector: 'hos-front-desk-page',
  imports: [RouterLink, TranslocoPipe, MatButton, IconComponent, EmptyStateComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FrontDeskActions],
  host: { class: 'flex flex-col gap-4' },
  template: `
    <div class="flex flex-wrap items-center gap-3">
      <h1 class="m-0 flex-1 text-hos-xl font-semibold">{{ 'frontDesk.title' | transloco }}</h1>
      @if (can(permissions.checkIn)) {
        <button mat-stroked-button type="button" (click)="walkIn()">
          <hos-icon name="directions_walk" size="sm" />{{ 'frontDesk.walkIn.action' | transloco }}
        </button>
      }
      @if (can(permissions.create)) {
        <a mat-flat-button routerLink="/reservations/new">
          <hos-icon name="add" size="sm" />{{ 'frontDesk.newReservation' | transloco }}
        </a>
      }
    </div>

    @switch (store.status()) {
      @case ('error') {
        <div class="critical-status flex items-center gap-3 px-4 py-3 text-hos-sm" role="alert">
          <hos-icon name="error" size="sm" variant="critical" />
          <span class="flex-1">{{ 'frontDesk.loadFailed' | transloco }}</span>
          <button mat-button type="button" (click)="reload()">{{ 'common.retry' | transloco }}</button>
        </div>
      }
      @case ('ready') {
        <dl
          class="m-0 grid grid-cols-2 rounded-hos-md border border-hos-border bg-hos-surface sm:grid-cols-4"
          data-testid="front-desk-counts"
        >
          <div class="px-5 py-4">
            <dt class="text-hos-sm text-hos-text-secondary">{{ 'frontDesk.counts.arrivals' | transloco }}</dt>
            <dd class="data-text m-0 text-hos-2xl font-semibold">{{ store.arrivals().length }}</dd>
          </div>
          <div class="px-5 py-4">
            <dt class="text-hos-sm text-hos-text-secondary">{{ 'frontDesk.counts.departures' | transloco }}</dt>
            <dd class="data-text m-0 text-hos-2xl font-semibold">{{ store.departures().length }}</dd>
          </div>
          <div class="px-5 py-4">
            <dt class="text-hos-sm text-hos-text-secondary">{{ 'frontDesk.counts.inHouse' | transloco }}</dt>
            <dd class="data-text m-0 text-hos-2xl font-semibold">{{ store.inHouse().length }}</dd>
          </div>
          <div class="px-5 py-4">
            <dt class="text-hos-sm text-hos-text-secondary">{{ 'frontDesk.counts.ready' | transloco }}</dt>
            <dd class="data-text m-0 text-hos-2xl font-semibold">{{ store.readyRooms().length }}</dd>
          </div>
        </dl>

        <div class="grid gap-4 xl:grid-cols-2">
          <section class="card" aria-labelledby="arrivals-heading" data-testid="arrivals">
            <h2 id="arrivals-heading" class="card-title">
              <hos-icon name="login" size="sm" />{{ 'frontDesk.arrivals.title' | transloco }}
              @if (store.unassignedArrivals()) {
                <span class="status-inline ms-auto font-normal text-hos-text-secondary">
                  {{ 'frontDesk.arrivals.unassigned' | transloco: { count: store.unassignedArrivals() } }}
                </span>
              }
            </h2>
            @if (store.arrivals().length) {
              <div class="overflow-x-auto">
                <table class="w-full text-hos-sm">
                  <thead>
                    <tr class="text-start text-hos-text-muted">
                      <th scope="col" class="py-2 pe-3 text-start font-medium">{{ 'frontDesk.eta' | transloco }}</th>
                      <th scope="col" class="py-2 pe-3 text-start font-medium">{{ 'frontDesk.guest' | transloco }}</th>
                      <th scope="col" class="py-2 pe-3 text-start font-medium">{{ 'frontDesk.room' | transloco }}</th>
                      <th scope="col" class="py-2 pe-3 text-start font-medium">{{ 'frontDesk.nights' | transloco }}</th>
                      <th scope="col" class="py-2 text-end font-medium">
                        <span class="sr-only">{{ 'frontDesk.actions' | transloco }}</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (arrival of store.arrivals(); track arrival.lineId) {
                      <tr class="border-t border-hos-divider" [attr.data-reservation]="arrival.confirmationNumber">
                        <td class="data-text py-2 pe-3">{{ arrival.expectedArrival ?? '—' }}</td>
                        <td class="py-2 pe-3">
                          <a
                            [routerLink]="['/reservations', arrival.reservationId]"
                            class="font-medium hover:underline"
                            >{{ arrival.guest }}</a
                          >
                          @if (arrival.vip) {
                            <span class="status-inline ms-1 text-hos-text-secondary"
                              ><hos-icon name="star" size="sm" variant="status" />{{
                                'board.flags.vip' | transloco
                              }}</span
                            >
                          }
                        </td>
                        <td class="py-2 pe-3">
                          @if (arrival.roomNumber) {
                            <span class="data-text">{{ arrival.roomNumber }}</span>
                            <span class="text-hos-text-muted"> · {{ arrival.roomTypeCode }}</span>
                          } @else {
                            <span class="status-inline text-hos-warning"
                              ><hos-icon name="key" size="sm" variant="status" />{{
                                'frontDesk.arrivals.noRoom' | transloco: { type: arrival.roomTypeCode }
                              }}</span
                            >
                          }
                        </td>
                        <td class="data-text py-2 pe-3">{{ arrival.nights }}</td>
                        <td class="py-2 text-end">
                          @if (!arrival.roomNumber) {
                            <a mat-button [routerLink]="['/reservations', arrival.reservationId]">{{
                              'frontDesk.assignRoom' | transloco
                            }}</a>
                          } @else if (can(permissions.checkIn)) {
                            <button mat-button type="button" (click)="checkIn(arrival)">
                              {{ 'frontDesk.checkIn.action' | transloco }}
                            </button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <p class="m-0 py-3 text-hos-sm text-hos-text-secondary">{{ 'frontDesk.arrivals.empty' | transloco }}</p>
            }
          </section>

          <section class="card" aria-labelledby="departures-heading" data-testid="departures">
            <h2 id="departures-heading" class="card-title">
              <hos-icon name="logout" size="sm" />{{ 'frontDesk.departures.title' | transloco }}
            </h2>
            @if (store.departures().length) {
              <ul class="m-0 list-none p-0">
                @for (stay of store.departures(); track stay.stayId) {
                  <li class="flex items-center gap-3 border-t border-hos-divider py-2 text-hos-sm first:border-t-0">
                    <span class="data-text w-12 shrink-0">{{ stay.roomNumber }}</span>
                    <a [routerLink]="['/stays', stay.stayId]" class="flex-1 font-medium hover:underline">{{
                      stay.guest
                    }}</a>
                    @if (can(permissions.checkOut)) {
                      <button mat-button type="button" (click)="checkOut(stay)">
                        {{ 'frontDesk.checkOut.action' | transloco }}
                      </button>
                    }
                  </li>
                }
              </ul>
            } @else {
              <p class="m-0 py-3 text-hos-sm text-hos-text-secondary">{{ 'frontDesk.departures.empty' | transloco }}</p>
            }
          </section>

          <section class="card" aria-labelledby="conflicts-heading" data-testid="conflicts">
            <h2 id="conflicts-heading" class="card-title">
              <hos-icon name="warning" size="sm" />{{ 'frontDesk.conflicts.title' | transloco }}
            </h2>
            @if (store.conflicts().length) {
              <ul class="m-0 list-none p-0">
                @for (conflict of store.conflicts(); track conflict.reservationId + conflict.roomNumber) {
                  <li
                    class="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-hos-divider py-2 text-hos-sm first:border-t-0"
                  >
                    <span class="critical-status status-inline px-2 py-0.5"
                      ><hos-icon name="block" size="sm" variant="critical" />{{
                        'board.operational.' + conflict.blockedBy | transloco
                      }}</span
                    >
                    <span class="data-text">{{ conflict.roomNumber }}</span>
                    <a
                      [routerLink]="['/reservations', conflict.reservationId]"
                      class="flex-1 font-medium hover:underline"
                      >{{ conflict.guest }}</a
                    >
                    <span class="data-text text-hos-text-secondary">{{ format.date(conflict.arrival) }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="m-0 py-3 text-hos-sm text-hos-text-secondary">{{ 'frontDesk.conflicts.empty' | transloco }}</p>
            }
          </section>

          <section class="card" aria-labelledby="ready-heading" data-testid="ready-rooms">
            <h2 id="ready-heading" class="card-title">
              <hos-icon name="verified" size="sm" />{{ 'frontDesk.ready.title' | transloco }}
            </h2>
            @if (store.readyRooms().length) {
              <ul class="m-0 flex list-none flex-wrap gap-2 p-0">
                @for (room of store.readyRooms(); track room.roomId) {
                  <li class="rounded-hos-sm border border-hos-border px-2 py-1 text-hos-sm">
                    <span class="data-text font-medium">{{ room.number }}</span>
                    <span class="text-hos-text-muted"> · {{ room.roomTypeCode }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="m-0 py-3 text-hos-sm text-hos-text-secondary">{{ 'frontDesk.ready.empty' | transloco }}</p>
            }
          </section>

          <section class="card xl:col-span-2" aria-labelledby="in-house-heading" data-testid="in-house">
            <h2 id="in-house-heading" class="card-title">
              <hos-icon name="person" size="sm" />{{ 'frontDesk.inHouse.title' | transloco }}
            </h2>
            @if (store.inHouse().length) {
              <ul class="m-0 grid list-none gap-x-6 p-0 sm:grid-cols-2 lg:grid-cols-3">
                @for (stay of store.inHouse(); track stay.stayId) {
                  <li class="flex items-center gap-3 border-t border-hos-divider py-2 text-hos-sm">
                    <span class="data-text w-12 shrink-0">{{ stay.roomNumber }}</span>
                    <a
                      [routerLink]="['/stays', stay.stayId]"
                      class="min-w-0 flex-1 truncate font-medium hover:underline"
                      >{{ stay.guest }}</a
                    >
                    <span class="data-text shrink-0 text-hos-text-secondary">{{ format.date(stay.departure) }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="m-0 py-3 text-hos-sm text-hos-text-secondary">{{ 'frontDesk.inHouse.empty' | transloco }}</p>
            }
          </section>
        </div>
      }
      @default {
        <div class="flex flex-col gap-4" role="status" [attr.aria-label]="'common.loading' | transloco">
          <div class="h-24 animate-pulse rounded-hos-md bg-hos-skeleton motion-reduce:animate-none"></div>
          <div class="h-72 animate-pulse rounded-hos-md bg-hos-skeleton motion-reduce:animate-none"></div>
        </div>
      }
    }

    @if (!hasProperty()) {
      <hos-empty-state
        icon="apartment"
        [title]="'commandCenter.noProperty.title' | transloco"
        [description]="'commandCenter.noProperty.description' | transloco"
      />
    }
  `,
  styles: `
    .card {
      border-radius: var(--radius-md);
      border: 1px solid var(--color-border);
      background: var(--color-surface);
      padding: var(--space-4);
    }
    .card-title {
      margin: 0 0 var(--space-2);
      display: flex;
      align-items: center;
      gap: var(--space-2);
      font-size: var(--text-md);
      line-height: var(--leading-md);
      font-weight: 600;
    }
  `,
})
export class FrontDeskPage {
  protected readonly store = inject(FrontDeskStore);
  private readonly businessDay = inject(BusinessDayStore);
  private readonly auth = inject(AuthStore);
  private readonly actions = inject(FrontDeskActions);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly permissions = FrontDeskPermissions;
  protected readonly hasProperty = computed(() => this.auth.currentProperty() !== null);

  protected can(permission: string): boolean {
    return this.auth.permissionSet().has(permission);
  }

  protected reload(): void {
    const date = this.businessDay.date();
    if (date) {
      void this.store.load(date);
    }
  }

  protected walkIn(): void {
    void this.actions.walkIn(this.store, this.businessDay);
  }

  protected checkIn(arrival: ArrivalItem): void {
    void this.actions.checkIn(
      {
        reservationId: arrival.reservationId,
        lineId: arrival.lineId,
        guest: arrival.guest,
        roomNumber: arrival.roomNumber,
        nights: arrival.nights,
      },
      this.store,
      this.businessDay,
    );
  }

  protected checkOut(stay: InHouseItem): void {
    void this.actions.checkOut(
      { stayId: stay.stayId, guest: stay.guest, roomNumber: stay.roomNumber },
      this.store,
      this.businessDay,
    );
  }
}
