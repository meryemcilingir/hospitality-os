import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Api, checkInGuest, StayResponse } from '@hos/shared/api-client';
import { idempotent } from '@hos/shared/auth';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  IconComponent,
  MAT_DIALOG_DATA,
  MatButton,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
  MatError,
  MatFormField,
  MatInput,
  MatLabel,
} from '@hos/shared/ui';
import { problemCode } from '@hos/shared/util';
import { actionErrorKey } from '../shared/action-error';

export interface CheckInDialogData {
  readonly reservationId: string;
  readonly lineId: string;
  readonly guest: string;
  readonly roomNumber: string | null;
  readonly nights: number;
}

/**
 * Check-in (F1, F2): confirms guest and room. A room that is not clean yet (F1) asks for a reason before the guest is
 * let in anyway (audited override); a room out of order or out of service (M4) cannot be overridden.
 */
@Component({
  selector: 'hos-check-in-dialog',
  imports: [
    ReactiveFormsModule,
    TranslocoPipe,
    IconComponent,
    MatButton,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatDialogClose,
    MatFormField,
    MatLabel,
    MatInput,
    MatError,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.checkIn.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-hos-sm">
          <dt class="text-hos-text-muted">{{ 'frontDesk.guest' | transloco }}</dt>
          <dd class="m-0 font-medium">{{ data.guest }}</dd>
          <dt class="text-hos-text-muted">{{ 'frontDesk.room' | transloco }}</dt>
          <dd class="data-text m-0">{{ data.roomNumber }}</dd>
          <dt class="text-hos-text-muted">{{ 'frontDesk.nights' | transloco }}</dt>
          <dd class="data-text m-0">{{ data.nights }}</dd>
        </dl>

        @if (needsOverride()) {
          <p class="warning-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="warning" size="sm" variant="status" />{{ 'frontDesk.checkIn.notReady' | transloco }}
          </p>
          <mat-form-field>
            <mat-label>{{ 'frontDesk.checkIn.overrideReason' | transloco }}</mat-label>
            <input matInput formControlName="overrideReason" required />
            @if (form.controls.overrideReason.hasError('required')) {
              <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
            }
          </mat-form-field>
        } @else if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy()">
          {{ (needsOverride() ? 'frontDesk.checkIn.confirmOverride' : 'frontDesk.checkIn.confirm') | transloco }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
})
export class CheckInDialog {
  protected readonly data = inject<CheckInDialogData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<CheckInDialog, StayResponse>>(MatDialogRef);
  private readonly api = inject(Api);
  protected readonly form = inject(NonNullableFormBuilder).group({ overrideReason: [''] });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly needsOverride = signal(false);
  /** One key per request body: the override is a new request. */
  private key = crypto.randomUUID();

  protected async submit(): Promise<void> {
    if (this.needsOverride() && !this.form.controls.overrideReason.value.trim()) {
      this.form.controls.overrideReason.setValidators(Validators.required);
      this.form.controls.overrideReason.updateValueAndValidity();
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const stay = await this.api.invoke(
        checkInGuest,
        {
          body: {
            reservationId: this.data.reservationId,
            lineId: this.data.lineId,
            overrideReason: this.needsOverride() ? this.form.controls.overrideReason.value.trim() : null,
          },
        },
        idempotent(this.key),
      );
      this.ref.close(stay);
    } catch (error) {
      if (problemCode(error) === 'frontdesk.room_not_ready' && !this.needsOverride()) {
        this.needsOverride.set(true);
        this.key = crypto.randomUUID();
      } else {
        this.error.set(actionErrorKey(error));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
