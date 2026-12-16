import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  Api,
  AvailabilityResponse,
  AvailableRoomType,
  createReservation,
  RatePlanOffer,
  ReservationSource,
  searchAvailability,
} from '@hos/shared/api-client';
import { idempotent } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  IconComponent,
  MatButton,
  MatError,
  MatFormField,
  MatInput,
  MatLabel,
  MatOption,
  MatSelect,
} from '@hos/shared/ui';
import { problemCode } from '@hos/shared/util';
import { addDays } from '@hos/staff/data-access-front-desk';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { actionErrorKey } from '../shared/action-error';
import { FrontDeskActions } from '../shared/front-desk-actions';
import { FrontDeskFormat } from '../shared/front-desk-format';

type Step = 'dates' | 'room' | 'guest' | 'confirm';

interface Choice {
  readonly type: AvailableRoomType;
  readonly offer: RatePlanOffer;
}

const SOURCES: readonly ReservationSource[] = ['Phone', 'Direct', 'Ota'];

/**
 * New reservation wizard (task 1.13): dates and party → room type and rate (live availability, sold-out types shown
 * as such) → guest → confirm. The booking carries one idempotency key per confirmation (E5). When the last room was
 * just sold to someone else (F-4) the wizard says so and shows the alternatives for the same dates.
 */
