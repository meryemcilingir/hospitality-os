import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Api, NightAuditResponse, resumeNightAudit, startNightAudit } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent, LoadErrorComponent, MatButton, type IconName } from '@hos/shared/ui';
import { problemCode } from '@hos/shared/util';
import { BusinessDayStore } from '@hos/staff/data-access-operations';
import { actionErrorKey } from '../shared/action-error';
import { FrontDeskFormat } from '../shared/front-desk-format';

/** The five persisted steps (F8–F10), in order; names come from the API. */
const STEP_ICON: Record<string, IconName> = {
  Pending: 'radio_button_unchecked',
  Completed: 'check_circle',
  Failed: 'error',
};

/**
 * Night audit wizard (F-5, task 1.13): closes the business date — locks the day, marks no-shows, posts every in-house
 * stay's room charge once, snapshots the day's figures and opens the next business date. Each step is shown with its
 * outcome; a failed step can be resumed (already completed steps are not repeated). Auditing a date that is not over
 * yet is refused, so running it twice in one night changes nothing.
 */
@Component({
  selector: 'hos-night-audit-page',
  imports: [TranslocoPipe, IconComponent, LoadErrorComponent, MatButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
  template: `
    <h1 class="m-0 text-hos-xl font-semibold">{{ 'nightAudit.title' | transloco }}</h1>

    <section class="rounded-hos-md border border-hos-border bg-hos-surface p-4" aria-labelledby="audit-day">
      <h2 id="audit-day" class="m-0 text-hos-md font-semibold">
        {{ 'nightAudit.businessDate' | transloco }}:
        <span class="data-text" data-testid="audit-business-date">{{
          format.date(businessDay.date(), { weekday: true })
        }}</span>
      </h2>
      <p class="m-0 mt-1 max-w-prose text-hos-sm text-hos-text-secondary">{{ 'nightAudit.explanation' | transloco }}</p>
      @if (businessDay.failed()) {
        <hos-load-error class="mt-4" [message]="'nightAudit.loadFailed' | transloco" (retry)="businessDay.load()" />
      }

      @if (run(); as run) {
        <ol
          class="m-0 mt-4 flex list-none flex-col gap-2 p-0"
          [attr.aria-label]="'nightAudit.steps' | transloco"
          data-testid="audit-steps"
        >
          @for (step of run.steps; track step.number) {
            <li class="flex items-start gap-3 text-hos-sm" [attr.data-status]="step.status">
              <hos-icon
                [name]="icon(step.status)"
                size="sm"
                [variant]="step.status === 'Failed' ? 'critical' : 'status'"
              />
              <span class="flex-1">
                <span class="font-medium">{{ 'nightAudit.step.' + step.name | transloco }}</span>
                <span class="text-hos-text-secondary"> — {{ 'nightAudit.stepStatus.' + step.status | transloco }}</span>
              </span>
            </li>
          }
        </ol>
        @if (run.status === 'Completed') {
          <p
            class="m-0 mt-4 flex items-center gap-2 text-hos-sm font-medium"
            role="status"
            data-testid="audit-completed"
          >
            <hos-icon name="check_circle" size="sm" variant="status" />{{
              'nightAudit.completed'
                | transloco: { date: format.date(run.businessDate), next: format.date(businessDay.date()) }
            }}
          </p>
        } @else if (run.status === 'Failed') {
          <p class="critical-status m-0 mt-4 px-3 py-2 text-hos-sm" role="alert">
            {{ 'nightAudit.failed' | transloco }}
          </p>
        }
      }

      @if (message(); as message) {
        <p
          class="warning-status m-0 mt-4 flex items-start gap-2 px-3 py-2 text-hos-sm"
          role="alert"
          data-testid="audit-message"
        >
          <hos-icon name="info" size="sm" variant="status" />{{
            message | transloco: { date: format.date(businessDay.date()) }
          }}
        </p>
      }

      <div class="mt-4 flex gap-2">
        @if (run()?.status === 'Failed') {
          <button mat-flat-button type="button" [disabled]="busy()" (click)="resume()">
            {{ 'nightAudit.resume' | transloco }}
          </button>
        } @else {
          <button mat-flat-button type="button" [disabled]="busy() || !businessDay.date()" (click)="start()">
            <hos-icon matButtonIcon name="fact_check" size="sm" />{{ 'nightAudit.start' | transloco }}
          </button>
        }
      </div>
    </section>
  `,
})
export class NightAuditPage {
  private readonly api = inject(Api);
  protected readonly businessDay = inject(BusinessDayStore);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly run = signal<NightAuditResponse | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);

  protected icon(status: string): IconName {
    return STEP_ICON[status] ?? 'radio_button_unchecked';
  }

  protected start(): Promise<void> {
    return this.execute(() => this.api.invoke(startNightAudit));
  }

  protected resume(): Promise<void> {
    const run = this.run();
    return run ? this.execute(() => this.api.invoke(resumeNightAudit, { id: run.id })) : Promise.resolve();
  }

  private async execute(action: () => Promise<NightAuditResponse>): Promise<void> {
    this.busy.set(true);
    this.message.set(null);
    try {
      this.run.set(await action());
      await this.businessDay.load();
    } catch (error) {
      const code = problemCode(error);
      this.message.set(
        code === 'frontdesk.night_audit_too_early'
          ? 'nightAudit.tooEarly'
          : code === 'frontdesk.night_audit_running'
            ? 'nightAudit.running'
            : actionErrorKey(error),
      );
    } finally {
      this.busy.set(false);
    }
  }
}
