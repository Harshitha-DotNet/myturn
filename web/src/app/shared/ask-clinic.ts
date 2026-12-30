import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Answer, Api, reason } from '../core/api';

@Component({
  selector: 'app-ask-clinic',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel">
      <h2>Ask the clinic</h2>
      <form (ngSubmit)="ask(question())">
        <label for="question">Your question</label>
        <div class="line">
          <input id="question" name="question" [ngModel]="question()" (ngModelChange)="question.set($event)" maxlength="300" placeholder="Where do I collect my reports?" autocomplete="off" />
          <button class="main" [disabled]="busy() || question().trim().length < 2">Ask</button>
        </div>
      </form>
      <div aria-live="polite">
        @if (answer(); as a) {
          @if (a.health) {
            <p class="notice"><strong>Please speak to a staff member.</strong> If you feel unwell, tell the nearest one now. This page can't give medical advice.</p>
          } @else if (a.note) {
            <p class="found"><strong>{{ a.note.title }}</strong><br />{{ a.note.text }}</p>
            <p class="soft small">From the clinic's own notes. Not what you meant? Ask reception.</p>
          } @else {
            <p class="notice">The clinic's notes don't cover that. Please ask reception.</p>
          }
        }
        @if (error()) { <p class="error">{{ error() }}</p> }
      </div>
    </section>
  `,
  styles: `
    .line { display: flex; gap: 0.5rem; }
    .found { border-left: 4px solid var(--teal); padding-left: 0.9rem; }
    .small { font-size: 0.92rem; margin-top: 0.5rem; }
  `,
})
export class AskClinic {
  private readonly api = inject(Api);
  protected readonly question = signal('');
  protected readonly answer = signal<Answer | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  protected async ask(question: string) {
    this.busy.set(true);
    this.error.set('');
    this.answer.set(null);
    try { this.answer.set(await this.api.post<Answer>('ask', { question })); } catch (e) { this.error.set(reason(e)); }
    this.busy.set(false);
  }
}
