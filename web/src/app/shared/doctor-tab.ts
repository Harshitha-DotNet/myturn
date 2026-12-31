import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output } from '@angular/core';
import { DoctorRow } from '../core/api';
import { LiveBoard } from '../core/live-board';

/** One doctor at the top of the desk. It watches that doctor's queue, so reception sees every room at once. */
@Component({
  selector: 'app-doctor-tab',
  providers: [LiveBoard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button [class.main]="chosen()" [class.free]="ready()" [attr.aria-pressed]="chosen()" (click)="pick.emit()">
      <span>{{ doctor().name }}, room {{ doctor().room }}</span><small aria-live="polite">{{ state() }}</small>
    </button>
  `,
  styles: `
    button { flex-direction: column; align-items: flex-start; line-height: 1.3; }
    small { font-weight: 500; font-size: 0.92rem; }
    .free small { background: var(--turn); color: var(--ink); border-radius: 0.3rem; padding: 0 0.4rem; font-weight: 600; }
  `,
})
export class DoctorTab {
  readonly doctor = input.required<DoctorRow>();
  readonly chosen = input(false);
  readonly pick = output<void>();
  private readonly live = inject(LiveBoard);

  /** The doctor has finished and somebody is waiting: time to call. */
  protected readonly ready = computed(() => { const b = this.live.board(); return !!b && !b.nowServing && b.waiting.length > 0; });
  protected readonly state = computed(() => {
    const b = this.live.board();
    if (!b) return this.doctor().queueId ? '' : 'Not open yet';
    if (b.nowServing) return `With number ${b.nowServing}`;
    return b.waiting.length ? `Free, call ${b.waiting[0].number}` : 'Free, nobody waiting';
  });

  constructor() { effect(() => { const code = this.doctor().joinCode; if (code) this.live.watch(code); }); }
}
