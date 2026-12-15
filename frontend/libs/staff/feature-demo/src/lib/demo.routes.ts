import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { DemoStore } from './demo.store';

/**
 * The public demo (tasks 2.10, 2.11), outside the staff shell and without a staff session: `/demo` is the demo shell
 * when this browser has a sandbox, else the start page.
 */
export const demoRoutes: Routes = [
  {
    path: 'demo/isolation',
    canMatch: [() => inject(DemoStore).sandbox() !== null],
    loadComponent: () => import('./isolation/isolation-playground.page').then((m) => m.IsolationPlaygroundPage),
    title: 'HospitalityOS — Tenant Isolation Playground',
  },
  { path: 'demo/isolation', redirectTo: 'demo' },
  {
    path: 'demo',
    canMatch: [() => inject(DemoStore).sandbox() !== null],
    loadComponent: () => import('./shell/demo-shell.page').then((m) => m.DemoShellPage),
    title: 'HospitalityOS — Live demo',
  },
  {
    path: 'demo',
    loadComponent: () => import('./start/demo-start.page').then((m) => m.DemoStartPage),
    title: 'HospitalityOS — Live demo',
  },
];
