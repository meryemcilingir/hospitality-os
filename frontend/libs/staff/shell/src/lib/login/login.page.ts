import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthStore } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  MatButton,
  MatCard,
  MatCardContent,
  MatError,
  MatFormField,
  MatInput,
  MatLabel,
  MatProgressBar,
} from '@hos/shared/ui';
import { problemCode } from '@hos/shared/util';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';

/** Error codes of `POST /api/sessions` with their own message; anything else is a generic failure. */
const KNOWN_ERRORS = ['auth.invalid_credentials', 'auth.no_active_membership'];

@Component({
  selector: 'hos-login-page',
  imports: [
    ReactiveFormsModule,
    TranslocoPipe,
    MatCard,
    MatCardContent,
    MatFormField,
    MatLabel,
    MatInput,
    MatError,
    MatButton,
    MatProgressBar,
    LanguageSwitcherComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex min-h-dvh flex-col items-center justify-center gap-6 p-4' },
  template: `
    <main class="w-full max-w-sm">
      <mat-card appearance="outlined">
        @if (busy()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <mat-card-content>
          <h1 class="mt-2 mb-1 text-2xl font-semibold">HospitalityOS</h1>
          <p class="mt-0 mb-6 text-sm opacity-75">{{ 'login.subtitle' | transloco }}</p>

          <form class="flex flex-col gap-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-form-field>
              <mat-label>{{ 'login.email' | transloco }}</mat-label>
              <input matInput type="email" formControlName="email" autocomplete="username" required />
              @if (form.controls.email.hasError('email')) {
                <mat-error>{{ 'login.emailInvalid' | transloco }}</mat-error>
              } @else {
                <mat-error>{{ 'login.required' | transloco }}</mat-error>
              }
            </mat-form-field>

            <mat-form-field>
              <mat-label>{{ 'login.password' | transloco }}</mat-label>
              <input matInput type="password" formControlName="password" autocomplete="current-password" required />
              <mat-error>{{ 'login.required' | transloco }}</mat-error>
            </mat-form-field>

            @if (error(); as code) {
              <p class="m-0 rounded-md bg-red-50 px-3 py-2 text-sm text-red-800" role="alert">
                {{ 'login.errors.' + code | transloco }}
              </p>
            }

            <button mat-flat-button type="submit" [disabled]="busy()">{{ 'login.submit' | transloco }}</button>
          </form>
        </mat-card-content>
      </mat-card>
    </main>
    <hos-language-switcher />
  `,
})
export class LoginPage {
  /** Where the auth guard wanted to go (query parameter). */
  readonly returnUrl = input<string>();

  private readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const { email, password } = this.form.getRawValue();
      await this.auth.login(email, password);
      await this.router.navigateByUrl(this.auth.contextSelected() ? this.safeReturnUrl() : '/select-property');
    } catch (failure) {
      const code = problemCode(failure);
      this.error.set(code && KNOWN_ERRORS.includes(code) ? code : 'generic');
      this.form.controls.password.reset();
    } finally {
      this.busy.set(false);
    }
  }

  /** Only app-internal paths: an open redirect to another origin is never followed. */
  private safeReturnUrl(): string {
    const url = this.returnUrl();
    return url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/login') ? url : '/';
  }
}
