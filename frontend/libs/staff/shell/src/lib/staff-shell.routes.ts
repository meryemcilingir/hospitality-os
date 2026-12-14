import { Routes } from '@angular/router';
import { anonymousGuard, authGuard, contextSelectedGuard } from '@hos/shared/auth';
import { operationsRoutes } from '@hos/staff/feature-operations';

/** Top-level routes of the staff app. Feature pages are lazy children of the layout (operations: tasks 2.5, 2.6). */
export const staffShellRoutes: Routes = [
  {
    path: 'login',
    canActivate: [anonymousGuard],
    loadComponent: () => import('./login/login.page').then((m) => m.LoginPage),
    title: 'HospitalityOS',
  },
  {
    path: 'select-property',
    canActivate: [authGuard],
    loadComponent: () => import('./select-property/select-property.page').then((m) => m.SelectPropertyPage),
    title: 'HospitalityOS',
  },
  {
    path: '',
    canActivate: [authGuard, contextSelectedGuard],
    loadComponent: () => import('./layout/shell-layout.component').then((m) => m.ShellLayoutComponent),
    children: operationsRoutes,
  },
  { path: '**', redirectTo: '' },
];
