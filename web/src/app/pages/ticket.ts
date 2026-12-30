import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Api, MyTicket, reason, Status } from '../core/api';
import { LiveBoard } from '../core/live-board';
import { clock, peopleWords, waitWords } from '../core/words';
import { AskClinic } from '../shared/ask-clinic';

/** With this many people before you, it is time to walk back. */
const COME_BACK_AT = 2;

@Component({
  imports: [AskClinic],
  providers: [LiveBoard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.called]': "status() === 'Called'" },
  template: `
    <main class="phone">
      @if (ticket(); as t) {
        @if (live.board(); as b) {
          <p class="top"><span>{{ b.clinic }}</span><span>{{ b.doctor }}, room {{ b.room }}</span></p>

          <section class="ticket" aria-live="polite">
            <p>{{ t.name }}, your number is</p>
            <p class="number">{{ t.number }}</p>
            @switch (status()) {
              @case ('Called') { <h1>It's your turn. Go to room {{ b.room }}.</h1> }
              @case ('Waiting') {
                @if (ahead() <= comeBackAt) { <p class="back">Please come back now</p> }
                <h1>{{ people() }}</h1>
                <p class="wait">{{ wait() }}</p>
              }
              @case ('Missed') {
                <h1>You missed your turn</h1>
                <p>You haven't lost your place. When you are in the clinic, tap the button and you go in after the next two people.</p>
                <button class="turn" [disabled]="busy()" (click)="send('return')">I'm here</button>
              }
              @case ('Done') { <h1>You've been seen</h1><p>Thank you for waiting. Get well soon.</p> }
              @case ('Left') { <h1>You're not in the queue any more</h1><p>To see the doctor today, please speak to reception.</p> }
            }
          </section>

          @if (status() === 'Waiting') {
            @if (b.delayedUntil) {
              <p class="notice"><strong>The doctor is delayed until about {{ clock(b.delayedUntil) }}.</strong> {{ b.delayReason }} The time above already includes this.</p>
            }
            <section class="line" aria-label="The line">
              <ol>
                <li class="in"><span>In the room</span><b class="number">{{ b.nowServing ?? 'Nobody' }}</b></li>
                @if (hidden() > 0) { <li class="soft">and {{ hidden() }} more</li> }
                @for (p of before(); track p.number) { <li><b class="number">{{ p.number }}</b></li> }
                <li class="you"><span>You</span><b class="number">{{ t.number }}</b></li>
              </ol>
            </section>
          }

          @if (!live.online()) { <p class="notice" role="status">No connection. Your place is safe, and this page updates when the signal returns.</p> }
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }

          @if (status() === 'Waiting' || status() === 'Missed') {
            <app-ask-clinic />
            @if (leaving()) {
              <div class="panel"><p>Give up your place? Your number goes and can't be brought back from this page.</p>
                <div class="row"><button [disabled]="busy()" (click)="send('leave')">Yes, leave the queue</button><button class="main" (click)="leaving.set(false)">Stay</button></div></div>
            } @else { <button class="quiet" (click)="leaving.set(true)">Leave the queue</button> }
          }
        }
      } @else if (error()) { <h1>We can't show this number</h1><p>{{ error() }}</p> } @else { <p class="soft">Loading…</p> }
    </main>
  `,
  styles: `
    :host { display: block; min-height: 100dvh; transition: background 0.4s; }
    :host(.called) { background: var(--turn); }
    .top { display: flex; justify-content: space-between; gap: 1rem; flex-wrap: wrap; font-size: 0.95rem; }
    .ticket { background: var(--paper); border-radius: 1.2rem; padding: 1.6rem 1.5rem 1.7rem; display: grid; gap: 0.6rem; justify-items: center; text-align: center;
      mask: radial-gradient(circle 0.9rem at 0 9.6rem, #0000 97%, #000) left / 51% 100% no-repeat, radial-gradient(circle 0.9rem at 100% 9.6rem, #0000 97%, #000) right / 51% 100% no-repeat; }
    .ticket > .number { font-size: 7.4rem; line-height: 0.95; font-weight: 750; margin-bottom: 0.7rem; }
    .ticket h1 { font-size: 1.75rem; }
    .wait { font-size: 1.2rem; }
    .back { background: var(--turn); border-radius: 0.6rem; padding: 0.45rem 1rem; font-weight: 700; font-size: 1.15rem; }
    .ticket .turn { font-size: 1.2rem; min-height: 3.4rem; padding-inline: 2.5rem; margin-top: 0.4rem; }
    .line ol { list-style: none; margin: 0; padding: 0 0 0.4rem; display: flex; align-items: flex-end; gap: 0.4rem; flex-wrap: wrap; }
    .line li { display: grid; justify-items: center; flex: none; font-size: 0.85rem; }
    .line b { background: var(--paper); border-radius: 0.5rem; min-width: 2.5rem; padding: 0.3rem 0.5rem; text-align: center; font-size: 1.1rem; }
    .line .in b { background: var(--ink); color: #fff; }
    .line .you b { background: var(--turn); }
    .quiet { justify-self: center; }
  `,
})
export class TicketPage {
  readonly secret = input.required<string>();
  private readonly api = inject(Api);
  private readonly title = inject(Title);
  protected readonly live = inject(LiveBoard);
  protected readonly comeBackAt = COME_BACK_AT;
  protected readonly clock = clock;

