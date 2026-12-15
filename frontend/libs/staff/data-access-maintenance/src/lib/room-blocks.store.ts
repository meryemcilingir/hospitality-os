import { computed, effect, inject, untracked } from '@angular/core';
import {
  Api,
  listOperationalPeriods,
  listRoomConflicts,
  OperationalPeriodResponse,
  returnRoomToService,
  RoomConflictResponse,
  StartOperationalPeriod,
  startOperationalPeriod,
} from '@hos/shared/api-client';
import { AuthStore, idempotent } from '@hos/shared/auth';
import { RealtimeConnection } from '@hos/shared/realtime';
import { RoomBoardStore } from '@hos/staff/data-access-operations';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { blockRows, LoadStatus, RELOAD_DEBOUNCE_MS, ROOMS_SET_OOO, WORK_ORDERS_CHANGED } from './maintenance-model';

interface RoomBlocksState {
  readonly status: LoadStatus;
  readonly periods: readonly OperationalPeriodResponse[];
  /** Reservations whose room is blocked (M2), from Reservations; no guest data. */
  readonly conflicts: readonly RoomConflictResponse[];
  readonly busyId: string | null;
}

const initialState: RoomBlocksState = { status: 'idle', periods: [], conflicts: [], busyId: null };

/**
 * Out-of-order / out-of-service management (task 2.4): current and future periods with the reservations they affect,
 * the "work done — return to service?" and "out of service for long" signals (2.7), start a period, return a room.
 * Conflicts appear when Reservations has processed the block, so the list also follows the board (a room's flag) and
 * the department hint. Provided by the page.
 */
export const RoomBlocksStore = signalStore(
  withState(initialState),
  withComputed((store) => ({
    rows: computed(() => blockRows(store.periods(), store.conflicts())),
  })),
  withMethods((store, api = inject(Api)) => {
    let generation = 0;
    const load = async (): Promise<void> => {
      const current = ++generation;
      patchState(store, { status: store.status() === 'ready' ? 'ready' : 'loading' });
      try {
        const [periods, conflicts] = await Promise.all([
          api.invoke(listOperationalPeriods),
          api.invoke(listRoomConflicts),
        ]);
        if (current === generation) {
          patchState(store, { status: 'ready', periods, conflicts });
        }
      } catch {
        if (current === generation) {
          patchState(store, { status: store.status() === 'ready' ? 'ready' : 'error' });
        }
      }
    };
    return {
      load,
      async start(body: StartOperationalPeriod, key: string): Promise<void> {
        await api.invoke(startOperationalPeriod, { body }, idempotent(key));
        await load();
      },
      async returnToService(periodId: string): Promise<void> {
        patchState(store, { busyId: periodId });
        try {
          await api.invoke(returnRoomToService, { id: periodId });
        } finally {
          patchState(store, { busyId: null });
          await load();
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
    const board = inject(RoomBoardStore);
    const allowed = computed(() => auth.currentProperty() !== null && auth.permissionSet().has(ROOMS_SET_OOO));
    const subscriptions: (() => void)[] = [];
    let timer: ReturnType<typeof setTimeout> | undefined;
    const reloadSoon = () => {
      clearTimeout(timer);
      timer = setTimeout(() => allowed() && void store.load(), RELOAD_DEBOUNCE_MS);
    };
    return {
      onInit() {
        subscriptions.push(realtime.onMessage(WORK_ORDERS_CHANGED, reloadSoon), realtime.onReconnected(reloadSoon));
        effect(() => {
          auth.contextKey();
          const permitted = allowed();
          untracked(() => (permitted ? void store.load() : store.reset()));
        });
        // Conflicts and reassignments show on the board (its sequence moves): refresh the affected reservations.
        effect(() => {
          board.sequence();
          untracked(() => store.status() === 'ready' && reloadSoon());
        });
      },
      onDestroy() {
        clearTimeout(timer);
        subscriptions.forEach((unsubscribe) => unsubscribe());
      },
    };
  }),
);
