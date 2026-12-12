import { Routes } from '@angular/router';
import { anonymousGuard, authGuard, contextSelectedGuard } from '@hos/shared/auth';

/** Top-level routes of the staff app. Role shells (front desk, housekeeping, …) join as lazy children of the layout. */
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
    children: [
      {
        path: '',
        loadComponent: () => import('./dashboard/dashboard.page').then((m) => m.DashboardPage),
        title: 'HospitalityOS',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
