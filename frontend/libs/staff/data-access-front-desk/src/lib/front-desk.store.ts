import { computed, effect, inject, untracked } from '@angular/core';
import { Api, listInHouseStays, listReservations, ReservationResponse, StayResponse } from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection } from '@hos/shared/realtime';
import { BusinessDayStore, RoomBoardStore, TimelineStore } from '@hos/staff/data-access-operations';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { addDays, arrivalsOf, conflictsOf, inHouseOf, readyRooms } from './front-desk-model';

/** Lists of the front desk need `reservations.view` (arrivals, stays, guests). */
export const FRONT_DESK_PERMISSION = 'reservations.view';

/** How far ahead the dashboard looks for conflicts (assigned rooms out of order or out of service). */
export const CONFLICT_DAYS = 14;

/** How far back in-house reservations are loaded: guests still in after their departure date (overstays). */
export const OVERSTAY_DAYS = 7;

/** Changes reach the lists through the board and the timeline; several in a row are loaded once. */
const RELOAD_DEBOUNCE_MS = 400;

type LoadStatus = 'idle' | 'loading' | 'ready' | 'error';

interface FrontDeskState {
  readonly status: LoadStatus;
  /** The business date the lists were loaded for. */
  readonly date: string | null;
  /** Confirmed reservations arriving from the business date on (`CONFLICT_DAYS` days). */
  readonly upcoming: readonly ReservationResponse[];
  /** In-house reservations (their guests and nightly prices). */
  readonly inHouseReservations: readonly ReservationResponse[];
  readonly stays: readonly StayResponse[];
}

const initialState: FrontDeskState = { status: 'idle', date: null, upcoming: [], inHouseReservations: [], stays: [] };

/**
 * The front desk's day (task 1.13): today's arrivals — with and without a room —, departures, in-house guests,
 * conflicts and ready rooms. Provided by the shell layout next to the board; reloads when the business date changes,
 * when the board or the timeline report a change (debounced), after a reconnect, and after the front desk's own actions.
 */
export const FrontDeskStore = signalStore(
  withState(initialState),
  withComputed((store, board = inject(RoomBoardStore)) => ({
    arrivals: computed(() => (store.date() ? arrivalsOf(store.upcoming(), store.date() as string) : [])),
    departures: computed(() =>
      store.date() ? inHouseOf(store.stays(), store.inHouseReservations(), store.date() as string) : [],
    ),
    inHouse: computed(() => inHouseOf(store.stays(), store.inHouseReservations())),
    conflicts: computed(() => conflictsOf(store.upcoming())),
    readyRooms: computed(() => readyRooms(board.list())),
  })),
  withComputed((store) => ({
    unassignedArrivals: computed(() => store.arrivals().filter((arrival) => arrival.roomId === null).length),
  })),
  withMethods((store, api = inject(Api)) => {
    let generation = 0;
    return {
      async load(date: string): Promise<void> {
        const current = ++generation;
        patchState(store, { status: store.status() === 'ready' && store.date() === date ? 'ready' : 'loading' });
        try {
          const [upcoming, inHouseReservations, stays] = await Promise.all([
            api.invoke(listReservations, {
              arrivalFrom: date,
              arrivalTo: addDays(date, CONFLICT_DAYS),
              status: 'Confirmed',
            }),
            // In-house guests, also those whose departure date has passed (still in after the night audit): their
            // names would be missing from the lists otherwise. The API allows 62 days per range.
            api.invoke(listReservations, {
              departureFrom: addDays(date, -OVERSTAY_DAYS),
              departureTo: addDays(date, 61 - OVERSTAY_DAYS),
              status: 'InHouse',
            }),
            api.invoke(listInHouseStays),
          ]);
          if (current === generation) {
            patchState(store, { status: 'ready', date, upcoming, inHouseReservations, stays });
          }
        } catch {
          if (current === generation) {
            patchState(store, { status: store.status() === 'ready' ? 'ready' : 'error' });
          }
        }
      },
      reset(): void {
        generation++;
        patchState(store, initialState);
      },
    };
  }),
  withHooks((store) => {
    const auth = inject(AuthStore);
    const realtime = inject(RealtimeConnection);
    const businessDay = inject(BusinessDayStore);
    const board = inject(RoomBoardStore);
    const timeline = inject(TimelineStore);
    const allowed = computed(() => auth.currentProperty() !== null && auth.permissionSet().has(FRONT_DESK_PERMISSION));
    let timer: ReturnType<typeof setTimeout> | undefined;
    let unsubscribe: (() => void) | undefined;

    const reloadSoon = () => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        const date = businessDay.date();
        if (allowed() && date) {
          void store.load(date);
        }
      }, RELOAD_DEBOUNCE_MS);
    };

    return {
      onInit() {
        unsubscribe = realtime.onReconnected(reloadSoon);

        effect(() => {
          auth.contextKey();
          const date = businessDay.date();
          const permitted = allowed();
          untracked(() => {
            if (!permitted) {
              store.reset();
            } else if (date) {
              void store.load(date);
            }
          });
        });

        // Something changed in the hotel (another workstation, a consumer): refresh the lists.
        effect(() => {
          board.sequence();
          timeline.entries();
          untracked(() => {
            if (store.status() === 'ready') {
              reloadSoon();
            }
          });
        });
      },
      onDestroy() {
        clearTimeout(timer);
        unsubscribe?.();
      },
    };
  }),
);
