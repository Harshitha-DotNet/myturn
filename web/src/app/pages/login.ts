import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api, reason } from '../core/api';
import { Session } from '../core/session';

@Component({
  imports: [FormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="phone">
      <a routerLink="/">MyTurn</a>
      <h1>Staff login</h1>
      <form class="panel" (ngSubmit)="login()">
        <label>Email <input name="email" type="email" autocomplete="username" [(ngModel)]="email" required /></label>
        <label>Password <input name="password" type="password" autocomplete="current-password" [(ngModel)]="password" required /></label>
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        <button class="main" [disabled]="busy()">Log in</button>
      </form>
      @if (demo()) {
        <section class="panel">
          <h2>Demo accounts</h2>
          <p class="soft">The password is {{ demoPassword }}. Choose one to fill in the form.</p>
          @for (a of accounts; track a.email) { <button type="button" (click)="use(a.email)">{{ a.name }}</button> }
        </section>
      }
    </main>
  `,
})
export class LoginPage {
  private readonly session = inject(Session);
  private readonly router = inject(Router);
  protected readonly demoPassword = 'MyTurn-demo-1';
  protected readonly accounts = [
    { email: 'desk@myturn.demo', name: 'Asha, reception' },
    { email: 'meera@myturn.demo', name: 'Dr. Meera Rao' },
    { email: 'arjun@myturn.demo', name: 'Dr. Arjun Das' },
  ];
  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly demo = signal(false);

  constructor() {
    void inject(Api).get<{ demo: boolean }>('about').then((about) => this.demo.set(about.demo));
  }
  protected use(email: string) { this.email.set(email); this.password.set(this.demoPassword); }
  protected async login() {
    this.busy.set(true);
    this.error.set('');
    try {
      await this.session.login(this.email(), this.password());
      await this.router.navigateByUrl('/desk');
    } catch (e) { this.error.set(reason(e)); }
    this.busy.set(false);
  }
}
