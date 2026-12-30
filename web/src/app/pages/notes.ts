import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Note, reason } from '../core/api';
import { StaffBar } from '../shared/staff-bar';

@Component({
  imports: [FormsModule, StaffBar, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-staff-bar />
    <main class="page">
      <div><h1>Clinic notes</h1><p class="soft">Patients' questions are answered with these notes, word for word. <a routerLink="/how-it-works">Try a question</a></p></div>
      <form class="panel" (ngSubmit)="save()">
        <h2>{{ editing().id ? 'Change this note' : 'New note' }}</h2>
        <label>Title <input name="title" [ngModel]="editing().title" (ngModelChange)="set({ title: $event })" maxlength="100" placeholder="Lost things" /></label>
        <label>What patients should know <textarea name="text" rows="3" [ngModel]="editing().text" (ngModelChange)="set({ text: $event })" maxlength="1000"></textarea></label>
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        <div class="row"><button class="main" [disabled]="!editing().title.trim() || !editing().text.trim()">Save note</button>
          @if (editing().id) { <button type="button" (click)="editing.set(blank)">Cancel</button> }</div>
      </form>
      <ul>
        @for (n of notes(); track n.id) {
          <li><div><strong>{{ n.title }}</strong><p>{{ n.text }}</p></div>
            <div class="row"><button class="quiet" (click)="editing.set(n); top()">Change</button><button class="quiet" (click)="remove(n)">Delete</button></div></li>
        }
      </ul>
    </main>
  `,
  styles: `
    ul { list-style: none; margin: 0; padding: 0; }
    li { display: flex; justify-content: space-between; gap: 1rem; padding: 0.8rem 0; border-top: 1px solid var(--line); }
    li .row { flex: none; flex-wrap: nowrap; }
    li p { max-width: 65ch; }
    @media (max-width: 40rem) { li { display: grid; } }
  `,
})
export class NotesPage {
  private readonly api = inject(Api);
  protected readonly blank: Note = { id: 0, title: '', text: '' };
  protected readonly notes = signal<Note[]>([]);
  protected readonly editing = signal<Note>(this.blank);
  protected readonly error = signal('');
  constructor() { void this.load(); }
  private async load() { this.notes.set(await this.api.get<Note[]>('notes')); }
  protected set(change: Partial<Note>) { this.editing.update((n) => ({ ...n, ...change })); }
  protected top() { scrollTo({ top: 0, behavior: 'smooth' }); }
  protected async save() {
    const { id, title, text } = this.editing();
    this.error.set('');
    try {
      await (id ? this.api.put(`notes/${id}`, { title, text }) : this.api.post('notes', { title, text }));
      this.editing.set(this.blank);
      await this.load();
    } catch (e) { this.error.set(reason(e)); }
  }
  protected async remove(note: Note) {
    this.error.set('');
    try { await this.api.delete(`notes/${note.id}`); await this.load(); } catch (e) { this.error.set(reason(e)); }
  }
}