@Component({
  selector: 'hos-new-reservation-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    TranslocoPipe,
    IconComponent,
    MatButton,
    MatFormField,
    MatLabel,
    MatInput,
    MatError,
    MatSelect,
    MatOption,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FrontDeskActions],
  host: { class: 'flex flex-col gap-4' },
  template: `
    <div class="flex flex-wrap items-center gap-3">
      <h1 class="m-0 flex-1 text-hos-xl font-semibold">{{ 'wizard.title' | transloco }}</h1>
      <a mat-button routerLink="/front-desk">{{ 'common.cancel' | transloco }}</a>
    </div>

    <ol class="m-0 flex list-none flex-wrap gap-2 p-0 text-hos-sm" [attr.aria-label]="'wizard.steps' | transloco">
      @for (item of steps; track item; let index = $index) {
        <li
          class="flex items-center gap-2 rounded-hos-pill border px-3 py-1"
          [class]="
            item === step() ? 'border-hos-border-strong font-semibold' : 'border-hos-border text-hos-text-secondary'
          "
          [attr.aria-current]="item === step() ? 'step' : null"
        >
          <span class="data-text">{{ index + 1 }}</span
          >{{ 'wizard.step.' + item | transloco }}
        </li>
      }
    </ol>

    <section class="rounded-hos-md border border-hos-border bg-hos-surface p-4">
      @switch (step()) {
        @case ('dates') {
          <form [formGroup]="dates" (ngSubmit)="search()" novalidate class="flex flex-col gap-3">
            <h2 class="m-0 text-hos-md font-semibold">{{ 'wizard.step.dates' | transloco }}</h2>
            <div class="grid gap-3 sm:grid-cols-4">
              <mat-form-field>
                <mat-label>{{ 'frontDesk.arrival' | transloco }}</mat-label>
                <input matInput type="date" formControlName="arrival" [min]="today()" required />
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.departure' | transloco }}</mat-label>
                <input matInput type="date" formControlName="departure" [min]="minDeparture()" required />
                @if (dates.hasError('order')) {
                  <mat-error>{{ 'wizard.departureAfterArrival' | transloco }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.adults' | transloco }}</mat-label>
                <input matInput type="number" min="1" max="6" formControlName="adults" required />
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.children' | transloco }}</mat-label>
                <input matInput type="number" min="0" max="6" formControlName="children" />
              </mat-form-field>
            </div>
            @if (datesInvalid()) {
              <p class="critical-status m-0 px-3 py-2 text-hos-sm" role="alert">
                {{ 'wizard.departureAfterArrival' | transloco }}
              </p>
            }
            <div class="flex justify-end">
              <button mat-flat-button type="submit" [disabled]="busy()">
                <hos-icon matButtonIcon name="search" size="sm" />{{ 'wizard.searchAvailability' | transloco }}
              </button>
            </div>
          </form>
        }
        @case ('room') {
          <div class="flex flex-col gap-3">
            <h2 class="m-0 text-hos-md font-semibold">{{ 'wizard.step.room' | transloco }}</h2>
            <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'wizard.stayLabel' | transloco: stayParams() }}</p>
            @if (justSold()) {
              <p
                class="warning-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm"
                role="alert"
                data-testid="just-sold"
              >
                <hos-icon name="warning" size="sm" variant="status" />{{ 'wizard.justSold' | transloco }}
              </p>
            }
            @for (type of availability()?.roomTypes ?? []; track type.roomTypeId) {
              <fieldset class="m-0 rounded-hos-sm border border-hos-border p-3" [attr.data-room-type]="type.code">
                <legend class="px-1 text-hos-sm">
                  <span class="data-text font-semibold">{{ type.code }}</span> · {{ type.name }}
                  @if (type.available === 0) {
                    <span class="status-inline ms-2 text-hos-danger"
                      ><hos-icon name="block" size="sm" variant="status" />{{
                        'availability.soldOut' | transloco
                      }}</span
                    >
                  } @else {
                    <span class="ms-2 text-hos-text-secondary">{{
                      'wizard.roomsLeft' | transloco: { count: type.available }
                    }}</span>
                  }
                </legend>
                @if (type.available > 0) {
                  <div class="flex flex-wrap gap-2">
                    @for (offer of type.ratePlans; track offer.ratePlanId) {
                      <button
                        mat-stroked-button
                        type="button"
                        [attr.aria-pressed]="
                          choice()?.offer?.ratePlanId === offer.ratePlanId &&
                          choice()?.type?.roomTypeId === type.roomTypeId
                        "
                        (click)="choose(type, offer)"
                      >
                        {{ offer.code }} · <span class="data-text">{{ format.money(offer.total) }}</span>
                      </button>
                    }
                  </div>
                }
              </fieldset>
            } @empty {
              <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'wizard.noRoomTypes' | transloco }}</p>
            }
            <div class="flex justify-between">
              <button mat-button type="button" (click)="step.set('dates')">{{ 'common.back' | transloco }}</button>
            </div>
          </div>
        }
        @case ('guest') {
          <form [formGroup]="guest" (ngSubmit)="toConfirm()" novalidate class="flex flex-col gap-3">
            <h2 class="m-0 text-hos-md font-semibold">{{ 'wizard.step.guest' | transloco }}</h2>
            <div class="grid gap-3 sm:grid-cols-2">
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.firstName' | transloco }}</mat-label>
                <input matInput formControlName="firstName" autocomplete="off" required />
                @if (guest.controls.firstName.hasError('required')) {
                  <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.lastName' | transloco }}</mat-label>
                <input matInput formControlName="lastName" autocomplete="off" required />
                @if (guest.controls.lastName.hasError('required')) {
                  <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.email' | transloco }}</mat-label>
                <input matInput type="email" formControlName="email" autocomplete="off" />
                @if (guest.controls.email.hasError('email')) {
                  <mat-error>{{ 'frontDesk.validation.email' | transloco }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.phone' | transloco }}</mat-label>
                <input matInput type="tel" formControlName="phone" autocomplete="off" />
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.language' | transloco }}</mat-label>
                <mat-select formControlName="language">
                  @for (language of languages; track language) {
                    <mat-option [value]="language">{{ 'frontDesk.languages.' + language | transloco }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.source' | transloco }}</mat-label>
                <mat-select formControlName="source">
                  @for (source of sources; track source) {
                    <mat-option [value]="source">{{ 'frontDesk.sources.' + source | transloco }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.eta' | transloco }}</mat-label>
                <input matInput type="time" formControlName="expectedArrivalTime" />
              </mat-form-field>
              <mat-form-field>
                <mat-label>{{ 'frontDesk.guestForm.notes' | transloco }}</mat-label>
                <input matInput formControlName="notes" />
              </mat-form-field>
            </div>
            <div class="flex justify-between">
              <button mat-button type="button" (click)="step.set('room')">{{ 'common.back' | transloco }}</button>
              <button mat-flat-button type="submit">{{ 'wizard.continue' | transloco }}</button>
            </div>
          </form>
        }
        @case ('confirm') {
          @if (choice(); as choice) {
            <div class="flex flex-col gap-3">
              <h2 class="m-0 text-hos-md font-semibold">{{ 'wizard.step.confirm' | transloco }}</h2>
              <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-hos-sm">
                <dt class="text-hos-text-muted">{{ 'frontDesk.guest' | transloco }}</dt>
                <dd class="m-0 font-medium">
                  {{ guest.controls.firstName.value }} {{ guest.controls.lastName.value }}
                </dd>
                <dt class="text-hos-text-muted">{{ 'frontDesk.stay' | transloco }}</dt>
                <dd class="m-0">{{ 'wizard.stayLabel' | transloco: stayParams() }}</dd>
                <dt class="text-hos-text-muted">{{ 'frontDesk.roomType' | transloco }}</dt>
                <dd class="m-0">
                  <span class="data-text">{{ choice.type.code }}</span> · {{ choice.type.name }}
                </dd>
                <dt class="text-hos-text-muted">{{ 'frontDesk.ratePlan' | transloco }}</dt>
                <dd class="m-0">{{ choice.offer.name }} ({{ choice.offer.cancellationPolicy.name }})</dd>
                <dt class="font-medium">{{ 'frontDesk.total' | transloco }}</dt>
                <dd class="data-text m-0 font-semibold" data-testid="wizard-total">
                  {{ format.money(choice.offer.total) }}
                </dd>
              </dl>
              @if (error()) {
                <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
                  <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
                </p>
              }
              <div class="flex justify-between">
                <button mat-button type="button" (click)="step.set('guest')">{{ 'common.back' | transloco }}</button>
                <button mat-flat-button type="button" [disabled]="busy()" (click)="book()">
                  {{ 'wizard.book' | transloco }}
                </button>
              </div>
            </div>
          }
        }
      }
    </section>
  `,
})
export class NewReservationPage {
  /** `?arrival=yyyy-mm-dd` from the availability calendar. */
  readonly arrival = input<string>();

  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly businessDay = inject(BusinessDayStore);
  private readonly actions = inject(FrontDeskActions);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly steps: readonly Step[] = ['dates', 'room', 'guest', 'confirm'];
  protected readonly languages = ['en', 'de', 'tr', 'ru', 'ar'];
  protected readonly sources = SOURCES;

