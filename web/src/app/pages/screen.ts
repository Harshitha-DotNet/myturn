import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { LiveBoard } from '../core/live-board';
import { clock } from '../core/words';
import { Qr } from '../shared/qr';

@Component({
  imports: [Qr],
  providers: [LiveBoard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (live.board(); as b) {
      <main>
        <header><strong>{{ b.clinic }}</strong><span>{{ b.doctor }}, {{ b.speciality }}</span></header>
        <section class="now" [class.on]="b.nowServing" aria-live="polite">
          @if (b.nowServing) { <p>Now, room {{ b.room }}</p><p class="number">{{ b.nowServing }}</p> }
          @else { <p class="idle">{{ b.open ? 'Please wait. The next number appears here.' : 'Closed for today.' }}</p> }
        </section>
        <aside>
          <h2>Next</h2>
          <ol>@for (p of next(); track p.number) { <li class="number">{{ p.number }}</li> } @empty { <li class="none">Nobody is waiting</li> }</ol>
          @if (more() > 0) { <p>and {{ more() }} more</p> }
        </aside>
        <footer>
          <div class="qr"><app-qr [code]="b.joinCode" /></div>
          <div>
            @if (b.delayedUntil) { <p class="delay">The doctor is delayed until about {{ clock(b.delayedUntil) }}. {{ b.delayReason }}</p> }
            <p class="scan">Scan to get your number and wait where you like.</p>
            <p>No phone? Reception adds you.</p>
          </div>
        </footer>
      </main>
    }
  `,
  styles: `
    main { min-height: 100dvh; background: var(--ink); color: #fff; display: grid; grid-template: auto 1fr auto / 1fr minmax(14rem, 24vw); gap: clamp(1rem, 2.5vw, 2.5rem); padding: clamp(1rem, 2.5vw, 2.5rem); }
    header { grid-column: 1 / -1; display: flex; flex-wrap: wrap; justify-content: space-between; gap: 0.5rem 2rem; font: 600 clamp(1.1rem, 2vw, 1.8rem) var(--display); }
    header span { color: #b9d4d0; font-weight: 500; }
    .now { border-radius: 1.5rem; background: #155254; display: grid; place-content: center; text-align: center; padding: 1rem; }
    .now.on { background: var(--turn); color: var(--ink); }
    .now p { font: 650 clamp(1.4rem, 3.2vw, 3rem) var(--display); }
    .now .number { font-size: clamp(8rem, 27vw, 26rem); line-height: 0.88; font-weight: 750; }
    .now .idle { font-size: clamp(1.4rem, 3vw, 2.6rem); max-width: 18ch; }
    aside h2 { font-size: clamp(1.2rem, 2vw, 1.9rem); color: #b9d4d0; }
    ol { list-style: none; margin: 0.4rem 0 0; padding: 0; }
    li { font-size: clamp(2rem, 5vw, 4.6rem); line-height: 1.18; font-weight: 650; border-bottom: 1px solid #2a6263; }
    li.none { font-size: 1.2rem; font-weight: 400; border: 0; }
    footer { grid-column: 1 / -1; display: flex; align-items: center; gap: 1.5rem; font-size: clamp(1rem, 1.5vw, 1.4rem); }
    .qr { width: clamp(7rem, 12vw, 12rem); flex: none; }
    .scan { font: 650 clamp(1.2rem, 2.4vw, 2.2rem)/1.2 var(--display); }
    .delay { color: var(--turn); font-weight: 600; margin-bottom: 0.4rem; }
    @media (max-width: 40rem) { main { grid-template-columns: 1fr; } }
  `,
})
export class ScreenPage {
  readonly code = input.required<string>();
  protected readonly live = inject(LiveBoard);
  protected readonly clock = clock;
  protected readonly next = computed(() => this.live.board()?.waiting.slice(0, 5) ?? []);
  protected readonly more = computed(() => (this.live.board()?.waiting.length ?? 0) - 5);
  constructor() { effect(() => this.live.watch(this.code())); }
}
