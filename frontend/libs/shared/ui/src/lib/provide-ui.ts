import { Dialog } from '@angular/cdk/dialog';
import { EnvironmentProviders, makeEnvironmentProviders } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldDefaultOptions } from '@angular/material/form-field';

/**
 * Defaults of the component library (Angular Material, ADR-0015). Apps also add `libs/shared/ui/src/styles/theme.scss`
 * to their styles.
 *
 * Provide them on the app's lazy top-level route, **not** in the root config: importing the form-field token would pull
 * Material's form field, `@angular/forms` and parts of the CDK into the initial bundle (≈ 140 kB,
 * performance-measurements.md §2). The dialog services are provided at the same level, so dialog content — created
 * from the dialog service's injector, not from the opener's — sees the defaults too.
 */
export function provideUi(): EnvironmentProviders {
  return makeEnvironmentProviders([
    {
      provide: MAT_FORM_FIELD_DEFAULT_OPTIONS,
      useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } satisfies MatFormFieldDefaultOptions,
    },
    Dialog,
    MatDialog,
  ]);
}
