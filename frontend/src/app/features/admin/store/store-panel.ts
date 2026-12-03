import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { problemMessage } from '../../../core/api/api.service';
import { StoreApi, StorePanel, todayIso } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Panel de la tienda: lo que antes eran las hojas Panel, Resumen Diario, Proyecciones, Análisis e Inversión. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, RouterLink],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Gestión de la tienda</p>
        <h1>Así va <em>Taffy</em></h1>
      </div>
      <div class="month-nav">
        <button class="icon-btn" type="button" (click)="shift(-1)" aria-label="Mes anterior">‹</button>
        <span>{{ monthLabel() }}</span>
        <button class="icon-btn" type="button" (click)="shift(1)" [disabled]="isCurrent()" aria-label="Mes siguiente">›</button>
      </div>
    </header>

    @if (data(); as d) {
      @if (d.monthStats.count === 0 && d.investment.profitSinceStart === 0) {
        <section class="box start">
          <h2>Empieza aquí <small>todo se anota desde la página</small></h2>
          <ol>
            <li><a routerLink="/admin/tienda/insumos">Crea tus insumos</a> (masa, carne, gaseosas…) con su precio y lo que hay.</li>
            <li><a routerLink="/admin/tienda/costos">Pon la receta de cada plato</a>: así se calcula el costo y baja el inventario solo.</li>
            <li><a routerLink="/admin/tienda/cuentas">Cuenta tu plata</a> (efectivo y Nu) y define tus <a routerLink="/admin/tienda/metas">metas</a>.</li>
            <li>Vende en la <a routerLink="/admin/tienda/caja">caja rápida</a> y cierra el día en <a routerLink="/admin/tienda/cierre">cierre de caja</a>.</li>
          </ol>
          <p class="hint">¿Ya tenías todo en el Excel? <a routerLink="/admin/tienda/importar">Tráelo una sola vez</a>.</p>
        </section>
      }
      @if (d.alerts.length) {
        <section class="alerts" aria-label="Alertas">
          @for (a of d.alerts; track a.title) {
            @if (a.link) {
              <a class="alert" [class]="a.level" [routerLink]="a.link"><span class="dot"></span><div><b>{{ a.title }}</b><p>{{ a.detail }}</p></div></a>
            } @else {
              <div class="alert" [class]="a.level"><span class="dot"></span><div><b>{{ a.title }}</b><p>{{ a.detail }}</p></div></div>
            }
          }
        </section>
      }

      @if (isCurrent()) {
        <h2 class="lbl">Hoy</h2>
        <div class="kpis">
          <div class="kpi hot"><span class="k">Ventas</span><span class="v">{{ d.todayStats.sales | money }}</span><span class="s">{{ d.todayStats.count }} ventas · ticket {{ d.todayStats.averageTicket | money }}</span></div>
          <div class="kpi"><span class="k">Gastos</span><span class="v">{{ d.todayStats.expenses | money }}</span><span class="s">compras del día</span></div>
          <div class="kpi"><span class="k">Ganancia de caja</span><span class="v" [class.neg]="d.todayStats.profit < 0">{{ d.todayStats.profit | money }}</span><span class="s">ventas − gastos</span></div>
          <div class="kpi"><span class="k">Ganancia por receta</span><span class="v">{{ d.todayStats.grossProfit | money }}</span><span class="s">ventas − costo de lo vendido</span></div>
        </div>
      }

      <h2 class="lbl">El mes</h2>
      <div class="kpis">
        <div class="kpi dark"><span class="k">Ventas del mes</span><span class="v">{{ d.monthStats.sales | money }}</span><span class="s">{{ d.monthStats.count }} ventas · ticket {{ d.monthStats.averageTicket | money }}</span></div>
        <div class="kpi"><span class="k">Compras y gastos</span><span class="v">{{ d.monthStats.expenses | money }}</span><span class="s">sin la inversión inicial</span></div>
        <div class="kpi pink"><span class="k">Ganancia</span><span class="v" [class.neg]="d.monthStats.profit < 0">{{ d.monthStats.profit | money }}</span><span class="s">margen {{ d.monthStats.margin }}%</span></div>
        <div class="kpi"><span class="k">Fiado por cobrar</span><span class="v">{{ d.creditsOwed | money }}</span><a class="s" routerLink="/admin/tienda/fiados">ver fiados →</a></div>
      </div>

      <div class="grid2">
        <section class="box">
          <h2>Meta de ventas <small>{{ d.projection.salesGoal | money }} al mes</small></h2>
          <div class="progress" role="img" [attr.aria-label]="d.projection.goalPercent + '% de la meta'">
            <div class="ghost" [style.width.%]="min(d.projection.projectedGoalPercent)"></div>
            <div class="fill" [style.width.%]="min(d.projection.goalPercent)"></div>
          </div>
          <div class="progress-legend">
            <span>Llevas <b>{{ d.projection.goalPercent }}%</b></span>
            @if (isCurrent()) { <span>A este ritmo terminas en <b>{{ d.projection.projectedGoalPercent }}%</b></span> }
          </div>

          <h2 style="margin-top:1.4rem">Proyección del mes</h2>
          <dl class="lines">
            <div><dt>Días con ventas</dt><dd>{{ d.projection.daysWithSales }} de {{ d.projection.monthWorkDays }}</dd></div>
            <div><dt>Días de venta que faltan (sin {{ restDay() }})</dt><dd>{{ d.projection.remainingWorkDays }}</dd></div>
            <div><dt>Venta promedio por día</dt><dd>{{ d.projection.averageSalesPerDay | money }}</dd></div>
            <div><dt>Ventas a fin de mes</dt><dd>{{ d.projection.projectedSales | money }}</dd></div>
            <div><dt>Compras + gastos fijos</dt><dd>{{ d.projection.projectedExpenses | money }}</dd></div>
            <div class="total"><dt>Ganancia a fin de mes</dt><dd [class.neg]="d.projection.projectedProfit < 0">{{ d.projection.projectedProfit | money }}</dd></div>
            <div><dt>Con precios recomendados</dt><dd class="pos">{{ d.projection.projectedProfitRecommended | money }}</dd></div>
            <div><dt>Para la inversión / tu salario</dt><dd>{{ d.projection.projectedToInvestment | money }} / {{ d.projection.projectedSalary | money }}</dd></div>
          </dl>
          <p class="hint" style="margin-top:.6rem">Se suma tu venta promedio por día de venta × los días que faltan. Los gastos fijos (gas…) se toman de <a routerLink="/admin/tienda/metas">Metas</a>.</p>
        </section>

        <section class="box">
          <h2>Inversión y salario</h2>
          <div class="progress" role="img" [attr.aria-label]="d.investment.percentRecovered + '% recuperado'">
            <div class="fill" [style.width.%]="min(d.investment.percentRecovered)" style="background: var(--green)"></div>
          </div>
          <div class="progress-legend">
            <span>Recuperado <b>{{ d.investment.recovered | money }}</b> de {{ d.investment.initial | money }}</span>
            <span><b>{{ d.investment.percentRecovered }}%</b></span>
          </div>
          <dl class="lines" style="margin-top:1rem">
            <div><dt>Ganancia desde que abriste</dt><dd>{{ d.investment.profitSinceStart | money }}</dd></div>
            <div><dt>Falta por recuperar</dt><dd>{{ d.investment.left | money }}</dd></div>
            <div><dt>Te devolviste de la inversión</dt><dd>{{ d.investment.investmentPaid | money }}</dd></div>
            <div><dt>Tiempo estimado</dt><dd>{{ d.investment.estimatedDaysToRecover === null ? '—' : d.investment.estimatedDaysToRecover === 0 ? '¡Recuperada!' : '~' + d.investment.estimatedDaysToRecover + ' días de venta' }}</dd></div>
            <div class="total"><dt>Tu salario ganado ({{ 100 - d.investment.sharePercent }}% de la ganancia)</dt><dd>{{ d.investment.salaryEarned | money }}</dd></div>
            <div><dt>Ya sacaste</dt><dd>{{ d.investment.salaryPaid | money }}</dd></div>
            <div><dt>Te queda por sacar</dt><dd [class.neg]="d.investment.salaryPending < 0" [class.pos]="d.investment.salaryPending > 0">{{ d.investment.salaryPending | money }}</dd></div>
            <div><dt>Meta de salario mensual</dt><dd>{{ d.investment.salaryGoal | money }}</dd></div>
          </dl>
        </section>
      </div>

      <div class="grid2">
        <section class="box">
          <h2>Por día de la semana <small>últimos 4 meses</small></h2>
          <div class="bars">
            @for (w of d.weekdays; track w.day) {
              <div class="bar" [class.best]="w.day === d.bestDay">
                <span>{{ w.day }} <small class="hint">({{ w.daysWorked }})</small></span>
                <span class="track"><span class="fill" [style.width.%]="pct(w.average, maxWeekday())" [style.display]="'block'"></span></span>
                <span class="num">{{ w.average | money }}</span>
              </div>
            }
          </div>
          @if (d.bestDay) { <p class="hint" style="margin-top:.8rem">⭐ El mejor día para vender es el <b>{{ d.bestDay }}</b> (promedio por día trabajado).</p> }
        </section>

        <section class="box">
          <h2>Cómo te pagan <small>este mes</small></h2>
          <div class="bars">
            @for (p of d.byPayment; track p.name) {
              <div class="bar">
                <span>{{ p.name }}</span>
                <span class="track"><span class="fill" [style.width.%]="pct(p.total, d.monthStats.sales)" [style.display]="'block'"></span></span>
                <span class="num">{{ p.total | money }}</span>
              </div>
            } @empty { <p class="hint">Aún no hay ventas este mes.</p> }
          </div>
          <h2 style="margin-top:1.4rem">Por categoría</h2>
          <div class="bars">
            @for (c of d.byCategory; track c.name) {
              <div class="bar">
                <span>{{ c.name }}</span>
                <span class="track"><span class="fill" [style.width.%]="pct(c.total, d.monthStats.sales)" [style.display]="'block'"></span></span>
                <span class="num">{{ c.total | money }}</span>
              </div>
            }
          </div>
        </section>
      </div>

      <section class="box">
        <h2>Productos más vendidos <small>este mes</small></h2>
        <div class="table-wrap">
          <table class="compact">
            <thead><tr><th>#</th><th>Producto</th><th class="r">Unidades</th><th class="r">Ventas</th><th class="r">Ganancia estimada</th></tr></thead>
            <tbody>
              @for (p of d.topProducts; track p.name; let i = $index) {
                <tr><td>{{ i + 1 }}</td><td>{{ p.name }}</td><td class="r num">{{ p.units }}</td><td class="r num">{{ p.sales | money }}</td><td class="r num">{{ p.profit | money }}</td></tr>
              } @empty { <tr><td colspan="5" class="empty">Sin ventas todavía.</td></tr> }
            </tbody>
          </table>
        </div>
      </section>

      <section class="box">
        <h2>Resumen diario</h2>
        <div class="table-wrap">
          <table class="compact">
            <thead>
              <tr><th>Fecha</th><th>Día</th><th class="r">Ventas</th><th class="r">Gastos</th><th class="r">Ganancia</th><th class="r">Margen</th>
                <th class="r">Efectivo</th><th class="r">Digital</th><th class="r">Fiado</th><th class="r"># Ventas</th><th class="r">Ticket</th><th class="r">Acumulado</th></tr>
            </thead>
            <tbody>
              @for (r of daysDesc(); track r.date) {
                <tr [class.rest]="r.isRestDay && !r.count">
                  <td class="num">{{ r.date.slice(8) }}/{{ r.date.slice(5, 7) }}</td>
                  <td>{{ r.isRestDay && !r.count ? 'Descanso' : r.day }}</td>
                  <td class="r num">{{ r.sales | money }}</td>
                  <td class="r num">{{ r.expenses | money }}</td>
                  <td class="r num" [class.neg]="r.profit < 0">{{ r.profit | money }}</td>
                  <td class="r num">{{ r.sales ? r.margin + '%' : '—' }}</td>
                  <td class="r num">{{ r.cash | money }}</td>
                  <td class="r num">{{ r.digital | money }}</td>
                  <td class="r num">{{ r.fiado | money }}</td>
                  <td class="r num">{{ r.count }}</td>
                  <td class="r num">{{ r.averageTicket | money }}</td>
                  <td class="r num" [class.neg]="r.cumulativeProfit < 0">{{ r.cumulativeProfit | money }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    } @else {
      <div class="kpis">@for (i of [1, 2, 3, 4]; track i) { <div class="kpi skeleton" style="height:96px"></div> }</div>
    }
  `,
  styles: `
    .lbl { font-family: var(--font-mono); font-size: .75rem; letter-spacing: .14em; text-transform: uppercase; margin: 0 0 .6rem; }
    a.s { text-decoration: underline; }
    .start { margin-bottom: 1.4rem; background: var(--sun-soft); }
    .start ol { margin: 0 0 .6rem; padding-left: 1.2rem; display: grid; gap: .4rem; }
    .start a { font-weight: 800; text-decoration: underline; }
  `,
})
export default class StorePanelPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly month = signal(todayIso().slice(0, 7) + '-01');
  protected readonly data = signal<StorePanel | null>(null);
  protected readonly isCurrent = computed(() => this.month() === todayIso().slice(0, 7) + '-01');
  protected readonly monthLabel = computed(() => {
    const t = new Intl.DateTimeFormat('es-CO', { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date(this.month() + 'T12:00:00Z'));
    return t.charAt(0).toUpperCase() + t.slice(1);
  });
  protected readonly daysDesc = computed(() => [...(this.data()?.days ?? [])].reverse());
  protected readonly maxWeekday = computed(() => Math.max(1, ...(this.data()?.weekdays ?? []).map((w) => w.average)));
  protected readonly restDay = signal('lunes');

  constructor() {
    this.load();
  }

  protected shift(delta: number): void {
    const d = new Date(this.month() + 'T12:00:00Z');
    d.setUTCMonth(d.getUTCMonth() + delta);
    this.month.set(d.toISOString().slice(0, 7) + '-01');
    this.data.set(null);
    this.load();
  }

  protected min(v: number): number {
    return Math.max(0, Math.min(100, v));
  }

  protected pct(v: number, total: number): number {
    return total > 0 ? Math.max(2, Math.min(100, (v / total) * 100)) : 0;
  }

  private load(): void {
    this.api.panel(this.month()).subscribe({
      next: (d) => this.data.set(d),
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }
}
