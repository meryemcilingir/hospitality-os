import { Routes } from '@angular/router';

/**
 * Top-level routes of the staff app: everything is one lazy chunk ({@link staffAppRoutes}), so the root config and the
 * initial bundle stay free of the component library (performance-measurements.md §2).
 */
export const staffShellRoutes: Routes = [
  { path: '', loadChildren: () => import('./staff-app.routes').then((m) => m.staffAppRoutes) },
];
