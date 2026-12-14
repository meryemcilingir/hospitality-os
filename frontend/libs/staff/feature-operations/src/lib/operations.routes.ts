import { Routes } from '@angular/router';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthStore, permissionGuard } from '@hos/shared/auth';
import { BOARD_PERMISSION, TIMELINE_PERMISSION } from '@hos/staff/data-access-operations';

/**
 * Operations pages under the staff shell. The shell layout provides `RoomBoardStore`, `TimelineStore` and
 * `BusinessDayStore`, so the pages share one live copy. Each page needs its permission (the API checks it again);
 * Command Center is the home page and shows only the parts the user may see.
 */
/** Property pages need a selected property; at organisation level they lead home (which explains what to do). */
const propertyGuard = () => inject(AuthStore).currentProperty() !== null || inject(Router).createUrlTree(['/']);

export const operationsRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./command-center/command-center.page').then((m) => m.CommandCenterPage),
    title: 'HospitalityOS',
  },
  {
    path: 'room-board',
    canActivate: [propertyGuard, permissionGuard(BOARD_PERMISSION)],
    loadComponent: () => import('./room-board/room-board.page').then((m) => m.RoomBoardPage),
    title: 'HospitalityOS',
  },
  {
    path: 'ops-timeline',
    canActivate: [propertyGuard, permissionGuard(TIMELINE_PERMISSION)],
    loadComponent: () => import('./ops-timeline/ops-timeline.page').then((m) => m.OpsTimelinePage),
    title: 'HospitalityOS',
  },
];
