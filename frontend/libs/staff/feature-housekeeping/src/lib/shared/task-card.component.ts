import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CleaningTaskResponse } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, type IconName } from '@hos/shared/ui';
import { hhmm } from '@hos/staff/data-access-housekeeping';

const CLEANLINESS_ICON: Readonly<Record<string, IconName>> = {
  Dirty: 'cleaning_services',
  Cleaning: 'autorenew',
  Clean: 'check',
  Inspected: 'verified',
};

/** Colour = meaning (design-tokens.md §6): Dirty and Cleaning carry colour; Clean and Inspected stay neutral. */
const CLEANLINESS_TONE: Readonly<Record<string, string>> = {
  Dirty: 'text-hos-clean-dirty',
  Cleaning: 'text-hos-clean-cleaning',
  Clean: 'text-hos-text-muted',
  Inspected: 'text-hos-text-secondary',
};

/**
 * The head of a cleaning task card: big room number, task type, the guest's arrival (ETA) when one is expected today,
 * the room's cleanliness and the supervisor's notes of a touch-up. Actions are projected below (`<ng-content>`).
 */
@Component({
  selector: 'hos-task-card',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    @let t = task();
    <article
      class="flex flex-col gap-3 rounded-hos-md border border-hos-border bg-hos-surface p-4"
      [class.border-s-(length:--room-state-stripe)]="t.arrivalToday"
      [class.border-s-hos-warning]="t.arrivalToday"
      [attr.data-task-room]="t.roomNumber"
      [attr.data-task-status]="t.status"
      [attr.aria-label]="
        ('housekeeping.task.label' | transloco: { room: t.roomNumber }) +
        ', ' +
        ('housekeeping.type.' + t.type | transloco)
      "
    >
      <div class="flex items-start gap-3">
        <span class="data-text text-hos-2xl font-semibold leading-none">{{ t.roomNumber }}</span>
        <div class="flex min-w-0 flex-1 flex-col gap-1">
          <span class="text-hos-md font-medium">{{ 'housekeeping.type.' + t.type | transloco }}</span>
          @if (t.roomCleanliness; as state) {
            <span class="status-inline" [class]="tone(state)">
              <hos-icon [name]="icon(state)" size="sm" variant="status" />{{ 'board.cleanliness.' + state | transloco }}
            </span>
          }
        </div>
        @if (t.arrivalToday) {
          <span
            class="status-inline rounded-hos-sm bg-hos-warning-bg px-2 py-1 text-hos-warning"
            data-testid="task-arrival"
          >
            <hos-icon name="login" size="sm" variant="status" />
            @if (eta(); as eta) {
              {{ 'housekeeping.task.arrivalAt' | transloco: { eta } }}
            } @else {
              {{ 'housekeeping.task.arrivalToday' | transloco }}
            }
          </span>
        }
      </div>
      @if (t.notes) {
        <p class="m-0 rounded-hos-sm bg-hos-surface-subtle px-3 py-2 text-hos-sm">
          <span class="font-medium">{{ 'housekeeping.task.notes' | transloco }}:</span> {{ t.notes }}
        </p>
      }
      <ng-content />
    </article>
  `,
})
export class TaskCardComponent {
  readonly task = input.required<CleaningTaskResponse>();
  protected readonly eta = computed(() => hhmm(this.task().expectedArrivalTime));
  protected icon(state: string): IconName {
    return CLEANLINESS_ICON[state] ?? 'help';
  }
  protected tone(state: string): string {
    return CLEANLINESS_TONE[state] ?? 'text-hos-text-muted';
  }
}
