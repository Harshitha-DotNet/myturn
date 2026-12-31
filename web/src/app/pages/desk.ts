import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, Desk, DoctorRow, Person, reason, statusOf } from '../core/api';
import { LiveBoard } from '../core/live-board';
import { Session } from '../core/session';
import { clock, waitWords } from '../core/words';
import { DoctorTab } from '../shared/doctor-tab';
import { Qr } from '../shared/qr';
import { StaffBar } from '../shared/staff-bar';

/** The working page. Reception sees every doctor and runs the line. A doctor sees their own queue and says when a visit is finished. */
@Component({
  imports: [FormsModule, StaffBar, DoctorTab, Qr],
  providers: [LiveBoard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-staff-bar />
    <main class="page">
      @if (reception()) { <div class="row tabs">
        @for (d of doctors(); track d.id) {
          <app-doctor-tab [doctor]="d" [chosen]="d.id === chosen()?.id" (pick)="choose(d)" />
        }
      </div> }
      <p class="sr" aria-live="polite">{{ message() }}</p>
      @if (message()) { <p class="notice">{{ message() }}</p> }

      @if (chosen() && !chosen()!.queueId) {
        <section class="panel"><h1>Today's queue is not open yet</h1><p>Opening it creates today's QR code.</p><div><button class="main" (click)="open()">Open today's queue</button></div></section>
      }

      @if (desk(); as d) {
        <div class="columns">
          <section class="room" [class.busy]="current()">
            @if (current(); as c) {
              <p>In room {{ d.board.room }}</p>
              <p class="number">{{ c.number }}</p>
              <p class="name">{{ c.name }}</p>
              <p>Called at {{ clock(c.calledAt!) }}</p>
            } @else {
              <p class="name free">Room {{ d.board.room }} is free</p>
              @if (waiting()[0]; as n) { <p>{{ reception() ? n.name + ' is next.' : 'Reception can see this and calls number ' + n.number + '.' }}</p> } @else { <p>Nobody is waiting.</p> }
            }
            <!-- Every button has one owner: the doctor finishes, and reception calls. -->
            <div class="buttons">
              @if (current(); as c) {
                @if (reception()) {
                  <p>{{ d.board.doctor }} presses “Finished” when the visit is over.</p>
                  <button [disabled]="busy()" (click)="send('tickets/' + c.number + '/missed')">Did not come</button>
                } @else {
                  <button class="main big" [disabled]="busy()" (click)="send('tickets/' + c.number + '/finish')">Finished</button>
                }
              } @else if (reception() && waiting().length) {
                <button class="main big" [disabled]="busy()" (click)="send('next')">Call {{ waiting()[0].number }}</button>
              }
            </div>
          </section>

          <section class="panel">
            <h2>Running late?</h2>
            @if (d.board.delayedUntil) {
              <p>Delayed until about <strong>{{ clock(d.board.delayedUntil) }}</strong>. {{ d.board.delayReason }}</p>
              <div><button [disabled]="busy()" (click)="endDelay()">The doctor is back</button></div>
            } @else {
              <label>Reason patients will see <input name="why" [(ngModel)]="why" maxlength="200" placeholder="Emergency in the ward" /></label>
              <div class="row">@for (m of [10, 20, 45]; track m) { <button [disabled]="busy()" (click)="delay(m)">{{ m }} minutes</button> }</div>
            }
          </section>

          @if (reception()) {
            <section class="panel">
              <h2>Add someone without a phone</h2>
              <form (ngSubmit)="add()"><label>Name <input name="name" [(ngModel)]="name" maxlength="60" autocomplete="off" /></label>
                <div><button [disabled]="busy() || !name().trim()">Give them a number</button></div></form>
            </section>
            <section class="panel qr">
              <app-qr [code]="d.board.joinCode" />
              <div><h2>Today's code</h2>
                <p><a [href]="'/screen/' + d.board.joinCode" target="_blank" rel="noopener">Open the waiting room screen</a></p>
                <p><a [href]="'/join/' + d.board.joinCode" target="_blank" rel="noopener">Open the patient page</a></p></div>
            </section>
          }
        </div>

        <section class="panel">
          <h2>{{ waiting().length }} waiting, {{ d.seen }} seen today</h2>
          <ul>
            @for (p of waiting(); track p.number; let i = $index) {
              <li>
                <b class="number">{{ p.number }}</b>
                <span class="who">{{ p.name }} @if (p.urgentReason) { <em>Urgent: {{ p.urgentReason }}</em> }</span>
                <span class="soft">{{ wait(d, i) }}</span>
                @if (reception()) { <span class="row">
                  @if (!p.urgentReason) { <button class="quiet" (click)="urgentFor.set(urgentFor() === p.number ? null : p.number)">Urgent</button> }
                  <button class="quiet" [disabled]="busy()" (click)="send('tickets/' + p.number + '/leave')" [attr.aria-label]="'Remove ' + p.number">Remove</button>
                </span> }
                @if (urgentFor() === p.number) {
                  <form class="why" (ngSubmit)="urgent(p.number)"><label>Why does {{ p.name }} go first? <input name="reason" [(ngModel)]="urgentReason" maxlength="200" /></label>
                    <button class="main" [disabled]="busy() || !urgentReason().trim()">Move to the front</button></form>
                }
              </li>
            } @empty { <li class="none soft">Nobody is waiting.</li> }
          </ul>
        </section>

        @if (missed().length) {
          <section class="panel"><h2>Did not come</h2><ul>
            @for (p of missed(); track p.number) {
              <li><b class="number">{{ p.number }}</b><span class="who">{{ p.name }}</span><span></span>@if (reception()) { <button [disabled]="busy()" (click)="send('tickets/' + p.number + '/return')">They're here</button> }</li>
            }</ul></section>
        }
      }
    </main>
  `,
  styles: `
    .columns { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(19rem, 100%), 1fr)); gap: 1.25rem; }
    .room { grid-row: span 2; background: var(--ink); color: #fff; border-radius: 1rem; padding: 1.5rem; display: grid; gap: 0.4rem; align-content: start; }
    .room .number { font-size: 7rem; line-height: 0.95; font-weight: 750; color: var(--turn); }
    .room .name { font: 600 1.4rem/1.2 var(--display); }
    .room .free { font-size: 2rem; color: var(--turn); }
    .buttons { display: grid; gap: 0.6rem; margin-top: 1rem; }
    .buttons .main { background: var(--turn); border-color: var(--turn); color: var(--ink); }
    .buttons .big { font-size: 1.3rem; min-height: 4rem; }
    .qr { grid-template-columns: 7rem 1fr; align-items: center; }
    ul { list-style: none; margin: 0; padding: 0; }
    li { display: grid; grid-template-columns: 3rem minmax(8rem, 1fr) minmax(9rem, 1fr) auto; gap: 0.25rem 1rem; align-items: center; padding: 0.35rem 0; border-top: 1px solid var(--mist); }
    li b { font-size: 1.4rem; }
    li.none { display: block; }
    em { font-style: normal; color: var(--alert); font-weight: 600; display: block; }
    .why { grid-column: 1 / -1; background: var(--mist); padding: 0.9rem; border-radius: 0.7rem; }
    @media (max-width: 44rem) { li { grid-template-columns: 2.6rem 1fr auto; } li > .soft { grid-column: 2; grid-row: 2; } li > .row { grid-row: 1 / span 2; grid-column: 3; flex-direction: column; gap: 0; } }
  `,
})
export class DeskPage {
  private readonly api = inject(Api);
  private readonly live = inject(LiveBoard);
  protected readonly session = inject(Session);
  protected readonly reception = computed(() => this.session.me()?.role === 'Reception');
  protected readonly clock = clock;

  protected readonly doctors = signal<DoctorRow[]>([]);
  protected readonly chosen = signal<DoctorRow | null>(null);
  protected readonly desk = signal<Desk | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly why = signal('');
  protected readonly name = signal('');
  protected readonly urgentFor = signal<number | null>(null);
  protected readonly urgentReason = signal('');

  protected readonly current = computed<Person | undefined>(() => this.desk()?.people.find((p) => p.status === 'Called'));
  protected readonly waiting = computed(() => this.desk()?.people.filter((p) => p.status === 'Waiting') ?? []);
  protected readonly missed = computed(() => this.desk()?.people.filter((p) => p.status === 'Missed') ?? []);
  protected readonly wait = (d: Desk, i: number) => (d.board.waiting[i] ? waitWords(d.board.waiting[i]) : '');

  constructor() {
    void this.start();
    // Something changed on another screen or phone. The public board has no names, so fetch the desk again.
    effect(() => {
      const board = this.live.board();
      const desk = untracked(this.desk);
      if (board && desk && board.joinCode === desk.board.joinCode && board.version > desk.board.version) void this.refresh();
    });
  }

  private async start() {
    this.doctors.set(await this.api.get<DoctorRow[]>('doctors'));
    if (this.doctors().length) await this.choose(this.doctors()[0]);
  }

  protected async choose(doctor: DoctorRow) {
    this.chosen.set(doctor);
    this.desk.set(null);
    this.message.set('');
    if (doctor.queueId) await this.refresh();
  }

  protected async open() {
    const doctor = this.chosen()!;
    await this.api.post(`doctors/${doctor.id}/open`);
    this.doctors.set(await this.api.get<DoctorRow[]>('doctors'));
    await this.choose(this.doctors().find((d) => d.id === doctor.id)!);
  }

  private async refresh() {
    const id = this.chosen()?.queueId;
    if (!id) return;
    const desk = await this.api.get<Desk>(`queues/${id}`);
    if (this.chosen()?.queueId === id) this.show(desk);
  }

  private show(desk: Desk) {
    if (desk.board.version < (this.desk()?.board.version ?? 0)) return;
    this.desk.set(desk);
    this.live.watch(desk.board.joinCode, desk.board);
  }

  protected delay(minutes: number) { return this.send('delay', { minutes, reason: this.why() }); }
  protected endDelay() { return this.run(() => this.api.delete<Desk>(`queues/${this.desk()!.id}/delay`)); }
  protected async add() { if (await this.send('people', { name: this.name(), requestId: crypto.randomUUID() })) this.name.set(''); }
  protected async urgent(number: number) {
    if (await this.send(`tickets/${number}/urgent`, { reason: this.urgentReason() })) { this.urgentFor.set(null); this.urgentReason.set(''); }
  }

  protected send(action: string, body: unknown = {}) { return this.run(() => this.api.post<Desk>(`queues/${this.desk()!.id}/${action}`, body)); }

  /** If a colleague was faster, the server refuses (409) and we show the latest. */
  private async run(action: () => Promise<Desk>): Promise<boolean> {
    this.busy.set(true);
    this.message.set('');
    try {
      this.show(await action());
      return true;
    } catch (e) {
      this.message.set(reason(e));
      if (statusOf(e) === 409) await this.refresh();
      return false;
    } finally { this.busy.set(false); }
  }
}
