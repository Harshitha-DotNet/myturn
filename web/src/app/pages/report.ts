import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Api, Report } from '../core/api';
import { StaffBar } from '../shared/staff-bar';

const hourName = (h: number) => `${h % 12 || 12} ${h < 12 ? 'am' : 'pm'}`;

@Component({
  imports: [DatePipe, DecimalPipe, StaffBar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-staff-bar />
    <main class="page">
      @if (report(); as r) {
        <div><h1>The last seven days</h1>
          @if (busiest(); as b) { <p>Most people join around <strong>{{ hour(b.hour) }}</strong>. That is the time to plan extra staff for.</p> }</div>
        <section class="panel">
          <h2>People joining, by hour of the day</h2>
          <ol class="bars">
            @for (h of r.hours; track h.hour) {
              <li [title]="hour(h.hour) + ': ' + h.joined + ' people joined'"><span>{{ hour(h.hour) }}</span><i><b [style.width.%]="(h.joined / most()) * 100"></b></i><span>{{ h.joined }}</span></li>
            }
          </ol>
        </section>
        <section class="panel scroll">
          <h2>Day by day</h2>
          <table>
            <thead><tr><th>Day</th><th>Seen</th><th>Average wait</th><th>Average visit</th><th>Missed turns</th><th>Left without being seen</th></tr></thead>
            <tbody>
              @for (d of r.days; track d.date) {
                <tr><th>{{ d.date | date: 'EEE d MMM' }}</th><td>{{ d.seen }}</td><td>{{ d.averageWait | number: '1.0-0' }} min</td><td>{{ d.averageVisit | number: '1.0-0' }} min</td><td>{{ d.missed }}</td><td>{{ d.gaveUp }}</td></tr>
              }
            </tbody>
          </table>
        </section>
      }
    </main>
  `,
  styles: `
    .bars { list-style: none; margin: 0; padding: 0; display: grid; gap: 2px; }
    .bars li { display: grid; grid-template-columns: 4rem 1fr 3rem; gap: 0.6rem; align-items: center; font-variant-numeric: tabular-nums; padding: 0.15rem 0; }
    .bars li:hover { background: var(--mist); }
    .bars i { display: block; } .bars b { display: block; height: 1.1rem; background: var(--teal); border-radius: 0 4px 4px 0; }
    .scroll { overflow-x: auto; }
    table { border-collapse: collapse; width: 100%; font-variant-numeric: tabular-nums; }
    th, td { text-align: right; padding: 0.55rem 0.6rem; border-top: 1px solid var(--mist); white-space: nowrap; }
    thead th { white-space: normal; vertical-align: bottom; border: 0; color: var(--ink-soft); font-size: 0.95rem; }
    th:first-child { text-align: left; padding-left: 0; }
  `,
})
export class ReportPage {
  protected readonly report = signal<Report | null>(null);
  protected readonly hour = hourName;
  protected readonly most = computed(() => Math.max(1, ...this.report()!.hours.map((h) => h.joined)));
  protected readonly busiest = computed(() => this.report()!.hours.find((h) => h.joined === this.most()));
  constructor() { void inject(Api).get<Report>('report').then((r) => this.report.set(r)); }
}