  protected readonly step = signal<Step>('dates');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly availability = signal<AvailabilityResponse | null>(null);
  protected readonly choice = signal<Choice | null>(null);
  protected readonly justSold = signal(false);
  protected readonly datesInvalid = signal(false);
  /** One key per confirmation: a retry of the same booking is answered once. */
  private key = crypto.randomUUID();

  protected readonly today = computed(() => this.businessDay.date() ?? '');

  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly dates = this.fb.group({
    arrival: ['', Validators.required],
    departure: ['', Validators.required],
    adults: [2, [Validators.required, Validators.min(1)]],
    children: [0, [Validators.min(0)]],
  });
  protected readonly guest = this.fb.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', Validators.email],
    phone: [''],
    language: ['en'],
    source: ['Phone' as ReservationSource],
    expectedArrivalTime: [''],
    notes: [''],
  });

  protected readonly minDeparture = computed(() => (this.today() ? addDays(this.today(), 1) : ''));

  constructor() {
    effect(() => {
      const today = this.today();
      if (today && !this.dates.controls.arrival.value) {
        const arrival = this.arrival() && (this.arrival() as string) >= today ? (this.arrival() as string) : today;
        this.dates.patchValue({ arrival, departure: addDays(arrival, 1) });
      }
    });
  }

  protected stayParams(): Record<string, unknown> {
    const value = this.dates.getRawValue();
    return {
      from: this.format.date(value.arrival),
      to: this.format.date(value.departure),
      nights: this.format.nights(value.arrival, value.departure),
      guests: value.adults + value.children,
    };
  }

  protected async search(): Promise<void> {
    const value = this.dates.getRawValue();
    this.datesInvalid.set(!value.arrival || !value.departure || value.departure <= value.arrival);
    if (this.dates.invalid || this.datesInvalid()) {
      this.dates.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      this.availability.set(
        await this.api.invoke(searchAvailability, {
          arrival: value.arrival,
          departure: value.departure,
          adults: value.adults,
          children: value.children,
        }),
      );
      this.choice.set(null);
      this.justSold.set(false);
      this.step.set('room');
    } catch (error) {
      this.error.set(actionErrorKey(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected choose(type: AvailableRoomType, offer: RatePlanOffer): void {
    this.choice.set({ type, offer });
    this.key = crypto.randomUUID();
    this.step.set('guest');
  }

  protected toConfirm(): void {
    if (this.guest.invalid) {
      this.guest.markAllAsTouched();
      return;
    }
    this.error.set(null);
    this.step.set('confirm');
  }

  protected async book(): Promise<void> {
    const choice = this.choice();
    if (!choice) {
      return;
    }
    const value = this.dates.getRawValue();
    const guest = this.guest.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    try {
      const reservation = await this.api.invoke(
        createReservation,
        {
          body: {
            arrival: value.arrival,
            departure: value.departure,
            source: guest.source,
            booker: {
              firstName: guest.firstName.trim(),
              lastName: guest.lastName.trim(),
              email: guest.email.trim() || null,
              phone: guest.phone.trim() || null,
              language: guest.language,
              vipLevel: 0,
            },
            notes: guest.notes.trim() || null,
            expectedArrivalTime: guest.expectedArrivalTime || null,
            lines: [
              {
                roomTypeId: choice.type.roomTypeId,
                ratePlanId: choice.offer.ratePlanId,
                adults: value.adults,
                children: value.children,
              },
            ],
          },
        },
        idempotent(this.key),
      );
      this.actions.done('wizard.booked', { number: reservation.confirmationNumber });
      await this.router.navigate(['/reservations', reservation.id]);
    } catch (error) {
      if (problemCode(error) === 'reservations.no_availability') {
        // F-4: someone else took the last room; show what is still free for the same dates.
        await this.search();
        this.justSold.set(true);
      } else {
        this.error.set(actionErrorKey(error));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
