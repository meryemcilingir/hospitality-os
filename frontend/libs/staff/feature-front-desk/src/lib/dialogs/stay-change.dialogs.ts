import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Api, extendStay, moveRoom, ProposedRoom, StayResponse } from '@hos/shared/api-client';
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
import { addDays, FrontDeskStore } from '@hos/staff/data-access-front-desk';
import { actionErrorKey } from '../shared/action-error';
import { FrontDeskFormat } from '../shared/front-desk-format';

export interface StayChangeData {
  readonly stay: StayResponse;
  readonly roomTypeCode: string | null;
}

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

/**
 * Extend stay (F4): a later departure in the same room. When the room is taken for the added nights nothing changes
 * and the answer proposes free rooms of the same type — the front desk can move the guest first.
 */
@Component({
  selector: 'hos-extend-stay-dialog',
  imports: DIALOG_IMPORTS,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.extend.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <p class="m-0 text-hos-sm text-hos-text-secondary">
          {{ 'frontDesk.extend.current' | transloco: { date: format.date(data.stay.expectedDeparture) } }}
        </p>
        <mat-form-field>
          <mat-label>{{ 'frontDesk.extend.newDeparture' | transloco }}</mat-label>
          <input matInput type="date" formControlName="departure" [min]="minimum" required />
          @if (form.controls.departure.hasError('required')) {
            <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
          }
        </mat-form-field>
        @if (proposals(); as proposals) {
          <div class="warning-status flex flex-col gap-1 px-3 py-2 text-hos-sm" role="alert">
            <span class="flex items-start gap-2"
              ><hos-icon name="warning" size="sm" variant="status" />{{
                'frontDesk.extend.roomTaken' | transloco
              }}</span
            >
            @if (proposals.length) {
              <span class="data-text">{{ proposalNumbers() }}</span>
            } @else {
              <span>{{ 'frontDesk.extend.noProposals' | transloco }}</span>
            }
          </div>
        }
        @if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ 'frontDesk.extend.confirm' | transloco }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class ExtendStayDialog {
  protected readonly data = inject<StayChangeData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<ExtendStayDialog, StayResponse>>(MatDialogRef);
  private readonly api = inject(Api);
  protected readonly format = inject(FrontDeskFormat);
  protected readonly minimum = addDays(this.data.stay.expectedDeparture, 1);
  protected readonly form = inject(NonNullableFormBuilder).group({ departure: [this.minimum, Validators.required] });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly proposals = signal<readonly ProposedRoom[] | null>(null);
  protected readonly proposalNumbers = computed(() => (this.proposals() ?? []).map((room) => room.number).join(', '));

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.api.invoke(extendStay, {
        id: this.data.stay.id,
        body: { departure: this.form.controls.departure.value },
      });
      if (result.extended) {
        this.ref.close(result.stay);
      } else {
        this.proposals.set(result.proposedRooms);
      }
    } catch (error) {
      this.error.set(actionErrorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}

/**
 * Room move (F5): the guest changes to a ready room; the old room becomes dirty with a departure clean. A room of
 * another type is an explicit choice (upgrade/downgrade, R7). Moving and the folio stay one operation (ADR-0016).
 */
@Component({
  selector: 'hos-move-room-dialog',
  imports: SELECT_IMPORTS,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'frontDesk.move.title' | transloco }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content class="flex flex-col gap-3">
        <p class="m-0 text-hos-sm text-hos-text-secondary">
          {{ 'frontDesk.move.current' | transloco: { number: data.stay.roomNumber } }}
        </p>
        @if (frontDesk.readyRooms().length === 0) {
          <p class="m-0 text-hos-sm">{{ 'frontDesk.move.noRooms' | transloco }}</p>
        } @else {
          <mat-form-field>
            <mat-label>{{ 'frontDesk.move.target' | transloco }}</mat-label>
            <mat-select formControlName="roomId" required>
              @for (room of frontDesk.readyRooms(); track room.roomId) {
                <mat-option [value]="room.roomId">
                  {{ room.number }} · {{ room.roomTypeCode }}
                  @if (room.roomTypeCode !== data.roomTypeCode) {
                    ({{ 'frontDesk.move.otherType' | transloco }})
                  }
                </mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field>
            <mat-label>{{ 'frontDesk.move.reason' | transloco }}</mat-label>
            <input matInput formControlName="reason" required />
            @if (form.controls.reason.hasError('required')) {
              <mat-error>{{ 'frontDesk.validation.required' | transloco }}</mat-error>
            }
          </mat-form-field>
        }
        @if (error()) {
          <p class="critical-status m-0 flex items-start gap-2 px-3 py-2 text-hos-sm" role="alert">
            <hos-icon name="error" size="sm" variant="critical" />{{ error()! | transloco }}
          </p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | transloco }}</button>
        <button mat-flat-button type="submit" [disabled]="busy() || frontDesk.readyRooms().length === 0">
          {{ 'frontDesk.move.confirm' | transloco }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
})
export class MoveRoomDialog {
  protected readonly data = inject<StayChangeData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<MoveRoomDialog, StayResponse>>(MatDialogRef);
  private readonly api = inject(Api);
  protected readonly frontDesk = inject(FrontDeskStore);
  protected readonly form = inject(NonNullableFormBuilder).group({
    roomId: ['', Validators.required],
    reason: ['', Validators.required],
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const target = this.frontDesk.readyRooms().find((room) => room.roomId === this.form.controls.roomId.value);
    this.busy.set(true);
    this.error.set(null);
    try {
      const stay = await this.api.invoke(moveRoom, {
        id: this.data.stay.id,
        body: {
          roomId: this.form.controls.roomId.value,
          reason: this.form.controls.reason.value.trim(),
          allowTypeChange: target?.roomTypeCode !== this.data.roomTypeCode,
          overrideReason: null,
        },
      });
      this.ref.close(stay);
    } catch (error) {
      this.error.set(actionErrorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
