import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { CleaningTaskResponse } from '@hos/shared/api-client';
import { AuthStore } from '@hos/shared/auth';
import { TranslocoPipe, TranslocoService } from '@hos/shared/i18n';
import {
  EmptyStateComponent,
  IconComponent,
  MatButton,
  MatDialog,
  MatFormField,
  MatLabel,
  MatOption,
  MatProgressBar,
  MatSelect,
  MatSnackBar,
} from '@hos/shared/ui';
import { HK_INSPECT, HousekeepingTasksStore } from '@hos/staff/data-access-housekeeping';
import { firstValueFrom } from 'rxjs';
import { housekeepingErrorKey } from '../shared/housekeeping-errors';
import { TaskCardComponent } from '../shared/task-card.component';
import { InspectionFailedDialog } from './inspection-failed.dialog';

/**
 * The housekeeping supervisor's tasks (task 2.2): tasks to assign (priority order, arrivals with the earliest ETA first),
 * tasks assigned or in progress with their housekeeper (reassign until started), and cleaned rooms awaiting inspection
 * (pass → Inspected; fail → Dirty again and a touch-up for the same housekeeper). Live: a check-out elsewhere appears here.
 */
@Component({
  selector: 'hos-housekeeping-tasks-page',
  imports: [
    NgTemplateOutlet,
    TranslocoPipe,
    IconComponent,
    MatButton,
    MatFormField,
    MatLabel,
    MatSelect,
    MatOption,
    MatProgressBar,
    EmptyStateComponent,
    TaskCardComponent,
  ],
  providers: [HousekeepingTasksStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
  template: `
    <h1 class="m-0 text-hos-xl font-semibold">{{ 'housekeeping.tasks.title' | transloco }}</h1>

    @if (store.status() === 'loading') {
      <mat-progress-bar mode="indeterminate" [attr.aria-label]="'common.loading' | transloco" />
    } @else if (store.status() === 'error') {
      <hos-empty-state icon="cloud_off" [title]="'housekeeping.tasks.error' | transloco">
        <button mat-flat-button type="button" class="mt-2" data-testid="load-error-retry" (click)="store.load()">
          {{ 'common.retry' | transloco }}
        </button>
      </hos-empty-state>
    } @else {
      @let groups = store.groups();
      <div class="grid grid-cols-1 gap-4 xl:grid-cols-3">
        <section class="flex flex-col gap-3" aria-labelledby="hk-open">
          <h2 id="hk-open" class="m-0 flex items-center gap-2 text-hos-md font-semibold">
            <hos-icon name="pending_actions" size="sm" />{{ 'housekeeping.tasks.open' | transloco }}
            <span class="data-text text-hos-sm font-normal text-hos-text-secondary">{{ groups.open.length }}</span>
          </h2>
          @for (task of groups.open; track task.id) {
            <hos-task-card [task]="task">
              <ng-container *ngTemplateOutlet="assignPicker; context: { $implicit: task }" />
            </hos-task-card>
          } @empty {
            <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'housekeeping.tasks.noneOpen' | transloco }}</p>
          }
        </section>

        <section class="flex flex-col gap-3" aria-labelledby="hk-active">
          <h2 id="hk-active" class="m-0 flex items-center gap-2 text-hos-md font-semibold">
            <hos-icon name="autorenew" size="sm" />{{ 'housekeeping.tasks.active' | transloco }}
            <span class="data-text text-hos-sm font-normal text-hos-text-secondary">{{ groups.active.length }}</span>
          </h2>
          @for (task of groups.active; track task.id) {
            <hos-task-card [task]="task">
              <p class="m-0 flex items-center gap-2 text-hos-sm">
                <hos-icon name="person" size="sm" />
                {{ assigneeName(task) }} ·
                <span class="text-hos-text-secondary">{{ 'housekeeping.status.' + task.status | transloco }}</span>
              </p>
              @if (task.status === 'Assigned') {
                <ng-container *ngTemplateOutlet="assignPicker; context: { $implicit: task }" />
              }
            </hos-task-card>
          } @empty {
            <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'housekeeping.tasks.noneActive' | transloco }}</p>
          }
        </section>

        <section class="flex flex-col gap-3" aria-labelledby="hk-inspection">
          <h2 id="hk-inspection" class="m-0 flex items-center gap-2 text-hos-md font-semibold">
            <hos-icon name="verified" size="sm" />{{ 'housekeeping.tasks.inspection' | transloco }}
            <span class="data-text text-hos-sm font-normal text-hos-text-secondary">{{
              groups.inspection.length
            }}</span>
          </h2>
          @for (task of groups.inspection; track task.id) {
            <hos-task-card [task]="task">
              <p class="m-0 flex items-center gap-2 text-hos-sm">
                <hos-icon name="person" size="sm" />{{ assigneeName(task) }}
              </p>
              @if (canInspect()) {
                <div class="flex gap-2">
                  <button
                    mat-flat-button
                    type="button"
                    class="min-h-(--touch-target-min) flex-1"
                    [disabled]="store.busyId() === task.id"
                    (click)="inspect(task, true)"
                  >
                    {{ 'housekeeping.inspection.pass' | transloco: { room: task.roomNumber } }}
                  </button>
                  <button
                    mat-stroked-button
                    type="button"
                    class="min-h-(--touch-target-min) flex-1"
                    [disabled]="store.busyId() === task.id"
                    (click)="inspect(task, false)"
                  >
                    {{ 'housekeeping.inspection.fail' | transloco }}
                  </button>
                </div>
              }
            </hos-task-card>
          } @empty {
            <p class="m-0 text-hos-sm text-hos-text-secondary">{{ 'housekeeping.tasks.noneInspection' | transloco }}</p>
          }
        </section>
      </div>
    }

    <ng-template #assignPicker let-task>
      <mat-form-field class="w-full" subscriptSizing="dynamic">
        <mat-label>{{ 'housekeeping.tasks.assignTo' | transloco: { room: task.roomNumber } }}</mat-label>
        <mat-select
          [value]="task.assigneeId"
          [disabled]="store.busyId() === task.id"
          (selectionChange)="assign(task, $event.value)"
        >
          @for (assignee of store.assignees(); track assignee.id) {
            <mat-option [value]="assignee.id">{{ assignee.displayName }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
    </ng-template>
  `,
})
export class HousekeepingTasksPage {
  protected readonly store = inject(HousekeepingTasksStore);
  private readonly auth = inject(AuthStore);
  private readonly dialog = inject(MatDialog);
  private readonly injector = inject(Injector);
  private readonly snackBar = inject(MatSnackBar);
  private readonly transloco = inject(TranslocoService);

  protected canInspect(): boolean {
    return this.auth.permissionSet().has(HK_INSPECT);
  }

  protected assigneeName(task: CleaningTaskResponse): string {
    return (
      (task.assigneeId && this.store.assigneeNames().get(task.assigneeId)) ||
      this.transloco.translate('housekeeping.tasks.unknownAssignee')
    );
  }

  protected async assign(task: CleaningTaskResponse, assigneeId: string): Promise<void> {
    await this.run(() => this.store.assign(task.id, assigneeId), 'housekeeping.done.assign', task);
  }

  protected async inspect(task: CleaningTaskResponse, passed: boolean): Promise<void> {
    let notes: string | null = null;
    if (!passed) {
      const result = await firstValueFrom(
        this.dialog
          .open<InspectionFailedDialog, unknown, string | undefined>(InspectionFailedDialog, {
            data: { room: task.roomNumber },
            injector: this.injector,
            width: '28rem',
          })
          .afterClosed(),
      );
      if (result === undefined) {
        return;
      }
      notes = result || null;
    }
    await this.run(
      () => this.store.inspect(task.id, passed, notes),
      passed ? 'housekeeping.done.passed' : 'housekeeping.done.failed',
      task,
    );
  }

  private async run(call: () => Promise<void>, done: string, task: CleaningTaskResponse): Promise<void> {
    try {
      await call();
      this.snackBar.open(this.transloco.translate(done, { room: task.roomNumber }), undefined, { duration: 3000 });
    } catch (error) {
      this.snackBar.open(this.transloco.translate(housekeepingErrorKey(error)), undefined, { duration: 5000 });
    }
  }
}