  protected readonly ticket = signal<MyTicket | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly leaving = signal(false);

  private readonly index = computed(() => this.live.board()?.waiting.findIndex((p) => p.number === this.ticket()?.number) ?? -1);

  /** The board answers "waiting or called" by itself. For the rest, the server is asked (see below). */
  protected readonly status = computed<Status | null>(() => {
    const ticket = this.ticket();
    if (!ticket) return null;
    if (this.live.board()?.nowServing === ticket.number) return 'Called';
    if (this.index() >= 0) return 'Waiting';
    return ticket.status;
  });
  protected readonly ahead = computed(() => this.index());
  /** A long line does not fit on a phone, so only the last few people before you are drawn. */
  protected readonly hidden = computed(() => Math.max(0, this.index() - 3));
  protected readonly before = computed(() => this.live.board()!.waiting.slice(this.hidden(), Math.max(0, this.index())));
  protected readonly people = computed(() => peopleWords(this.ahead()));
  protected readonly wait = computed(() => waitWords(this.live.board()!.waiting[this.index()]));

  constructor() {
    effect(() => void this.load(this.secret()));

    // Our number is not in the room and not in the line: we were seen, or we missed it. Ask which.
    effect(() => {
      const board = this.live.board();
      const ticket = this.ticket();
      if (!board || !ticket || board.version <= ticket.board.version) return;
      if (this.index() < 0 && board.nowServing !== ticket.number) void this.load(ticket.secret);
    });

    effect(() => {
      const status = this.status();
      if (status === 'Called') navigator.vibrate?.([300, 150, 300, 150, 600]);
      this.title.setTitle(status === 'Called' ? "It's your turn!" : status === 'Waiting' ? `${this.ahead()} before you` : 'MyTurn');
    });
  }

  private async load(secret: string) {
    try { this.show(await this.api.get<MyTicket>(`tickets/${secret}`)); } catch (e) { this.error.set(reason(e)); }
  }

  protected async send(action: 'return' | 'leave') {
    this.busy.set(true);
    this.error.set('');
    try { this.show(await this.api.post<MyTicket>(`tickets/${this.secret()}/${action}`)); } catch (e) { this.error.set(reason(e)); }
    this.leaving.set(false);
    this.busy.set(false);
  }

  private show(ticket: MyTicket) {
    this.ticket.set(ticket);
    this.live.watch(ticket.board.joinCode, ticket.board);
  }
}
