import { DOCUMENT } from '@angular/common';
import { Directive, effect, ElementRef, inject, input, untracked } from '@angular/core';

/** Total length of the highlight; long enough to be noticed on a busy board, short enough not to distract. */
const DURATION_MS = 1_400;

/**
 * Live update highlight (frontend-architecture.md §6, "the it's-alive moment"): when `hosLiveHighlight` grows, the
 * element briefly glows with the focus colour and fades back. Composite-only (box-shadow on its own layer via WAAPI),
 * no layout change. Skipped entirely when the user prefers reduced motion; the changed content itself is the signal.
 */
@Directive({ selector: '[hosLiveHighlight]', host: { '[attr.data-highlight]': 'hosLiveHighlight() || null' } })
export class LiveHighlightDirective {
  /** A counter of live changes; every increase plays the highlight once (0 / undefined: never). */
  readonly hosLiveHighlight = input<number | undefined>(0);
  /** Also play when the element is created with a positive value (e.g. a list item that just arrived). */
  readonly hosLiveHighlightOnCreate = input(false);

  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly window = inject(DOCUMENT).defaultView;

  constructor() {
    let last: number | null = null;
    effect(() => {
      const value = this.hosLiveHighlight() ?? 0;
      untracked(() => {
        if (last === null ? this.hosLiveHighlightOnCreate() && value > 0 : value > last) {
          this.play();
        }
        last = value;
      });
    });
  }

  private play(): void {
    if (!this.element.animate || this.window?.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
      return;
    }
    this.element.animate(
      [
        { boxShadow: '0 0 0 0 transparent' },
        { boxShadow: '0 0 0 3px var(--color-focus)', offset: 0.15 },
        { boxShadow: '0 0 0 3px var(--color-focus)', offset: 0.5 },
        { boxShadow: '0 0 0 0 transparent' },
      ],
      { duration: DURATION_MS, easing: 'cubic-bezier(0.2, 0, 0, 1)' },
    );
  }
}
