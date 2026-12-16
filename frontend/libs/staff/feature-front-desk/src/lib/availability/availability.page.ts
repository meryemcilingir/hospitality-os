import { ChangeDetectionStrategy, Component, computed, effect, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, getRoomTypeInventory } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, LoadErrorComponent, MatButton, MatIconButton } from '@hos/shared/ui';
import { addDays } from '@hos/staff/data-access-front-desk';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { FrontDeskFormat } from '../shared/front-desk-format';

/** Days shown at once (two weeks). */
export const CALENDAR_DAYS = 14;

/**
 * Availability calendar (task 1.13): room types × the next 14 nights with the rooms still sellable and the best
 * available rate. Sold-out nights say so in words, not only by colour. A night opens the reservation wizard for it.
 */
@Component({
  selector: 'hos-availability-page',
  imports: [RouterLink, TranslocoPipe, IconComponent, LoadErrorComponent, MatButton, MatIconButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
  template: `
    <div class="flex flex-wrap items-center gap-3">
      <h1 class="m-0 flex-1 text-hos-xl font-semibold">{{ 'availability.title' | transloco }}</h1>
      <div class="flex items-center gap-1">
        <button
          mat-icon-button
          type="button"
          [disabled]="!canGoBack()"
          [attr.aria-label]="'availability.previous' | transloco"
          (click)="shift(-calendarDays)"
        >
          <hos-icon name="chevron_left" />
        </button>
        @if (from()) {
          <span class="data-text text-hos-sm" data-testid="availability-range"
            >{{ format.date(from()) }} – {{ format.date(to()) }}</span
          >
        }
        <button
          mat-icon-button
          type="button"
          [attr.aria-label]="'availability.next' | transloco"
          (click)="shift(calendarDays)"
        >
          <hos-icon name="chevron_right" />
        </button>
      </div>
      <a mat-flat-button routerLink="/reservations/new"
        ><hos-icon matButtonIcon name="add" size="sm" />{{ 'frontDesk.newReservation' | transloco }}</a
      >
    </div>

    @if (inventory.error() || (businessDay.failed() && !from())) {
      <hos-load-error [message]="'availability.loadFailed' | transloco" (retry)="retry()" />
    } @else if (inventory.hasValue()) {
      <div class="overflow-x-auto rounded-hos-md border border-hos-border bg-hos-surface">
        <table class="w-full border-collapse text-hos-sm" data-testid="availability-grid">
          <caption class="sr-only">
            {{
              'availability.caption' | transloco
            }}
          </caption>
          <thead>
            <tr>
              <th
                scope="col"
                class="sticky start-0 bg-hos-surface px-3 py-2 text-start font-medium text-hos-text-muted"
              >
                {{ 'frontDesk.roomType' | transloco }}
              </th>
              @for (day of days(); track day) {
                <th scope="col" class="px-2 py-2 text-center font-medium text-hos-text-muted">
                  <span class="block text-hos-xs">{{ format.date(day, { weekday: true, year: false }) }}</span>
                </th>
              }
            </tr>
          </thead>
          <tbody>
            @for (type of inventory.value().roomTypes; track type.roomTypeId) {
              <tr class="border-t border-hos-divider">
                <th scope="row" class="sticky start-0 bg-hos-surface px-3 py-2 text-start font-medium">
                  <span class="data-text">{{ type.code }}</span>
                  <span class="block text-hos-xs font-normal text-hos-text-secondary">{{ type.name }}</span>
                </th>
                @for (night of type.nights; track night.date) {
                  <td class="px-1 py-1 text-center">
                    <a
                      class="flex min-h-11 min-w-16 flex-col items-center justify-center rounded-hos-sm px-1 py-1 hover:bg-hos-surface-hover"
                      [class.sold-out]="night.available === 0"
                      [routerLink]="['/reservations/new']"
                      [queryParams]="{ arrival: night.date }"
                      [attr.data-testid]="'cell-' + type.code + '-' + night.date"
                    >
                      <span class="sr-only">{{ type.code }}, {{ format.date(night.date) }}:</span>
                      @if (night.available === 0) {
                        <span class="text-hos-xs font-medium">{{ 'availability.soldOut' | transloco }}</span>
                      } @else {
                        <span class="data-text font-semibold"
                          >{{ night.available
                          }}<span class="sr-only"> {{ 'availability.roomsLeft' | transloco }}</span></span
                        >
                      }
                      <span class="data-text text-hos-xs text-hos-text-secondary">{{
                        format.money(night.baseRate)
                      }}</span>
                    </a>
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>
      <p class="m-0 text-hos-xs text-hos-text-secondary">{{ 'availability.legend' | transloco }}</p>
    } @else {
      <div
        class="h-72 animate-pulse rounded-hos-md bg-hos-skeleton motion-reduce:animate-none"
        role="status"
        [attr.aria-label]="'common.loading' | transloco"
      ></div>
    }
  `,
  styles: `
    .sold-out {
      background: var(--color-danger-bg);
      color: var(--color-danger);
    }
  `,
})
export class AvailabilityPage {
  private readonly api = inject(Api);
  protected readonly businessDay = inject(BusinessDayStore);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly calendarDays = CALENDAR_DAYS;

  protected readonly from = signal<string>('');
  protected readonly to = computed(() => (this.from() ? addDays(this.from(), CALENDAR_DAYS - 1) : ''));
  protected readonly canGoBack = computed(
    () => !!this.businessDay.date() && this.from() > (this.businessDay.date() as string),
  );
  protected readonly days = computed(() =>
    this.from() ? Array.from({ length: CALENDAR_DAYS }, (_, index) => addDays(this.from(), index)) : [],
  );

  protected readonly inventory = resource({
    params: () => (this.from() ? { from: this.from(), to: this.to() } : undefined),
    loader: ({ params }) => this.api.invoke(getRoomTypeInventory, params),
  });

  constructor() {
    // Starts at the business date once it is known.
    effect(() => {
      const today = this.businessDay.date();
      if (today && !this.from()) {
        this.from.set(today);
      }
    });
  }

  protected retry(): void {
    if (this.from()) {
      this.inventory.reload();
    } else {
      void this.businessDay.load();
    }
  }

  protected shift(days: number): void {
    const today = this.businessDay.date() ?? this.from();
    const next = addDays(this.from(), days);
    this.from.set(next < today ? today : next);
  }
}
