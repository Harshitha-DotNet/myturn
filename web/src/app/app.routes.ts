import { inject } from '@angular/core';
import { CanActivateFn, Router, Routes } from '@angular/router';
import { Session } from './core/session';

const staffOnly: CanActivateFn = async () => (await inject(Session).load()) !== null || inject(Router).parseUrl('/login');

export const routes: Routes = [
  // Patients: no login
  { path: 'join/:code', title: 'Join the queue', loadComponent: () => import('./pages/join').then((m) => m.JoinPage) },
  { path: 'ticket/:secret', title: 'My turn', loadComponent: () => import('./pages/ticket').then((m) => m.TicketPage) },
  { path: 'screen/:code', title: 'Waiting room', loadComponent: () => import('./pages/screen').then((m) => m.ScreenPage) },
  { path: 'how-it-works', title: 'How it works', loadComponent: () => import('./pages/how-it-works').then((m) => m.HowItWorksPage) },
  // Staff
  { path: 'login', title: 'Staff login', loadComponent: () => import('./pages/login').then((m) => m.LoginPage) },
  { path: 'desk', title: 'Queue', canActivate: [staffOnly], loadComponent: () => import('./pages/desk').then((m) => m.DeskPage) },
  { path: 'report', title: 'Report', canActivate: [staffOnly], loadComponent: () => import('./pages/report').then((m) => m.ReportPage) },
  { path: 'notes', title: 'Clinic notes', canActivate: [staffOnly], loadComponent: () => import('./pages/notes').then((m) => m.NotesPage) },
  { path: '', pathMatch: 'full', title: 'MyTurn', loadComponent: () => import('./pages/home').then((m) => m.HomePage) },
  { path: '**', redirectTo: '' },
];
