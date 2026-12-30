import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, Board, MyTicket, reason } from '../core/api';

@Component({
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="phone">
      @if (board(); as b) {
        <p class="soft">{{ b.clinic }}</p>
        <h1>{{ b.doctor }}</h1>
        <p>{{ b.speciality }}, room {{ b.room }}</p>
        @if (b.open) {
          <p class="now">{{ people() }}</p>
          <form class="panel" (ngSubmit)="join()">
            <label>Your name <input name="name" autocomplete="name" maxlength="60" [(ngModel)]="name" required /></label>
            <p class="soft">Only the clinic staff see it, and it is erased the next day.</p>
            @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
            <button class="turn" [disabled]="busy() || !name().trim()">Get my number</button>
          </form>
        } @else { <p class="notice">This queue is closed for today. Please ask reception.</p> }
      } @else if (error()) {
        <h1>This code has expired</h1>
        <p>Scan the QR code on the waiting room screen again. It changes every day.</p>
      } @else { <p class="soft">Loading…</p> }
    </main>
  `,
  styles: `.now { font: 650 1.35rem/1.25 var(--display); } button { font-size: 1.15rem; min-height: 3.4rem; }`,
})
export class JoinPage {
  readonly code = input.required<string>();
  private readonly api = inject(Api);
  private readonly router = inject(Router);

  /** Made once per visit. If the answer gets lost and the person taps again, the server gives the same number back. */
  private readonly requestId = crypto.randomUUID?.() ?? fallbackId();

  protected readonly board = signal<Board | null>(null);
  protected readonly name = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly people = computed(() => {
    const n = this.board()!.waiting.length;
    return n === 0 ? 'Nobody is waiting' : n === 1 ? '1 person is waiting' : `${n} people are waiting`;
  });

  constructor() {
    effect(() => {
      const code = this.code();
      const saved = localStorage.getItem(`myturn:${code}`);
      if (saved) { void this.router.navigate(['/ticket', saved], { replaceUrl: true }); return; } // scanned again: same number
      this.api.get<Board>(`boards/${code}`).then((b) => this.board.set(b), (e) => this.error.set(reason(e)));
    });
  }

  protected async join() {
    this.busy.set(true);
    this.error.set('');
    try {
      const ticket = await this.api.post<MyTicket>(`boards/${this.code()}/join`, { name: this.name(), requestId: this.requestId });
      localStorage.setItem(`myturn:${this.code()}`, ticket.secret);
      await this.router.navigate(['/ticket', ticket.secret], { replaceUrl: true });
    } catch (e) { this.error.set(reason(e)); }
    this.busy.set(false);
  }
}

/** randomUUID only exists on https and localhost, and a clinic may test this over plain http on its own Wi-Fi. */
function fallbackId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  const hex = [...bytes].map((b) => b.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
