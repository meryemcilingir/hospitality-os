import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  Api,
  ChargeCategory,
  FolioEntryResponse,
  FolioResponse,
  PaymentMethod,
  postCharge,
  recordPayment,
  reverseEntry,
} from '@hos/shared/api-client';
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
  MatOption,
  MatSelect,
} from '@hos/shared/ui';
import { actionErrorKey } from '../shared/action-error';
import { FrontDeskFormat } from '../shared/front-desk-format';
import { PAYMENT_METHODS } from './check-out.dialog';

/** Up to four decimals, positive (decimal(19,4) on the server; never a float on the way). */
const AMOUNT = /^\d{1,15}(\.\d{1,4})?$/;

const CHARGE_CATEGORIES: readonly ChargeCategory[] = ['FoodAndBeverage', 'Service', 'Other'];

const DIALOG_IMPORTS = [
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
];

const SELECT_IMPORTS = [...DIALOG_IMPORTS, MatSelect, MatOption];

/** Base of the folio dialogs: one idempotency key per dialog, busy and error state. */
abstract class FolioDialog {
  protected readonly api = inject(Api);
  protected readonly ref = inject<MatDialogRef<unknown, FolioResponse>>(MatDialogRef);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly key = crypto.randomUUID();

  protected async run(action: () => Promise<FolioResponse>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.ref.close(await action());
    } catch (error) {
      this.error.set(actionErrorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}

/** Record payment (B-rules): a payment entry on the folio; the balance goes down. */
@Component({
  selector: 'hos-payment-dialog',
  imports: SELECT_IMPORTS,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.payment.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <p class="m-0 text-hos-sm text-hos-text-secondary">
          {{ 'frontDesk.folio.balance' | transloco }}: <span class="data-text">{{ format.money(folio.balance) }}</span>
        </p>
        <mat-form-field>
          <mat-label>{{ 'frontDesk.amountIn' | transloco: { currency: folio.balance.currency } }}</mat-label>
          <input matInput formControlName="amount" inputmode="decimal" required />
          @if (form.controls.amount.invalid) {
            <mat-error>{{ 'frontDesk.validation.amount' | transloco }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>{{ 'frontDesk.payment.method' | transloco }}</mat-label>
          <mat-select formControlName="method">
            @for (method of methods; track method) {
              <mat-option [value]="method">{{ 'frontDesk.payment.methods.' + method | transloco }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field>
          <mat-label>{{ 'frontDesk.payment.reference' | transloco }}</mat-label>
          <input matInput formControlName="reference" />
        </mat-form-field>
        @if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ 'frontDesk.payment.confirm' | transloco }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class PaymentDialog extends FolioDialog {
  protected readonly folio = inject<FolioResponse>(MAT_DIALOG_DATA);
  protected readonly methods = PAYMENT_METHODS;
  protected readonly form = inject(NonNullableFormBuilder).group({
    amount: [
      Number(this.folio.balance.amount) > 0 ? trimAmount(this.folio.balance.amount) : '',
      [Validators.required, Validators.pattern(AMOUNT)],
    ],
    method: ['Card' as PaymentMethod],
    reference: [''],
  });

  protected submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return Promise.resolve();
    }
    const value = this.form.getRawValue();
    return this.run(() =>
      this.api.invoke(
        recordPayment,
        {
          id: this.folio.id,
          body: {
            amount: { amount: value.amount, currency: this.folio.balance.currency },
            method: value.method,
            reference: value.reference.trim() || null,
          },
        },
        idempotent(this.key),
      ),
    );
  }
}

/** Post charge (B1): an extra charge (minibar, laundry, …) on the folio. Room charges come from the night audit. */
@Component({
  selector: 'hos-charge-dialog',
  imports: SELECT_IMPORTS,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.charge.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <mat-form-field>
          <mat-label>{{ 'frontDesk.charge.description' | transloco }}</mat-label>
          <input matInput formControlName="description" required />
          @if (form.controls.description.hasError('required')) {
            <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
          }
        </mat-form-field>
        <div class="grid gap-3 sm:grid-cols-2">
          <mat-form-field>
            <mat-label>{{ 'frontDesk.amountIn' | transloco: { currency: folio.balance.currency } }}</mat-label>
            <input matInput formControlName="amount" inputmode="decimal" required />
            @if (form.controls.amount.invalid) {
              <mat-error>{{ 'frontDesk.validation.amount' | transloco }}</mat-error>
            }
          </mat-form-field>
          <mat-form-field>
            <mat-label>{{ 'frontDesk.charge.category' | transloco }}</mat-label>
            <mat-select formControlName="category">
              @for (category of categories; track category) {
                <mat-option [value]="category">{{ 'frontDesk.charge.categories.' + category | transloco }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </div>
        @if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ 'frontDesk.charge.confirm' | transloco }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class ChargeDialog extends FolioDialog {
  protected readonly folio = inject<FolioResponse>(MAT_DIALOG_DATA);
  protected readonly categories = CHARGE_CATEGORIES;
  protected readonly form = inject(NonNullableFormBuilder).group({
    description: ['', Validators.required],
    amount: ['', [Validators.required, Validators.pattern(AMOUNT)]],
    category: ['FoodAndBeverage' as ChargeCategory],
  });

  protected submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return Promise.resolve();
    }
    const value = this.form.getRawValue();
    return this.run(() =>
      this.api.invoke(
        postCharge,
        {
          id: this.folio.id,
          body: {
            amount: { amount: value.amount, currency: this.folio.balance.currency },
            description: value.description.trim(),
            category: value.category,
          },
        },
        idempotent(this.key),
      ),
    );
  }
}

export interface ReverseDialogData {
  readonly folio: FolioResponse;
  readonly entry: FolioEntryResponse;
}

/** Reverse an entry (B2, append-only folio): a reversal entry with a reason; above the limit a manager must do it (B6). */
@Component({
  selector: 'hos-reverse-dialog',
  imports: DIALOG_IMPORTS,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.reverse.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <p class="m-0 text-hos-sm">
          {{ data.entry.description }} · <span class="data-text">{{ format.money(data.entry.amount) }}</span>
        </p>
        <mat-form-field>
          <mat-label>{{ 'frontDesk.reverse.reason' | transloco }}</mat-label>
          <input matInput formControlName="reason" required />
          @if (form.controls.reason.hasError('required')) {
            <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
          }
        </mat-form-field>
        @if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ 'frontDesk.reverse.confirm' | transloco }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class ReverseDialog extends FolioDialog {
  protected readonly data = inject<ReverseDialogData>(MAT_DIALOG_DATA);
  protected readonly form = inject(NonNullableFormBuilder).group({ reason: ['', Validators.required] });

  protected submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return Promise.resolve();
    }
    return this.run(() =>
      this.api.invoke(
        reverseEntry,
        {
          id: this.data.folio.id,
          entryId: this.data.entry.id,
          body: { amount: null, reason: this.form.controls.reason.value.trim() },
        },
        idempotent(this.key),
      ),
    );
  }
}

/** `142.0000` → `142`, `12.5000` → `12.5` (the form shows what a person would type). */
export function trimAmount(amount: string): string {
  return amount.includes('.') ? amount.replace(/\.?0+$/, '') : amount;
}
