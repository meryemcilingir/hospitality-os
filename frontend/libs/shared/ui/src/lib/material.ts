// The Angular Material building blocks the apps may use (ADR-0015). Apps and features import them from
// `@hos/shared/ui`, never from `@angular/material` directly (lint rule), so the design system has one entry point.
export { MatButton, MatIconButton } from '@angular/material/button';
export { MatCard, MatCardContent, MatCardHeader, MatCardSubtitle, MatCardTitle } from '@angular/material/card';
export { MatDivider } from '@angular/material/divider';
export { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
export { MatInput } from '@angular/material/input';
export { MatActionList, MatListItem, MatListItemLine, MatListItemTitle, MatNavList } from '@angular/material/list';
export { MatMenu, MatMenuItem, MatMenuTrigger } from '@angular/material/menu';
export { MatOption } from '@angular/material/core';
export { MatProgressBar } from '@angular/material/progress-bar';
export { MatSelect } from '@angular/material/select';
export { MatSidenav, MatSidenavContainer, MatSidenavContent } from '@angular/material/sidenav';
export { MatToolbar } from '@angular/material/toolbar';
export {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogActions,
  MatDialogClose,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
export { MatRadioButton, MatRadioGroup } from '@angular/material/radio';
export { MatSnackBar } from '@angular/material/snack-bar';
export { MatProgressSpinner } from '@angular/material/progress-spinner';
