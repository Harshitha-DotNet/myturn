import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { Session } from '../core/session';

@Component({
  selector: 'app-staff-bar',
  imports: [RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header>
      <strong>MyTurn</strong>
      <nav aria-label="Staff pages">
        <a routerLink="/desk" routerLinkActive="on">Queue</a>
        <a routerLink="/report" routerLinkActive="on">Report</a>
        @if (session.me()?.role === 'Reception') { <a routerLink="/notes" routerLinkActive="on">Clinic notes</a> }
      </nav>
      <span class="who">{{ session.me()?.name }}</span>
      <button class="quiet" (click)="logout()">Log out</button>
    </header>
  `,
  styles: `
    header { background: var(--ink); color: #fff; display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem 1.25rem; padding: 0.5rem clamp(1rem, 4vw, 2.5rem); }
    strong { font-family: var(--display); font-size: 1.25rem; }
    nav { display: flex; gap: 0.25rem; flex: 1; }
    a { color: #cfe3e0; text-decoration: none; padding: 0.6rem 0.7rem; }
    a.on { color: #fff; box-shadow: inset 0 -3px var(--turn); }
    button { color: #fff; padding-inline: 0; }
    button:hover:not(:disabled) { border-color: transparent; }
    .who { color: #cfe3e0; }
    @media (max-width: 40rem) { .who { display: none; } nav { order: 3; flex-basis: 100%; margin-inline: -0.7rem; } button { margin-left: auto; } }
  `,
})
export class StaffBar {
  protected readonly session = inject(Session);
  private readonly router = inject(Router);
  protected async logout() { await this.session.logout(); await this.router.navigateByUrl('/'); }
}
