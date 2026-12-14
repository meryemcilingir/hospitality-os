import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RoomOperationalState, StartOperationalPeriod } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  MatButton,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
  MatFormField,
  MatHint,
  MatInput,
  MatLabel,
  MatOption,
  MatRadioButton,
  MatRadioGroup,
  MatSelect,
} from '@hos/shared/ui';
import { BusinessDayStore, RoomBoardStore, sortRooms } from '@hos/staff/data-access-operations';

/**
 * Sets a room out of order (inventory blocked, needs an end) or out of service (still sellable, may stay open) from the
 * business date on (M1, M3; owner 2026-12-13). Closes with the body; conflicts with reservations follow (M2).
 */
@Component({
  selector: 'hos-start-period-dialog',
  imports: [
    FormsModule,
    TranslocoPipe,
    MatButton,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatDialogClose,
    MatFormField,
    MatLabel,
    MatInput,
    MatHint,
    MatSelect,
    MatOption,
    MatRadioGroup,
    MatRadioButton,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'maintenance.blocks.startTitle' | transloco }}</h2>
    <mat-dialog-content class="flex flex-col gap-2">
      <mat-radio-group
        class="flex flex-col gap-1"
        [attr.aria-label]="'maintenance.blocks.state' | transloco"
        [ngModel]="state()"
        (ngModelChange)="state.set($event)"
      >
        <mat-radio-button value="OutOfOrder">{{ 'board.operational.OutOfOrder' | transloco }}</mat-radio-button>
        <mat-radio-button value="OutOfService">{{ 'board.operational.OutOfService' | transloco }}</mat-radio-button>
      </mat-radio-group>
      <p class="m-0 text-hos-xs text-hos-text-secondary">{{ 'maintenance.blocks.stateHint.' + state() | transloco }}</p>
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.report.room' | transloco }}</mat-label>
        <mat-select [ngModel]="roomId()" (ngModelChange)="roomId.set($event)" required>
          @for (room of rooms(); track room.roomId) {
            <mat-option [value]="room.roomId">{{ room.number }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <div class="grid grid-cols-2 gap-2">
        <mat-form-field>
          <mat-label>{{ 'maintenance.blocks.from' | transloco }}</mat-label>
          <input matInput type="date" required [min]="today()" [ngModel]="from()" (ngModelChange)="from.set($event)" />
        </mat-form-field>
        <mat-form-field>
          <mat-label>{{ 'maintenance.blocks.to' | transloco }}</mat-label>
          <input
            matInput
            type="date"
            [min]="from()"
            [required]="state() === 'OutOfOrder'"
            [ngModel]="to()"
            (ngModelChange)="to.set($event)"
          />
          <mat-hint>{{ 'maintenance.blocks.toHint' | transloco }}</mat-hint>
        </mat-form-field>
      </div>
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.blocks.reason' | transloco }}</mat-label>
        <input matInput maxlength="200" required [ngModel]="reason()" (ngModelChange)="reason.set($event)" />
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.back' | transloco }}</button>
      <button mat-flat-button type="button" [disabled]="!valid()" (click)="submit()">
        {{ 'maintenance.blocks.start' | transloco }}
      </button>
    </mat-dialog-actions>
  `,
})
export class StartPeriodDialog {
  private readonly board = inject(RoomBoardStore);
  private readonly businessDay = inject(BusinessDayStore);
  private readonly ref = inject<MatDialogRef<StartPeriodDialog, StartOperationalPeriod>>(MatDialogRef);
  protected readonly today = computed(() => this.businessDay.date() ?? '');
  protected readonly rooms = computed(() => sortRooms(this.board.list()));
  protected readonly state = signal<RoomOperationalState>('OutOfOrder');
  protected readonly roomId = signal<string | null>(null);
  protected readonly from = signal(this.today());
  protected readonly to = signal('');
  protected readonly reason = signal('');
  protected readonly valid = computed(
    () =>
      this.roomId() !== null &&
      this.from() !== '' &&
      this.reason().trim().length > 0 &&
      (this.state() === 'OutOfService' || this.to() > this.from()) &&
      (this.to() === '' || this.to() > this.from()),
  );

  protected submit(): void {
    this.ref.close({
      roomId: this.roomId() as string,
      state: this.state(),
      from: this.from(),
      to: this.to() || null,
      reason: this.reason().trim(),
      workOrderId: null,
    });
  }
}
