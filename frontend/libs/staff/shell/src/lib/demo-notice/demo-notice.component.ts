import { ChangeDetectionStrategy, Component, inject, Injectable, signal } from '@angular/core';
import { Api, getDeployment } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import { IconComponent } from '@hos/shared/ui';

/**
 * Whether this deployment is the hosted demo (`GET /api/deployment`, environment `Demo`). Asked once per page load;
 * unknown or failed reads as "not a demo", so a hotel's own installation never shows the notice by mistake.
 */
@Injectable({ providedIn: 'root' })
export class DeploymentInfo {
  private readonly api = inject(Api);
  private readonly demoState = signal(false);
  private loaded = false;

  readonly demo = this.demoState.asReadonly();

  load(): void {
    if (this.loaded) {
      return;
    }

    this.loaded = true;
    this.api.invoke(getDeployment).then(
      (deployment) => this.demoState.set(deployment.demo),
      () => this.demoState.set(false),
    );
  }
}

/**
 * The hosted demo's permanent notice: made-up data that resets, and no real personal data. A small fixed strip at the
 * bottom of every page that lets clicks through to what is underneath. Shown once per window: the demo shell's panels
 * (frames of the same app) leave it to the page around them.
 */
@Component({
  selector: 'hos-demo-notice',
  imports: [TranslocoPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (visible()) {
      <p
        class="pointer-events-none fixed bottom-2 left-2 z-(--z-toast) m-0 flex max-w-[calc(100vw-1rem)] items-start gap-1.5 rounded-hos-md border border-hos-info-border bg-hos-info-bg px-2.5 py-1 text-hos-xs text-hos-text-primary sm:max-w-md"
        role="note"
        data-testid="demo-notice"
      >
        <hos-icon name="info" size="sm" variant="status" class="mt-px shrink-0 text-hos-info" />
        <span
          ><strong class="font-semibold">{{ 'demoNotice.label' | transloco }}</strong>
          {{ 'demoNotice.text' | transloco }}</span
        >
      </p>
    }
  `,
})
export class DemoNoticeComponent {
  private readonly deployment = inject(DeploymentInfo);
  private readonly framed = globalThis.window !== undefined && globalThis.window.self !== globalThis.window.top;

  protected readonly visible = () => this.deployment.demo() && !this.framed;

  constructor() {
    if (!this.framed) {
      this.deployment.load();
    }
  }
}
