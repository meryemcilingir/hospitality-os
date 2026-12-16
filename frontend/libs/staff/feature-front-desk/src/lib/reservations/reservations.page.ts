import { ChangeDetectionStrategy, Component, computed, effect, inject, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, listReservations } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, LoadErrorComponent, MatButton, MatFormField, MatInput, MatLabel } from '@hos/shared/ui';
import { addDays, guestName } from '@hos/staff/data-access-front-desk';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { FrontDeskFormat } from '../shared/front-desk-format';

/** Days of arrivals the list shows at once (the API allows up to 62). */
const RANGE_DAYS = 14;

/**
 * Reservations by arrival date (task 1.13): two weeks from a chosen day, filtered on the screen by guest name or
 * confirmation number. Opens the reservation detail.
 */
@Component({
  selector: 'hos-reservations-page',
  imports: [
    FormsModule,
    RouterLink,
    TranslocoPipe,
    IconComponent,
    LoadErrorComponent,
    MatButton,
    MatFormField,
    MatLabel,
    MatInput,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
  template: `
    <div class="flex flex-wrap items-center gap-3">
      <h1 class="m-0 flex-1 text-hos-xl font-semibold">{{ 'reservations.title' | transloco }}</h1>
      <a mat-flat-button routerLink="/reservations/new"
        ><hos-icon matButtonIcon name="add" size="sm" />{{ 'frontDesk.newReservation' | transloco }}</a
      >
    </div>
    <div class="flex flex-wrap gap-3">
      <mat-form-field>
        <mat-label>{{ 'reservations.arrivingFrom' | transloco }}</mat-label>
        <input matInput type="date" [ngModel]="from()" (ngModelChange)="from.set($event)" />
      </mat-form-field>
      <mat-form-field class="min-w-64 flex-1">
        <mat-label>{{ 'reservations.search' | transloco }}</mat-label>
        <input matInput type="search" [ngModel]="query()" (ngModelChange)="query.set($event)" autocomplete="off" />
      </mat-form-field>
    </div>

    @if (list.error() || (businessDay.failed() && !from())) {
      <hos-load-error [message]="'reservations.loadFailed' | transloco" (retry)="retry()" />
    } @else if (list.hasValue()) {
      @if (rows().length) {
        <div class="overflow-x-auto rounded-hos-md border border-hos-border bg-hos-surface">
          <table class="w-full text-hos-sm">
            <thead>
              <tr class="text-hos-text-muted">
                <th scope="col" class="px-3 py-2 text-start font-medium">{{ 'frontDesk.arrival' | transloco }}</th>
                <th scope="col" class="px-3 py-2 text-start font-medium">{{ 'frontDesk.guest' | transloco }}</th>
                <th scope="col" class="px-3 py-2 text-start font-medium">
                  {{ 'reservation.confirmation' | transloco }}
                </th>
                <th scope="col" class="px-3 py-2 text-start font-medium">{{ 'frontDesk.roomType' | transloco }}</th>
                <th scope="col" class="px-3 py-2 text-start font-medium">
                  {{ 'reservation.statusLabel' | transloco }}
                </th>
                <th scope="col" class="px-3 py-2 text-end font-medium">{{ 'frontDesk.total' | transloco }}</th>
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.id) {
                <tr class="border-t border-hos-divider">
                  <td class="data-text px-3 py-2">{{ format.date(row.arrival) }}</td>
                  <td class="px-3 py-2">
                    <a [routerLink]="['/reservations', row.id]" class="font-medium hover:underline">{{ row.guest }}</a>
                  </td>
                  <td class="data-text px-3 py-2">{{ row.confirmationNumber }}</td>
                  <td class="data-text px-3 py-2">{{ row.types }}</td>
                  <td class="px-3 py-2">{{ 'reservation.status.' + row.status | transloco }}</td>
                  <td class="data-text px-3 py-2 text-end">{{ format.money(row.total) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'reservations.empty' | transloco }}</p>
      }
    } @else {
      <div
        class="h-48 animate-pulse rounded-hos-md bg-hos-skeleton motion-reduce:animate-none"
        role="status"
        [attr.aria-label]="'common.loading' | transloco"
      ></div>
    }
  `,
})
export class ReservationsPage {
  private readonly api = inject(Api);
  protected readonly businessDay = inject(BusinessDayStore);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly from = signal('');
  protected readonly query = signal('');

  protected readonly list = resource({
    params: () => (this.from() ? this.from() : undefined),
    loader: ({ params }) =>
      this.api.invoke(listReservations, { arrivalFrom: params, arrivalTo: addDays(params, RANGE_DAYS - 1) }),
  });

  protected readonly rows = computed(() => {
    const query = this.query().trim().toLocaleLowerCase();
    return (this.list.hasValue() ? this.list.value() : [])
      .map((reservation) => ({
        id: reservation.id,
        arrival: reservation.arrival,
        guest: guestName(reservation.booker),
        confirmationNumber: reservation.confirmationNumber,
        types: reservation.lines.map((line) => line.roomTypeCode).join(', '),
        status: reservation.status,
        total: reservation.total,
      }))
      .filter(
        (row) =>
          !query ||
          row.guest.toLocaleLowerCase().includes(query) ||
          row.confirmationNumber.toLowerCase().includes(query),
      );
  });

  protected retry(): void {
    if (this.from()) {
      this.list.reload();
    } else {
      void this.businessDay.load();
    }
  }

  constructor() {
    effect(() => {
      const today = this.businessDay.date();
      if (today && !this.from()) {
        this.from.set(today);
      }
    });
  }
}
