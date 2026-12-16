import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { OperationalPeriodResponse, StartOperationalPeriod } from '@hos/shared/api-client';
import { LanguageService, TranslocoPipe, TranslocoService } from '@hos/shared/i18n';
import { EmptyStateComponent, IconComponent, MatButton, MatDialog, MatProgressBar, MatSnackBar } from '@hos/shared/ui';
import { formatDate } from '@hos/shared/util';
import { RoomBlocksStore } from '@hos/staff/data-access-maintenance';
import { firstValueFrom } from 'rxjs';
import { maintenanceErrorKey } from '../shared/maintenance-errors';
import { StartPeriodDialog } from './start-period.dialog';

/**
 * Out of order & out of service (task 2.4): every current and future period of the property with the reservations it
 * affects (M2 — the front desk reassigns them; confirmation number and dates, no guest data), what needs a decision first
 * (work order done → return to service?; open-ended out of service past the property's threshold, task 2.7), start a
 * period and return a room to service (M5).
 */
@Component({
  selector: 'hos-room-blocks-page',
  imports: [TranslocoPipe, IconComponent, MatButton, MatProgressBar, EmptyStateComponent],
  providers: [RoomBlocksStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'mx-auto flex w-full max-w-4xl flex-col gap-4' },
  template: `
    <div class="flex flex-wrap items-center gap-3">
      <h1 class="m-0 flex-1 text-hos-xl font-semibold">{{ 'maintenance.blocks.title' | transloco }}</h1>
      <button mat-flat-button type="button" class="min-h-(--touch-target-min)" (click)="start()">
        <hos-icon matButtonIcon name="block" size="sm" class="me-1.5" />{{ 'maintenance.blocks.startOpen' | transloco }}
      </button>
    </div>

    @if (store.status() === 'loading') {
      <mat-progress-bar mode="indeterminate" [attr.aria-label]="'common.loading' | transloco" />
    } @else if (store.status() === 'error') {
      <hos-empty-state icon="cloud_off" [title]="'maintenance.blocks.error' | transloco">
        <button mat-flat-button type="button" class="mt-2" data-testid="load-error-retry" (click)="store.load()">
          {{ 'common.retry' | transloco }}
        </button>
      </hos-empty-state>
    } @else {
      @if (store.rows().length) {
        <ul class="m-0 flex list-none flex-col gap-3 p-0">
          @for (row of store.rows(); track row.period.id) {
            @let p = row.period;
            <li>
              <article
                class="flex flex-col gap-3 rounded-hos-md border bg-hos-surface p-4"
                [class]="p.state === 'OutOfOrder' ? 'border-hos-ops-ooo-border' : 'border-hos-border'"
                [attr.data-period-room]="p.roomNumber"
                [attr.data-state]="p.state"
              >
                <header class="flex flex-wrap items-center gap-3">
                  <span class="data-text text-hos-xl font-semibold">{{ p.roomNumber }}</span>
                  <span
                    class="status-inline font-medium"
                    [class]="p.state === 'OutOfOrder' ? 'text-hos-ops-ooo' : 'text-hos-ops-oos'"
                  >
                    <hos-icon [name]="p.state === 'OutOfOrder' ? 'block' : 'build'" size="sm" variant="status" />{{
                      'board.operational.' + p.state | transloco
                    }}
                  </span>
                  <span class="data-text text-hos-sm text-hos-text-secondary">
                    {{ date(p.from) }} – {{ p.to ? date(p.to) : ('maintenance.blocks.openEnded' | transloco) }}
                  </span>
                  <span class="flex-1"></span>
                  <button
                    mat-stroked-button
                    type="button"
                    class="min-h-(--touch-target-min)"
                    [disabled]="store.busyId() === p.id"
                    (click)="returnToService(p)"
                  >
                    {{ 'maintenance.blocks.return' | transloco: { room: p.roomNumber } }}
                  </button>
                </header>
                <p class="m-0 text-hos-sm">{{ p.reason }}</p>
                @if (p.workOrderCompleted) {
                  <p
                    class="warning-status m-0 flex items-center gap-2 px-3 py-2 text-hos-sm"
                    data-testid="block-work-done"
                  >
                    <hos-icon name="task_alt" size="sm" />{{ 'maintenance.blocks.workDone' | transloco }}
                  </p>
                }
                @if (p.prolonged) {
                  <p
                    class="warning-status m-0 flex items-center gap-2 px-3 py-2 text-hos-sm"
                    data-testid="block-prolonged"
                  >
                    <hos-icon name="schedule" size="sm" />{{
                      'maintenance.blocks.prolonged' | transloco: { days: p.days }
                    }}
                  </p>
                }
                @if (row.conflicts.length) {
                  <section [attr.aria-label]="'maintenance.blocks.affected' | transloco" data-testid="block-conflicts">
                    <h2
                      class="m-0 mb-1 flex items-center gap-2 text-hos-sm font-semibold"
                      [class]="p.state === 'OutOfOrder' ? 'text-hos-danger' : 'text-hos-warning'"
                    >
                      <hos-icon name="error" size="sm" variant="critical" />{{
                        'maintenance.blocks.affectedCount' | transloco: { count: row.conflicts.length }
                      }}
                    </h2>
                    <ul class="m-0 flex list-none flex-col divide-y divide-hos-divider p-0 text-hos-sm">
                      @for (conflict of row.conflicts; track conflict.lineId) {
                        <li
                          class="flex flex-wrap gap-x-3 py-1.5"
                          [attr.data-confirmation]="conflict.confirmationNumber"
                        >
                          <span class="data-text font-medium">{{ conflict.confirmationNumber }}</span>
                          <span class="data-text text-hos-text-secondary"
                            >{{ date(conflict.from) }} – {{ date(conflict.to) }}</span
                          >
                        </li>
                      }
                    </ul>
                    <p class="m-0 mt-1 text-hos-xs text-hos-text-secondary">
                      {{ 'maintenance.blocks.affectedHint' | transloco }}
                    </p>
                  </section>
                }
              </article>
            </li>
          }
        </ul>
      } @else {
        <hos-empty-state
          icon="check_circle"
          [title]="'maintenance.blocks.empty' | transloco"
          [description]="'maintenance.blocks.emptyHint' | transloco"
        />
      }
    }
  `,
})
export class RoomBlocksPage {
  protected readonly store = inject(RoomBlocksStore);
  private readonly dialog = inject(MatDialog);
  private readonly injector = inject(Injector);
  private readonly languages = inject(LanguageService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly transloco = inject(TranslocoService);

  protected date(iso: string): string {
    return formatDate(iso, this.languages.current());
  }

  protected async start(): Promise<void> {
    const body = await firstValueFrom(
      this.dialog
        .open<
          StartPeriodDialog,
          unknown,
          StartOperationalPeriod
        >(StartPeriodDialog, { injector: this.injector, width: '30rem' })
        .afterClosed(),
    );
    if (body) {
      await this.run(() => this.store.start(body, crypto.randomUUID()), 'maintenance.done.block');
    }
  }

  protected async returnToService(period: OperationalPeriodResponse): Promise<void> {
    await this.run(() => this.store.returnToService(period.id), 'maintenance.done.return', { room: period.roomNumber });
  }

  private async run(call: () => Promise<unknown>, done: string, params?: Record<string, unknown>): Promise<void> {
    try {
      await call();
      this.snackBar.open(this.transloco.translate(done, params), undefined, { duration: 3000 });
    } catch (error) {
      this.snackBar.open(this.transloco.translate(maintenanceErrorKey(error)), undefined, { duration: 5000 });
    }
  }
}
