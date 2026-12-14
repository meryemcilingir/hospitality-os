import { computed, effect, inject, untracked } from '@angular/core';
import { Api, getTimeline, TimelineEntryResponse } from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection } from '@hos/shared/realtime';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { LoadStatus } from './room-board.store';
import { mergeTimeline } from './timeline-model';

/** Realtime message of the property group (`InsightsMessageTypes.TimelineEntryAdded`). */
export const TIMELINE_ENTRY_ADDED = 'insights.timeline-entry-added';

export const TIMELINE_PERMISSION = 'timeline.view';

/** Page size of the first load and of every catch-up (the API's maximum). */
const PAGE = 200;

interface TimelineState {
  readonly status: LoadStatus;
  /** Newest first. */
  readonly entries: readonly TimelineEntryResponse[];
  /** The highest sequence received: the catch-up cursor (`afterSequence`). */
  readonly latestSequence: number;
  /** Sequences that arrived live (the list highlights them once). */
  readonly fresh: readonly number[];
}

const initialState: TimelineState = { status: 'idle', entries: [], latestSequence: 0, fresh: [] };

/**
 * Ops Timeline (task 2.6): the latest entries from `GET /api/insights/timeline`, live entries from
 * `insights.timeline-entry-added`, and an incremental catch-up with `afterSequence` after a reconnect or a gap in the
 * live sequence (realtime.md §5); `resetRequired` replaces the list. Loads only for holders of `timeline.view`.
 */
export const TimelineStore = signalStore(
  withState(initialState),
  withMethods((store, api = inject(Api)) => {
    let generation = 0;

    const load = async (): Promise<void> => {
      const current = ++generation;
      patchState(store, { status: 'loading' });
      try {
        const page = await api.invoke(getTimeline, { limit: PAGE });
        if (current === generation) {
          patchState(store, {
            status: 'ready',
            entries: mergeTimeline([], page.entries),
            latestSequence: page.latestSequence,
          });
        }
      } catch {
        if (current === generation) {
          patchState(store, { status: 'error' });
        }
      }
    };

    /** Fetches what came after the last received entry; falls back to a full load when the server says so. */
    const catchUp = async (): Promise<void> => {
      if (store.status() !== 'ready') {
        return load();
      }
      const current = generation;
      try {
        const page = await api.invoke(getTimeline, { afterSequence: store.latestSequence(), limit: PAGE });
        if (current !== generation) {
          return;
        }
        if (page.resetRequired) {
          patchState(store, { entries: mergeTimeline([], page.entries), latestSequence: page.latestSequence });
          return;
        }
        patchState(store, {
          entries: mergeTimeline(store.entries(), page.entries),
          latestSequence: Math.max(store.latestSequence(), page.latestSequence),
          fresh: page.entries.map((entry) => entry.sequence),
        });
      } catch {
        // The next reconnect or live gap retries.
      }
    };

    return {
      load,
      catchUp,

      /** A live entry; a gap in the sequence (a missed message) triggers a catch-up. */
      receive(entry: TimelineEntryResponse): void {
        const gap = entry.sequence > store.latestSequence() + 1;
        patchState(store, {
          entries: mergeTimeline(store.entries(), [entry]),
          latestSequence: gap ? store.latestSequence() : Math.max(store.latestSequence(), entry.sequence),
          fresh: [entry.sequence],
        });
        if (gap) {
          void catchUp();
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
    const allowed = computed(() => auth.currentProperty() !== null && auth.permissionSet().has(TIMELINE_PERMISSION));
    const subscriptions: (() => void)[] = [];

    return {
      onInit() {
        subscriptions.push(
          realtime.onMessage<TimelineEntryResponse>(TIMELINE_ENTRY_ADDED, (envelope) => {
            if (allowed() && store.status() === 'ready') {
              store.receive(envelope.data);
            }
          }),
          realtime.onReconnected(() => {
            if (allowed()) {
              void store.catchUp();
            }
          }),
        );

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
      },
    };
  }),
);
