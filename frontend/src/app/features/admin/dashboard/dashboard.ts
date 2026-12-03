import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../../core/api/api.service';
import { Dashboard } from '../../../core/api/models';
import { AuthService } from '../../../core/auth/auth.service';
import { MoneyPipe } from '../../../shared/money.pipe';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, DatePipe, RouterLink],
  template: `
    <div class="top">
      <div>
        <p class="eyebrow">{{ today | date: 'EEEE d MMMM' }}</p>
        <h1>Hola, <em class="script">{{ auth.firstName() }}</em></h1>
      </div>
      <a class="btn btn-brand" routerLink="/admin/pedidos">Ver pedidos en vivo →</a>
    </div>

    @if (data(); as d) {
      <div class="kpis">
        <div class="kpi brand">
          <p class="eyebrow">Ventas de hoy</p>
          <p class="v">{{ d.salesToday | money }}</p>
        </div>
        <div class="kpi">
          <p class="eyebrow">Pedidos hoy</p>
          <p class="v">{{ d.ordersToday }}</p>
        </div>
        <div class="kpi">
          <p class="eyebrow">Ticket promedio</p>
          <p class="v">{{ d.averageTicket | money }}</p>
        </div>
        <div class="kpi sun">
          <p class="eyebrow">Por atender</p>
          <p class="v">{{ d.pendingOrders }}</p>
        </div>
      </div>

      <div class="two">
        <section class="card panel">
          <header class="ph">
            <h2>Últimos 7 días</h2>
            <span class="mono small">{{ weekTotal() | money }}</span>
          </header>
          <div class="chart" role="img" [attr.aria-label]="'Ventas de los últimos 7 días, total ' + (weekTotal() | money)">
            @for (day of d.last7Days; track day.date; let last = $last) {
              <div class="bar-col" [title]="(day.total | money) + ' · ' + day.orders + ' pedidos'">
                <span class="bar-val mono">{{ day.total > 0 ? (day.total / 1000).toFixed(0) + 'k' : '' }}</span>
                <div class="bar" [class.today]="last" [style.height.%]="max() ? (day.total / max()) * 100 : 0"></div>
                <span class="bar-lbl mono">{{ day.date | date: 'EEE' }}</span>
              </div>
            }
          </div>
        </section>

        <section class="card panel">
          <header class="ph">
            <h2>Top 30 días</h2>
            <span class="mono small">{{ d.activeCustomers }} clientes</span>
          </header>
          @if (d.topProducts.length === 0) {
            <p class="muted">Aún no hay ventas registradas en la web.</p>
          } @else {
            <ol class="top5">
              @for (p of d.topProducts; track p.name; let i = $index) {
                <li>
                  <span class="rank">{{ i + 1 }}</span>
                  <span class="pname">{{ p.name }}</span>
                  <span class="mono">{{ p.units }} u</span>
                  <span class="mono strong">{{ p.revenue | money }}</span>
                </li>
              }
            </ol>
          }
        </section>
      </div>
    } @else {
      <div class="kpis">
        @for (i of [1, 2, 3, 4]; track i) { <div class="skeleton" style="height: 130px"></div> }
      </div>
    }
  `,
  styleUrls: ['../admin.scss'],
  styles: `
    .kpis { display: grid; grid-template-columns: repeat(4, 1fr); gap: 1.2rem; margin-bottom: 1.6rem; }
    .kpi { padding: 1.4rem; border: 2px solid var(--cocoa); border-radius: var(--radius); background: #fffdf9; box-shadow: var(--shadow-hard); }
    .kpi .v { font-size: clamp(1.8rem, 3vw, 2.6rem); font-weight: 800; letter-spacing: -.04em; margin-top: .4rem; }
    .kpi.brand { background: var(--brand); color: var(--cream); }
    .kpi.brand .eyebrow { color: var(--sun); }
    .kpi.sun { background: var(--sun); }
    .two { display: grid; grid-template-columns: 1.5fr 1fr; gap: 1.2rem; }
    .ph { display: flex; justify-content: space-between; align-items: baseline; margin-bottom: 1.2rem; }
    .ph h2 { font-size: 1.5rem; }
    .small { font-size: .8rem; color: var(--cocoa-soft); }
    .chart { display: grid; grid-template-columns: repeat(7, 1fr); gap: .8rem; align-items: end; height: 240px; }
    .bar-col { display: grid; grid-template-rows: auto 1fr auto; height: 100%; gap: .3rem; text-align: center; }
    .bar-col > .bar { align-self: end; }
    .bar { min-height: 4px; border: 2px solid var(--cocoa); border-radius: 8px 8px 2px 2px; background: var(--blush); transition: height .6s var(--ease); }
    .bar.today { background: var(--brand); }
    .bar-val { font-size: .68rem; color: var(--cocoa-soft); }
    .bar-lbl { font-size: .7rem; text-transform: uppercase; }
    .top5 { list-style: none; padding: 0; margin: 0; display: grid; gap: .7rem; }
    .top5 li { display: grid; grid-template-columns: 32px 1fr auto auto; gap: .8rem; align-items: center; font-size: .92rem; }
    .rank { display: grid; place-items: center; width: 30px; height: 30px; border-radius: 50%; background: var(--cocoa); color: var(--cream); font-weight: 800; font-size: .85rem; }
    .pname { font-weight: 600; }
    .strong { font-weight: 700; }
    .muted { color: var(--cocoa-soft); }
    @media (max-width: 1100px) { .kpis { grid-template-columns: repeat(2, 1fr); } .two { grid-template-columns: 1fr; } }
    @media (max-width: 480px) { .kpis { gap: .7rem; } .kpi { padding: 1rem; } .chart { gap: .35rem; height: 200px; } .bar-val { display: none; } }
  `,
})
export default class DashboardPage {
  protected readonly auth = inject(AuthService);
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly today = new Date();

  protected readonly max = computed(() => Math.max(0, ...(this.data()?.last7Days.map((d) => d.total) ?? [0])));
  protected readonly weekTotal = computed(() => this.data()?.last7Days.reduce((s, d) => s + d.total, 0) ?? 0);

  constructor() {
    inject(ApiService).dashboard().subscribe((d) => this.data.set(d));
  }
}
