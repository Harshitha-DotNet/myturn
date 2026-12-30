import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main>
      <div class="words">
        <p class="brand">MyTurn</p>
        <h1>Wait anywhere. Come back when it's your turn.</h1>
        <p>Scan the code in the clinic, keep your place in the line, and watch it move on your phone. Nothing to install.</p>
        <div class="row">
          <a class="button staff" routerLink="/login">Staff login</a>
          <a class="button" routerLink="/how-it-works">How the questions work</a>
        </div>
        <p class="soft">Are you a patient? Scan the QR code on the waiting room screen to start.</p>
      </div>
      <div class="ticket" aria-hidden="true"><span>Your number</span><b class="number">24</b><span>9 people before you</span></div>
    </main>
  `,
  styles: `
    main { min-height: 100dvh; display: grid; grid-template-columns: 1.2fr 1fr; align-items: center; gap: 2rem; padding: 2rem clamp(1.25rem, 7vw, 7rem); }
    .words { display: grid; gap: 1.25rem; max-width: 34rem; }
    .brand { font: 700 1.3rem var(--display); }
    h1 { font-size: clamp(2.4rem, 1.4rem + 4vw, 4.2rem); }
    .staff { background: var(--ink); color: #fff; border-color: var(--ink); }
    .ticket { justify-self: center; background: var(--turn); padding: 2.2rem 3.4rem; display: grid; justify-items: center; rotate: 5deg;
      mask: radial-gradient(circle 1.1rem at 0 50%, #0000 98%, #000) left / 51% 100% no-repeat, radial-gradient(circle 1.1rem at 100% 50%, #0000 98%, #000) right / 51% 100% no-repeat; border-radius: 1rem; }
    .ticket b { font-size: clamp(7rem, 16vw, 13rem); line-height: 1; font-weight: 750; }
    @media (max-width: 48rem) { main { grid-template-columns: 1fr; } .ticket { order: -1; justify-self: start; padding: 1.2rem 2.4rem; } .ticket b { font-size: 6rem; } }
  `,
})
export class HomePage {}
