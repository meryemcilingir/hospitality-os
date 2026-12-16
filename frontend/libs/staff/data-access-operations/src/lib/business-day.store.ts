import { computed, effect, inject, untracked } from '@angular/core';
import { Api, getBusinessDay } from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection } from '@hos/shared/realtime';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { TIMELINE_ENTRY_ADDED } from './timeline.store';

/** `GET /api/business-day` needs `reservations.view` (FrontDesk owns the business date). */
export const BUSINESS_DAY_PERMISSION = 'reservations.view';

/** The business date only moves with the night audit; a slow poll covers users who do not receive the timeline. */
const REFRESH_MS = 5 * 60_000;

/** While the business date is unknown because loading failed, it is tried again this often. */
const RETRY_MS = 15_000;

interface BusinessDayState {
  /** ISO date (`yyyy-mm-dd`) of the property's business day. */
  readonly date: string | null;
  /** `Open` or `NightAuditInProgress`. */
  readonly status: string | null;
  /** IANA time zone of the property (e.g. `Europe/Istanbul`). */
  readonly timeZoneId: string | null;
  /** The last load failed and no business date is known: pages that need it show a load error instead of waiting. */
  readonly failed: boolean;
}

const initialState: BusinessDayState = { date: null, status: null, timeZoneId: null, failed: false };

/**
 * The property's business date and time zone for the shell header (FrontDesk, F8). Refreshed after a reconnect, when
 * the timeline reports a new business date, and every five minutes; while it cannot be loaded at all (`failed`), every
 * 15 seconds.
 */
export const BusinessDayStore = signalStore(
  withState(initialState),
  withMethods((store, api = inject(Api)) => {
    let generation = 0;
    return {
      async load(): Promise<void> {
        const current = ++generation;
        try {
          const day = await api.invoke(getBusinessDay);
          if (current === generation) {
            patchState(store, { date: day.date, status: day.status, timeZoneId: day.timeZoneId, failed: false });
          }
        } catch {
          // Keep the last known value; the header hides what it does not know.
          if (current === generation) {
            patchState(store, { failed: store.date() === null });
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
    // Property-scoped read models: nothing to load at organisation level (no property selected).
    const allowed = computed(
      () => auth.currentProperty() !== null && auth.permissionSet().has(BUSINESS_DAY_PERMISSION),
    );
    const subscriptions: (() => void)[] = [];
    let timer: ReturnType<typeof setInterval> | undefined;
    let retryTimer: ReturnType<typeof setInterval> | undefined;

    return {
      onInit() {
        const reload = () => {
          if (allowed()) {
            void store.load();
          }
        };
        subscriptions.push(
          realtime.onReconnected(reload),
          realtime.onMessage<{ type: string }>(TIMELINE_ENTRY_ADDED, (envelope) => {
            if (envelope.data.type === 'frontdesk.business-date-advanced') {
              reload();
            }
          }),
        );
        timer = setInterval(reload, REFRESH_MS);
        retryTimer = setInterval(() => store.failed() && reload(), RETRY_MS);

        effect(() => {
          auth.contextKey();
          const permitted = allowed();
          untracked(() => {
            store.reset();
            if (permitted) {
              void store.load();
            }
          });
        });
      },
      onDestroy() {
        subscriptions.forEach((unsubscribe) => unsubscribe());
        clearInterval(timer);
        clearInterval(retryTimer);
      },
    };
  }),
);
