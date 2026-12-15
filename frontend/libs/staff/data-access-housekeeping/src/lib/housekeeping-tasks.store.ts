import { computed, effect, inject, untracked } from '@angular/core';
import {
  Api,
  AssigneeResponse,
  assignCleaningTask,
  CleaningTaskResponse,
  inspectCleaningTask,
  listCleaningAssignees,
  listCleaningTasks,
} from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { RealtimeConnection } from '@hos/shared/realtime';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { HK_ASSIGN, LoadStatus, RELOAD_DEBOUNCE_MS, supervisorGroups, TASKS_CHANGED } from './housekeeping-model';

interface HousekeepingTasksState {
  readonly status: LoadStatus;
  readonly tasks: readonly CleaningTaskResponse[];
  /** Housekeepers of the property (Identity: holders of `hk.tasks.execute`). */
  readonly assignees: readonly AssigneeResponse[];
  readonly busyId: string | null;
}

const initialState: HousekeepingTasksState = { status: 'idle', tasks: [], assignees: [], busyId: null };

/**
 * The housekeeping supervisor's board (task 2.2): every active task, assignment to a housekeeper (the server checks
 * that the person may clean here) and inspection of completed rooms. Live through the department hint. Provided by the page.
 */
export const HousekeepingTasksStore = signalStore(
  withState(initialState),
  withComputed((store) => ({
    groups: computed(() => supervisorGroups(store.tasks())),
    assigneeNames: computed(
      () => new Map(store.assignees().map((assignee) => [assignee.id, assignee.displayName] as const)),
    ),
  })),
  withMethods((store, api = inject(Api)) => {
    let generation = 0;
    const load = async (): Promise<void> => {
      const current = ++generation;
      patchState(store, { status: store.status() === 'ready' ? 'ready' : 'loading' });
      try {
        const [tasks, assignees] = await Promise.all([
          api.invoke(listCleaningTasks),
          api.invoke(listCleaningAssignees),
        ]);
        if (current === generation) {
          patchState(store, { status: 'ready', tasks, assignees });
        }
      } catch {
        if (current === generation) {
          patchState(store, { status: store.status() === 'ready' ? 'ready' : 'error' });
        }
      }
    };
    const run = async (taskId: string, call: () => Promise<unknown>): Promise<void> => {
      patchState(store, { busyId: taskId });
      try {
        await call();
      } finally {
        patchState(store, { busyId: null });
        await load();
      }
    };
    return {
      load,
      assign: (taskId: string, assigneeId: string) =>
        run(taskId, () => api.invoke(assignCleaningTask, { id: taskId, body: { assigneeId } })),
      inspect: (taskId: string, passed: boolean, notes: string | null) =>
        run(taskId, () =>
          api.invoke(inspectCleaningTask, { id: taskId, body: { result: passed ? 'Passed' : 'Failed', notes } }),
        ),
      reset(): void {
        generation++;
        patchState(store, initialState);
      },
    };
  }),
  withHooks((store) => {
    const auth = inject(AuthStore);
    const realtime = inject(RealtimeConnection);
    const allowed = computed(() => auth.currentProperty() !== null && auth.permissionSet().has(HK_ASSIGN));
    const subscriptions: (() => void)[] = [];
    let timer: ReturnType<typeof setTimeout> | undefined;
    const reloadSoon = () => {
      clearTimeout(timer);
      timer = setTimeout(() => allowed() && void store.load(), RELOAD_DEBOUNCE_MS);
    };
    return {
      onInit() {
        subscriptions.push(realtime.onMessage(TASKS_CHANGED, reloadSoon), realtime.onReconnected(reloadSoon));
        effect(() => {
          auth.contextKey();
          const permitted = allowed();
          untracked(() => (permitted ? void store.load() : store.reset()));
        });
      },
      onDestroy() {
        clearTimeout(timer);
        subscriptions.forEach((unsubscribe) => unsubscribe());
      },
    };
  }),
);
