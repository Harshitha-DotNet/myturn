import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Explained, reason } from '../core/api';

@Component({
  imports: [FormsModule, DecimalPipe, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="page">
      <a routerLink="/">MyTurn</a>
      <div class="intro">
        <h1>How a computer finds the right note</h1>
        <p>Patients use their own words. The clinic's notes use others. Type a question and watch each real step between the two.</p>
      </div>
      <form class="panel" (ngSubmit)="run(question())">
        <label for="q">A patient's question</label>
        <div class="line"><input id="q" name="q" [(ngModel)]="question" maxlength="300" autocomplete="off" /><button class="main" [disabled]="busy() || question().trim().length < 2">Show the steps</button></div>
        <div class="row">@for (e of examples; track e) { <button type="button" (click)="run(e)">{{ e }}</button> }</div>
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      </form>

      @if (steps(); as s) {
        <section>
          <h2>1. Cut the text into pieces</h2>
          <p>A model can't read letters. It has a list of about 30,000 word pieces, and each piece has a number. A rare word becomes several pieces, marked with ##. These pieces are called <strong>tokens</strong>.</p>
          <div class="pieces">@for (p of s.pieces; track $index) { <span><b>{{ p.text }}</b><small>{{ p.id }}</small></span> }</div>
        </section>

        <section>
          <h2>2. Turn the meaning into 384 numbers</h2>
          <p>A small trained model reads all the pieces together and answers with 384 numbers. This list is called an <strong>embedding</strong>. One number alone means nothing to us. Texts with a similar meaning get similar lists.</p>
          <div class="numbers" role="img" [attr.aria-label]="'384 coloured squares, one for each number. The first three are ' + firstThree()">
            @for (n of s.numbers; track $index) { <i [style.background]="colour(n)" [title]="'Number ' + ($index + 1) + ': ' + n.toFixed(3)"></i> }
          </div>
          <p class="soft key"><i style="background: #c2571a"></i> below zero <i style="background: #dfe5e4"></i> near zero <i style="background: #12706c"></i> above zero. The list starts {{ firstThree() }} …</p>
        </section>

        <section>
          <h2>3. Compare it with every clinic note</h2>
          <p>Each note already has its own 384 numbers in SQL Server. The database measures how closely the lists point the same way: 1.00 is the same, 0 is unrelated. This is <strong>vector search</strong>.</p>
          <ol class="bars">
            @for (m of s.matches; track m.title) {
              <li [class.first]="$first && m.similarity >= s.minimum" [title]="m.text"><span>{{ m.title }}</span><i><b [style.width.%]="positive(m.similarity) * 100"></b><u [style.left.%]="s.minimum * 100"></u></i><span>{{ m.similarity | number: '1.2-2' }}</span></li>
            }
          </ol>
          <p class="soft">The upright line is the minimum, {{ s.minimum | number: '1.2-2' }}. Below it, we don't guess.</p>
        </section>

        <section>
          <h2>4. Show the note, or send the person to reception</h2>
          @if (s.health) { <p class="result"><strong>This question is about health,</strong> so a plain list of words sends the patient to a person. The search result is not used.</p> }
          @else if (best(); as b) { <p class="result"><strong>{{ b.title }}</strong><br />{{ b.text }}</p> }
          @else { <p class="result"><strong>Nothing is close enough.</strong> The patient is asked to speak to reception.</p> }
          <p>MyTurn stops here. The patient reads the clinic's own words, so nothing is made up.</p>
        </section>

        <section class="next">
          <h2>What would make this RAG?</h2>
          <p>Steps 1 to 4 are the <em>retrieval</em> in retrieval-augmented generation. One step is missing: a large language model that writes an answer from the notes. This is the prompt it would get. <strong>MyTurn doesn't send it anywhere.</strong></p>
          <pre>{{ s.prompt }}</pre>
          <p>A large language model also starts by cutting text into tokens and turning them into lists of numbers. Then it does something this small model can't: it predicts the next token, again and again, until the answer is complete.</p>
        </section>
      }
    </main>
  `,
  styles: `
    .page { width: min(56rem, 100%); }
    .intro, section { display: grid; gap: 0.8rem; } .intro p, section > p { max-width: 65ch; }
    section { border-top: 2px solid var(--ink); padding-top: 1.1rem; }
    .line { display: flex; gap: 0.5rem; }
    .pieces { display: flex; flex-wrap: wrap; gap: 0.4rem; }
    .pieces span { background: var(--paper); border-radius: 0.5rem; padding: 0.35rem 0.7rem; display: grid; justify-items: center; }
    .pieces small { color: var(--ink-soft); font-variant-numeric: tabular-nums; }
    .numbers { display: grid; grid-template-columns: repeat(48, 1fr); gap: 2px; }
    .numbers i { aspect-ratio: 1; border-radius: 2px; }
    .key { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; } .key i { width: 0.9rem; height: 0.9rem; border-radius: 2px; }
    .bars { list-style: none; margin: 0; padding: 0; }
    .bars li { display: grid; grid-template-columns: minmax(8rem, 15rem) 1fr 3rem; gap: 0.8rem; align-items: center; padding: 0.12rem 0; font-variant-numeric: tabular-nums; }
    .bars li.first { font-weight: 700; }
    .bars i { position: relative; display: block; height: 1.1rem; } .bars b { display: block; height: 100%; background: #93b5b1; border-radius: 0 4px 4px 0; }
    .bars .first b { background: var(--teal); } .bars u { position: absolute; top: -0.2rem; bottom: -0.2rem; width: 2px; background: var(--ink); }
    .result { background: var(--paper); border-radius: 0.8rem; padding: 1rem 1.2rem; }
    pre { white-space: pre-wrap; background: var(--ink); color: #e6efed; border-radius: 0.8rem; padding: 1.1rem 1.2rem; margin: 0; font-size: 0.92rem; line-height: 1.5; }
    @media (max-width: 40rem) { .numbers { grid-template-columns: repeat(24, 1fr); } .line { display: grid; } }
  `,
})
export class HowItWorksPage {
  private readonly api = inject(Api);
  protected readonly examples = ['Is there a chemist here?', 'I am thirsty', 'Where can I leave my bike?', 'Who won the match?', 'I feel dizzy'];
  protected readonly question = signal('Where do I collect my reports?');
  protected readonly steps = signal<Explained | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly best = computed(() => this.steps()!.matches.find((m) => m.similarity >= this.steps()!.minimum));
  protected readonly firstThree = computed(() => this.steps()!.numbers.slice(0, 3).map((n) => n.toFixed(3)).join(', '));
  protected readonly positive = (n: number) => Math.max(0, n);

  constructor() { void this.run(this.question()); }

  /** Two colours with grey in the middle. Most numbers are smaller than 0.12, so that is full strength. */
  protected colour(n: number): string {
    const strength = Math.round(Math.min(1, Math.abs(n) / 0.12) * 100);
    return `color-mix(in oklab, ${n < 0 ? '#c2571a' : '#12706c'} ${strength}%, #dfe5e4)`;
  }

  protected async run(question: string) {
    this.question.set(question);
    this.busy.set(true);
    this.error.set('');
    try { this.steps.set(await this.api.post<Explained>('ask/explain', { question })); } catch (e) { this.error.set(reason(e)); }
    this.busy.set(false);
  }
}
