import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CreateWorkOrder, WorkOrderCategory, WorkOrderPriority } from '@hos/shared/api-client';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  MatButton,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
  MatFormField,
  MatInput,
  MatLabel,
  MatOption,
  MatSelect,
} from '@hos/shared/ui';
import { RoomBoardStore, sortRooms } from '@hos/staff/data-access-operations';

/** Reports a problem in a room (task 2.4). Closes with the body to send; the page sends it with its Idempotency-Key. */
@Component({
  selector: 'hos-report-work-order-dialog',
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
    MatSelect,
    MatOption,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'maintenance.report.title' | transloco }}</h2>
    <mat-dialog-content class="flex flex-col gap-2">
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.report.room' | transloco }}</mat-label>
        <mat-select [ngModel]="roomId()" (ngModelChange)="roomId.set($event)" required>
          @for (room of rooms(); track room.roomId) {
            <mat-option [value]="room.roomId">{{ room.number }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.report.category' | transloco }}</mat-label>
        <mat-select [ngModel]="category()" (ngModelChange)="category.set($event)">
          @for (value of categories; track value) {
            <mat-option [value]="value">{{ 'maintenance.category.' + value | transloco }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.report.priority' | transloco }}</mat-label>
        <mat-select [ngModel]="priority()" (ngModelChange)="priority.set($event)">
          @for (value of priorities; track value) {
            <mat-option [value]="value">{{ 'maintenance.priority.' + value | transloco }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="w-full">
        <mat-label>{{ 'maintenance.report.description' | transloco }}</mat-label>
        <textarea
          matInput
          rows="3"
          maxlength="1000"
          required
          [ngModel]="description()"
          (ngModelChange)="description.set($event)"
        ></textarea>
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.back' | transloco }}</button>
      <button mat-flat-button type="button" [disabled]="!valid()" (click)="submit()">
        {{ 'maintenance.report.submit' | transloco }}
      </button>
    </mat-dialog-actions>
  `,
})
export class ReportWorkOrderDialog {
  private readonly board = inject(RoomBoardStore);
  private readonly ref = inject<MatDialogRef<ReportWorkOrderDialog, CreateWorkOrder>>(MatDialogRef);
  protected readonly rooms = computed(() => sortRooms(this.board.list()));
  protected readonly categories: readonly WorkOrderCategory[] = [
    'Hvac',
    'Plumbing',
    'Electrical',
    'Furniture',
    'Other',
  ];
  protected readonly priorities: readonly WorkOrderPriority[] = ['Urgent', 'High', 'Normal', 'Low'];
  protected readonly roomId = signal<string | null>(null);
  protected readonly category = signal<WorkOrderCategory>('Other');
  protected readonly priority = signal<WorkOrderPriority>('Normal');
  protected readonly description = signal('');
  protected readonly valid = computed(() => this.roomId() !== null && this.description().trim().length > 0);

  protected submit(): void {
    this.ref.close({
      roomId: this.roomId(),
      location: null,
      category: this.category(),
      priority: this.priority(),
      description: this.description().trim(),
    });
  }
}
