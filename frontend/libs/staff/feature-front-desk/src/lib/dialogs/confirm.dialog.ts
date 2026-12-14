import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoPipe } from '@hos/shared/i18n';
import {
  MAT_DIALOG_DATA,
  MatButton,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogTitle,
} from '@hos/shared/ui';

export interface ConfirmDialogData {
  /** Translation keys. */
  readonly title: string;
  readonly message: string;
  readonly confirm: string;
  readonly params?: Record<string, unknown>;
}

/** Asks before an action that cannot be undone from the screen (e.g. cancelling a reservation). Closes with `true`. */
@Component({
  selector: 'hos-confirm-dialog',
  imports: [TranslocoPipe, MatButton, MatDialogTitle, MatDialogContent, MatDialogActions, MatDialogClose],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ data.title | transloco: data.params }}</h2>
    <mat-dialog-content>
      <p class="m-0 text-hos-sm">{{ data.message | transloco: data.params }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="false">{{ 'common.back' | transloco }}</button>
      <button mat-flat-button type="button" [mat-dialog-close]="true">{{ data.confirm | transloco }}</button>
    </mat-dialog-actions>
  `,
})
export class ConfirmDialog {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
}
