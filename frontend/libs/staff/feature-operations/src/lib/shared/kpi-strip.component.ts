import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { LanguageService, TranslocoPipe } from '@hos/shared/i18n';
import { formatPercent } from '@hos/shared/util';
import { BoardKpis } from '@hos/staff/data-access-operations';

/**
 * Today's key figures from the board (design 05): occupancy as occupied / sellable rooms (out of order is not
 * sellable, out of service is), expected arrivals and departures, rooms out of order and out of service. Expected
 * arrivals come from the front desk's list when it is known (every arriving reservation, also those still without a
 * room); the board alone only sees arrivals that already have a room.
 */
@Component({
  selector: 'hos-kpi-strip',
  imports: [TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <dl
      class="m-0 grid grid-cols-2 divide-hos-divider rounded-hos-md border border-hos-border bg-hos-surface sm:grid-cols-3 lg:grid-cols-5 lg:divide-x"
    >
      <div class="px-5 py-4" data-testid="kpi-occupancy">
        <dt class="text-hos-sm text-hos-text-secondary">{{ 'commandCenter.kpi.occupancy' | transloco }}</dt>
        <dd class="m-0">
          <span class="data-text block text-hos-2xl font-semibold">{{ occupancy() }}</span>
          <span class="data-text text-hos-xs text-hos-text-muted">
            {{ 'commandCenter.kpi.sellable' | transloco: { occupied: kpis().occupied, sellable: kpis().sellable } }}
          </span>
        </dd>
      </div>
      <div class="px-5 py-4" data-testid="kpi-arrivals">
        <dt class="text-hos-sm text-hos-text-secondary">{{ 'commandCenter.kpi.arrivals' | transloco }}</dt>
        <dd class="m-0">
          <span class="data-text block text-hos-2xl font-semibold">{{ arrivals()?.total ?? kpis().arrivals }}</span>
          @if (arrivals()?.unassigned; as unassigned) {
            <span class="text-hos-xs text-hos-text-muted" data-testid="kpi-arrivals-unassigned">
              {{ 'commandCenter.kpi.unassigned' | transloco: { count: unassigned } }}
            </span>
          }
        </dd>
      </div>
      <div class="px-5 py-4" data-testid="kpi-departures">
        <dt class="text-hos-sm text-hos-text-secondary">{{ 'commandCenter.kpi.departures' | transloco }}</dt>
        <dd class="data-text m-0 text-hos-2xl font-semibold">{{ kpis().departures }}</dd>
      </div>
      <div class="px-5 py-4" data-testid="kpi-ooo">
        <dt class="text-hos-sm text-hos-text-secondary">{{ 'commandCenter.kpi.outOfOrder' | transloco }}</dt>
        <dd class="data-text m-0 text-hos-2xl font-semibold">{{ kpis().outOfOrder }}</dd>
      </div>
      <div class="px-5 py-4" data-testid="kpi-oos">
        <dt class="text-hos-sm text-hos-text-secondary">{{ 'commandCenter.kpi.outOfService' | transloco }}</dt>
        <dd class="data-text m-0 text-hos-2xl font-semibold">{{ kpis().outOfService }}</dd>
      </div>
    </dl>
  `,
})
export class KpiStripComponent {
  readonly kpis = input.required<BoardKpis>();
  /** Today's arrivals from the front desk (all reservations, with how many still need a room); `null` = unknown. */
  readonly arrivals = input<{ readonly total: number; readonly unassigned: number } | null>(null);
  private readonly languages = inject(LanguageService);

  protected readonly occupancy = computed(() => {
    const percent = this.kpis().occupancyPercent;
    return percent === null ? '—' : formatPercent(percent, this.languages.current());
  });
}
