import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthStore } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import { MatButton, MatCard, MatCardContent, MatProgressBar } from '@hos/shared/ui';

interface PropertyChoice {
  readonly tenantId: string;
  readonly propertyId: string | null;
  readonly name: string;
  readonly current: boolean;
}

interface TenantChoices {
  readonly id: string;
  readonly name: string;
  readonly choices: readonly PropertyChoice[];
}

/**
 * Property picker (apps-pages-and-flows.md §1): after login when the session has no usable context, and from the
 * shell to switch. Lists only what the session response says the user may select (ADR-0013 §8); the API checks the
 * choice again.
 */
@Component({
  selector: 'hos-select-property-page',
  imports: [TranslocoPipe, MatCard, MatCardContent, MatButton, MatProgressBar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex min-h-dvh items-start justify-center p-4 pt-[12vh]' },
  template: `
    <main class="w-full max-w-lg">
      <h1 class="mb-1 text-2xl font-semibold">{{ 'selectProperty.title' | transloco }}</h1>
      <p class="mt-0 mb-6 text-sm opacity-75">
        {{ 'selectProperty.subtitle' | transloco: { name: auth.user()?.displayName } }}
      </p>

      @if (busy()) {
        <mat-progress-bar mode="indeterminate" class="mb-4" />
      }
      @if (error()) {
        <p class="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-800" role="alert">
          {{ 'selectProperty.error' | transloco }}
        </p>
      }

      @for (tenant of tenants(); track tenant.id) {
        <mat-card appearance="outlined" class="mb-4">
          <mat-card-content>
            <h2 class="mt-0 mb-3 text-base font-medium">{{ tenant.name }}</h2>
            <ul class="m-0 flex list-none flex-col gap-2 p-0">
              @for (choice of tenant.choices; track choice.propertyId) {
                <li>
                  <button
                    mat-stroked-button
                    type="button"
                    class="w-full !justify-start"
                    [disabled]="busy()"
                    [attr.aria-current]="choice.current ? 'true' : null"
                    (click)="choose(choice)"
                  >
                    {{ choice.propertyId ? choice.name : ('selectProperty.organisation' | transloco) }}
                    @if (choice.current) {
                      <span class="ml-2 text-xs opacity-70">({{ 'selectProperty.current' | transloco }})</span>
                    }
                  </button>
                </li>
              } @empty {
                <li class="text-sm opacity-75">{{ 'selectProperty.noProperties' | transloco }}</li>
              }
            </ul>
          </mat-card-content>
        </mat-card>
      } @empty {
        <p class="text-sm">{{ 'selectProperty.nothing' | transloco }}</p>
      }

      <button mat-button type="button" (click)="logout()">{{ 'shell.logout' | transloco }}</button>
    </main>
  `,
})
export class SelectPropertyPage {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly busy = signal(false);
  protected readonly error = signal(false);

  protected readonly tenants = computed<TenantChoices[]>(() => {
    const session = this.auth.session();
    if (!session) {
      return [];
    }

    return session.tenants.map((tenant) => {
      const organisationLevel = session.roleAssignments.some(
        (assignment) => assignment.tenantId === tenant.id && assignment.scopeType === 'Organization',
      );
      const properties: PropertyChoice[] = tenant.properties.map((property) => ({
        tenantId: tenant.id,
        propertyId: property.id,
        name: property.name,
        current: session.tenantId === tenant.id && session.propertyId === property.id,
      }));
      const organisation: PropertyChoice[] = organisationLevel
        ? [
            {
              tenantId: tenant.id,
              propertyId: null,
              name: tenant.name,
              current: session.tenantId === tenant.id && !session.propertyId,
            },
          ]
        : [];
      return { id: tenant.id, name: tenant.name, choices: [...organisation, ...properties] };
    });
  });

  protected async choose(choice: PropertyChoice): Promise<void> {
    this.busy.set(true);
    this.error.set(false);
    try {
      await this.auth.selectProperty(choice.tenantId, choice.propertyId);
      await this.router.navigateByUrl('/');
    } catch {
      // 401/403 (session ended, membership or assignment removed): the message asks to pick again or sign in again.
      this.error.set(true);
    } finally {
      this.busy.set(false);
    }
  }

  protected async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigateByUrl('/login');
  }
}
