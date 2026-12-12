import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, untracked } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthStore } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import { RealtimeConnection } from '@hos/shared/realtime';
import { ConnectionStatusComponent, MatButton, MatToolbar } from '@hos/shared/ui';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';

/**
 * Staff shell (frontend-architecture.md §2): top bar with property, live connection state, language and sign-out;
 * role shells render in the outlet. Owns the realtime connection for the signed-in session: started here, restarted
 * when the token's tenant/property changes (the server derives groups per connection), stopped on sign-out.
 */
@Component({
  selector: 'hos-shell-layout',
  imports: [
    RouterOutlet,
    RouterLink,
    TranslocoPipe,
    MatToolbar,
    MatButton,
    ConnectionStatusComponent,
    LanguageSwitcherComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <mat-toolbar class="!h-auto min-h-16 flex-wrap gap-x-4 gap-y-1 border-b border-zinc-200 !py-2">
      <span class="text-lg font-semibold">HospitalityOS</span>
      <span class="flex items-center gap-2 text-sm">
        <span data-testid="current-context">{{ auth.currentProperty()?.name ?? auth.currentTenant()?.name }}</span>
        @if (canSwitch()) {
          <a mat-button routerLink="/select-property">{{ 'shell.switchProperty' | transloco }}</a>
        }
      </span>
      <span class="flex-1"></span>
      <hos-connection-status [status]="realtime.status()" />
      <hos-language-switcher />
      <span class="text-sm" data-testid="current-user">{{ auth.user()?.displayName }}</span>
      <button mat-stroked-button type="button" (click)="logout()">{{ 'shell.logout' | transloco }}</button>
    </mat-toolbar>
    <main class="mx-auto w-full max-w-6xl flex-1 p-4 md:p-6">
      <router-outlet />
    </main>
  `,
})
export class ShellLayoutComponent {
  protected readonly auth = inject(AuthStore);
  protected readonly realtime = inject(RealtimeConnection);
  private readonly router = inject(Router);

  protected canSwitch(): boolean {
    const tenants = this.auth.tenants();
    return tenants.length > 1 || (tenants[0]?.properties.length ?? 0) > 1;
  }

  constructor() {
    let connectedFor: string | null = null;
    effect(() => {
      const context = this.auth.contextKey();
      untracked(() => {
        if (context === null) {
          // Session ended elsewhere (refresh failed, logout in the picker): back to the login page.
          void this.realtime.stop();
          void this.router.navigateByUrl('/login');
        } else if (connectedFor === null) {
          void this.realtime.start();
        } else if (context !== connectedFor) {
          void this.realtime.restart();
        }
        connectedFor = context;
      });
    });

    inject(DestroyRef).onDestroy(() => void this.realtime.stop());
  }

  protected async logout(): Promise<void> {
    await this.realtime.stop();
    await this.auth.logout();
  }
}
