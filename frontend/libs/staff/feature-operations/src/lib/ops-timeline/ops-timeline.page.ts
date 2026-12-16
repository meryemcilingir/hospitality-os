import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, MatButton, MatFormField, MatInput, MatLabel, MatOption, MatSelect } from '@hos/shared/ui';
import {
  BusinessDayStore,
  EMPTY_TIMELINE_FILTER,
  matchesTimelineFilter,
  TIMELINE_MODULES,
  TimelineFilter,
  TimelineStore,
} from '@hos/staff/data-access-operations';
import { TimelineListComponent } from '../shared/timeline-list.component';

/**
 * Ops Timeline (task 2.6): what happened in the hotel, newest first, grouped by day in the property's time zone. New
 * entries arrive live; after a reconnect or a missed message the list catches up with `afterSequence`
 * (TimelineStore). Filters by area and room run on the loaded entries.
 */
@Component({
  selector: 'hos-ops-timeline-page',
  imports: [
    TranslocoPipe,
    MatButton,
    MatFormField,
    MatLabel,
    MatInput,
    MatSelect,
    MatOption,
    IconComponent,
    TimelineListComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
  template: `
    <h1 class="m-0 text-hos-xl font-semibold">{{ 'opsTimeline.title' | transloco }}</h1>

    <form class="flex flex-wrap items-center gap-3" [attr.aria-label]="'opsTimeline.filters.label' | transloco">
      <mat-form-field class="w-48" subscriptSizing="dynamic">
        <mat-label>{{ 'opsTimeline.filters.area' | transloco }}</mat-label>
        <mat-select [value]="filter().module" (valueChange)="setModule($event)">
          <mat-option [value]="null">{{ 'opsTimeline.filters.all' | transloco }}</mat-option>
          @for (module of modules; track module) {
            <mat-option [value]="module">{{ 'opsTimeline.modules.' + module | transloco }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="w-36" subscriptSizing="dynamic">
        <mat-label>{{ 'opsTimeline.filters.room' | transloco }}</mat-label>
        <input matInput inputmode="numeric" [value]="filter().room" (input)="setRoom($event)" />
      </mat-form-field>
      @if (filter().module !== null || filter().room !== '') {
        <button mat-button type="button" (click)="filter.set(empty)">
          <hos-icon matButtonIcon name="close" size="sm" class="me-1" />{{ 'opsTimeline.filters.clear' | transloco }}
        </button>
      }
    </form>

    <section class="rounded-hos-md border border-hos-border bg-hos-surface px-4 pb-3" aria-live="polite">
      @switch (timeline.status()) {
        @case ('ready') {
          @if (visible().length) {
            <hos-timeline-list
              [entries]="visible()"
              [timeZone]="businessDay.timeZoneId()"
              [fresh]="timeline.fresh()"
              [groupByDay]="true"
              [label]="'opsTimeline.title' | transloco"
            />
          } @else {
            <div class="flex flex-col items-center gap-2 py-10 text-center text-hos-text-secondary">
              <hos-icon name="timeline" size="lg" />
              <p class="m-0 text-hos-sm">
                {{ (timeline.entries().length ? 'opsTimeline.noMatch' : 'opsTimeline.empty') | transloco }}
              </p>
            </div>
          }
        }
        @case ('error') {
          <div class="critical-status my-3 flex items-center gap-3 px-4 py-3 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />
            <span class="flex-1">{{ 'opsTimeline.loadFailed' | transloco }}</span>
            <button mat-button type="button" (click)="timeline.load()">{{ 'common.retry' | transloco }}</button>
          </div>
        }
        @default {
          <div class="flex flex-col gap-2 py-4" role="status" [attr.aria-label]="'common.loading' | transloco">
            @for (row of skeletonRows; track row) {
              <div class="h-6 animate-pulse rounded-hos-sm bg-hos-skeleton motion-reduce:animate-none"></div>
            }
          </div>
        }
      }
    </section>
  `,
})
export class OpsTimelinePage {
  protected readonly timeline = inject(TimelineStore);
  protected readonly businessDay = inject(BusinessDayStore);

  protected readonly modules = TIMELINE_MODULES;
  protected readonly empty = EMPTY_TIMELINE_FILTER;
  protected readonly skeletonRows = [1, 2, 3, 4, 5, 6];

  protected readonly filter = signal<TimelineFilter>(EMPTY_TIMELINE_FILTER);
  protected readonly visible = computed(() =>
    this.timeline.entries().filter((entry) => matchesTimelineFilter(entry, this.filter())),
  );

  protected setModule(module: string | null): void {
    this.filter.update((filter) => ({ ...filter, module }));
  }

  protected setRoom(event: Event): void {
    const room = (event.target as HTMLInputElement).value;
    this.filter.update((filter) => ({ ...filter, room }));
  }
}
