import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import { MatButton } from '@hos/shared/ui';

/** The guided tour's steps (demo-and-simulation.md §1): what to do and where to look. */
export const TOUR_STEPS = ['welcome', 'panels', 'checkOut', 'watch', 'conflict', 'roles', 'isolation'] as const;

/**
 * The guided tour (task 2.10): a short, skippable card at the corner of the demo shell. Non-modal on purpose — the
 * visitor follows a step in the panels while it stays open.
 */
@Component({
  selector: 'hos-demo-tour',
  imports: [TranslocoPipe, MatButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section
      class="fixed right-4 bottom-20 z-20 w-[min(22rem,calc(100vw-2rem))] rounded-hos-md border border-hos-border-strong bg-hos-surface p-4 text-hos-text-primary shadow-lg md:bottom-4"
      role="dialog"
      aria-modal="false"
      aria-labelledby="demo-tour-title"
      aria-describedby="demo-tour-text"
      data-testid="demo-tour"
    >
      <p class="m-0 text-hos-xs text-hos-text-muted">
        {{ 'demo.tour.progress' | transloco: { step: index() + 1, total: steps.length } }}
      </p>
      <h2 id="demo-tour-title" class="mt-1 mb-2 text-hos-md font-semibold">
        {{ 'demo.tour.' + step() + '.title' | transloco }}
      </h2>
      <p id="demo-tour-text" class="m-0 text-hos-sm text-hos-text-secondary">
        {{ 'demo.tour.' + step() + '.text' | transloco: { minutes: minutesLeft() } }}
      </p>
      <div class="mt-4 flex items-center gap-2">
        <button mat-button type="button" (click)="closed.emit()">{{ 'demo.tour.skip' | transloco }}</button>
        <span class="flex-1"></span>
        @if (index() > 0) {
          <button mat-button type="button" (click)="index.set(index() - 1)">{{ 'demo.tour.back' | transloco }}</button>
        }
        @if (index() < steps.length - 1) {
          <button mat-flat-button type="button" (click)="next()">{{ 'demo.tour.next' | transloco }}</button>
        } @else {
          <button mat-flat-button type="button" (click)="closed.emit()">{{ 'demo.tour.done' | transloco }}</button>
        }
      </div>
    </section>
  `,
})
export class DemoTourComponent {
  readonly minutesLeft = input.required<number>();
  /** Emitted for a step that wants a preset shown (the out-of-order step opens its preset). */
  readonly presetWanted = output<'checkout-housekeeping' | 'ooo-conflict'>();
  readonly closed = output();

  protected readonly steps = TOUR_STEPS;
  protected readonly index = signal(0);
  protected readonly step = computed(() => TOUR_STEPS[this.index()]);

  protected next(): void {
    this.index.set(this.index() + 1);
    this.presetWanted.emit(this.step() === 'conflict' ? 'ooo-conflict' : 'checkout-housekeeping');
  }
}
