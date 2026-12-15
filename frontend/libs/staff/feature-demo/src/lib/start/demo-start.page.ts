import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  IconComponent,
  MatButton,
  MatCard,
  MatCardContent,
  MatProgressBar,
  PublicFrameComponent,
} from '@hos/shared/ui';
import { DemoStore } from '../demo.store';

/**
 * "Start demo" (task 2.10, flow F-11): one click creates the visitor's own hotel — a copy of the demo hotel with
 * today's arrivals, departures and rooms in every state — and opens the demo shell.
 */
@Component({
  selector: 'hos-demo-start-page',
  imports: [
    TranslocoPipe,
    RouterLink,
    MatCard,
    MatCardContent,
    MatButton,
    MatProgressBar,
    IconComponent,
    PublicFrameComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <hos-public-frame>
      <mat-card appearance="outlined" class="overflow-hidden">
        <div class="h-1">
          @if (demo.busy()) {
            <mat-progress-bar mode="indeterminate" />
          }
        </div>
        <mat-card-content>
          <div class="px-2 pt-4 pb-2">
            <h1 class="mt-0 mb-2 text-hos-xl font-semibold">{{ 'demo.start.title' | transloco }}</h1>
            <p class="mt-0 mb-4 text-hos-sm text-hos-text-secondary">{{ 'demo.start.lead' | transloco }}</p>
            <ul class="m-0 mb-6 flex list-none flex-col gap-2 p-0 text-hos-sm">
              <li class="flex items-start gap-2">
                <hos-icon name="meeting_room" size="sm" class="mt-0.5 text-hos-text-muted" />{{
                  'demo.start.point1' | transloco
                }}
              </li>
              <li class="flex items-start gap-2">
                <hos-icon name="group" size="sm" class="mt-0.5 text-hos-text-muted" />{{
                  'demo.start.point2' | transloco
                }}
              </li>
              <li class="flex items-start gap-2">
                <hos-icon name="schedule" size="sm" class="mt-0.5 text-hos-text-muted" />{{
                  'demo.start.point3' | transloco
                }}
              </li>
            </ul>

            @if (demo.failure(); as failure) {
              <p class="critical-status m-0 mb-4 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
                <hos-icon name="error" size="sm" variant="critical" class="mt-0.5" />
                <span>{{ 'demo.start.errors.' + failure | transloco }}</span>
              </p>
            }

            <button mat-flat-button type="button" class="w-full" [disabled]="demo.busy()" (click)="start()">
              {{ (demo.busy() ? 'demo.start.preparing' : 'demo.start.button') | transloco }}
            </button>
            <p class="mt-4 mb-0 text-center text-hos-xs text-hos-text-muted">
              {{ 'demo.start.staff' | transloco }} <a routerLink="/login">{{ 'demo.start.signIn' | transloco }}</a>
            </p>
          </div>
        </mat-card-content>
      </mat-card>
    </hos-public-frame>
  `,
})
export class DemoStartPage {
  protected readonly demo = inject(DemoStore);
  private readonly router = inject(Router);

  protected async start(): Promise<void> {
    if (await this.demo.start()) {
      await this.router.navigateByUrl('/demo', { onSameUrlNavigation: 'reload' });
    }
  }
}
