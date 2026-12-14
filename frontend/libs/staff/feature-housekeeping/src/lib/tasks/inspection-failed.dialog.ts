import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  MAT_DIALOG_DATA,
  MatButton,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogTitle,
  MatFormField,
  MatHint,
  MatInput,
  MatLabel,
} from '@hos/shared/ui';

export interface InspectionFailedData {
  readonly room: string | null;
}

/** What to redo: the notes go with the touch-up task to the same housekeeper (owner, 2026-12-13). Closes with the notes. */
@Component({
  selector: 'hos-inspection-failed-dialog',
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
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ 'housekeeping.inspection.failTitle' | transloco: { room: data.room } }}</h2>
    <mat-dialog-content>
      <mat-form-field class="w-full">
        <mat-label>{{ 'housekeeping.inspection.notes' | transloco }}</mat-label>
        <textarea matInput rows="3" maxlength="500" [ngModel]="notes()" (ngModelChange)="notes.set($event)"></textarea>
        <mat-hint>{{ 'housekeeping.inspection.notesHint' | transloco }}</mat-hint>
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="undefined">{{ 'common.back' | transloco }}</button>
      <button mat-flat-button type="button" [mat-dialog-close]="notes().trim()">
        {{ 'housekeeping.inspection.fail' | transloco }}
      </button>
    </mat-dialog-actions>
  `,
})
export class InspectionFailedDialog {
  protected readonly data = inject<InspectionFailedData>(MAT_DIALOG_DATA);
  protected readonly notes = signal('');
}
