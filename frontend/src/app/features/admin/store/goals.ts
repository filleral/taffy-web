import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { problemMessage } from '../../../core/api/api.service';
import { DayOfWeekName, FixedCost, StoreApi, StoreSettings } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

const DAYS: { value: DayOfWeekName; label: string }[] = [
  { value: 'Monday', label: 'Lunes' }, { value: 'Tuesday', label: 'Martes' }, { value: 'Wednesday', label: 'Miércoles' },
  { value: 'Thursday', label: 'Jueves' }, { value: 'Friday', label: 'Viernes' }, { value: 'Saturday', label: 'Sábado' }, { value: 'Sunday', label: 'Domingo' },
];

/** Metas, gastos fijos e inversión (hojas Metas e Inversión). */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule, RouterLink],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Metas y finanzas</p>
        <h1>Tus <em>metas</em></h1>
        <p class="sub">Con esto se calculan la proyección, el precio recomendado y cuánto va para la inversión y cuánto para tu salario.</p>
      </div>
    </header>

    @if (s(); as s) {
      <div class="grid2">
        <section class="box">
          <h2>Metas del mes</h2>
          <form class="form" (ngSubmit)="save(s)">
            <div class="row2">
              <div class="field"><label for="g-sales">Meta de ventas</label><input id="g-sales" type="number" min="0" step="10000" name="sales" [(ngModel)]="s.monthlySalesGoal"></div>
              <div class="field"><label for="g-salary">Meta de salario</label><input id="g-salary" type="number" min="0" step="10000" name="salary" [(ngModel)]="s.monthlySalaryGoal"></div>
            </div>
            <h3>Inversión</h3>
            <div class="row2">
              <div class="field"><label for="g-inv">Inversión inicial</label><input id="g-inv" type="number" min="0" step="1000" name="inv" [(ngModel)]="s.initialInvestment"></div>
              <div class="field"><label for="g-share">% de la ganancia para pagarla</label><input id="g-share" type="number" min="0" max="100" name="share" [(ngModel)]="s.investmentSharePercent"></div>
            </div>
            <div class="row2">
              <div class="field"><label for="g-start">Fecha de apertura</label><input id="g-start" type="date" name="start" [(ngModel)]="s.businessStartDate"></div>
              <div class="field"><label for="g-rest">Día de descanso</label>
                <select id="g-rest" name="rest" [(ngModel)]="s.restDay">@for (d of days; track d.value) { <option [value]="d.value">{{ d.label }}</option> }</select></div>
            </div>
            <h3>Márgenes objetivo (precio recomendado)</h3>
            <div class="row2">
              <div class="field"><label for="g-food">Comidas (%)</label><input id="g-food" type="number" min="0" max="95" name="food" [(ngModel)]="s.foodTargetMargin"></div>
              <div class="field"><label for="g-other">Bebidas y mecato (%)</label><input id="g-other" type="number" min="0" max="95" name="other" [(ngModel)]="s.otherTargetMargin"></div>
            </div>
            <div class="field"><label for="g-nu">Rendimiento Cajita Nu (% efectivo anual)</label><input id="g-nu" type="number" min="0" max="100" step="0.01" name="nu" [(ngModel)]="s.nuAnnualYieldPercent"></div>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar metas</button>
          </form>
        </section>

        <section class="box">
          <h2>Gastos fijos <small>{{ s.fixedMonthly | money }} al mes</small></h2>
          <p class="hint">Los que pagas aunque no vendas: gas, puesto, transporte… Entran en la proyección del mes.</p>
          <div class="table-wrap" style="margin:.8rem 0">
            <table class="compact">
              <thead><tr><th>Concepto</th><th class="r">Valor</th><th class="r">Cada</th><th class="r">Al mes</th><th></th></tr></thead>
              <tbody>
                @for (c of s.fixedCosts; track c.id) {
                  <tr><td>{{ c.concept }}</td><td class="r num">{{ c.amount | money }}</td><td class="r num">{{ c.everyDays }} d</td><td class="r num">{{ c.monthly | money }}</td>
                    <td class="r"><button class="danger-link" type="button" (click)="edit(c)">Editar</button> · <button class="danger-link" type="button" (click)="removeCost(c)">Borrar</button></td></tr>
                } @empty { <tr><td colspan="5" class="empty">Sin gastos fijos.</td></tr> }
              </tbody>
            </table>
          </div>
          <form class="form" (ngSubmit)="saveCost()">
            <div class="row3">
              <div class="field"><label for="f-c">Concepto</label><input id="f-c" name="c" [(ngModel)]="cost.concept" maxlength="80" placeholder="Gas (pipeta)"></div>
              <div class="field"><label for="f-a">Valor</label><input id="f-a" type="number" min="1" name="a" [(ngModel)]="cost.amount"></div>
              <div class="field"><label for="f-e">Cada (días)</label><input id="f-e" type="number" min="1" max="365" name="e" [(ngModel)]="cost.everyDays"></div>
              <button class="btn btn-ghost btn-sm" type="submit">{{ cost.id ? 'Guardar' : 'Agregar' }}</button>
            </div>
          </form>
        </section>
      </div>
      <section class="box">
        <h2>¿Vienes del Excel «Caja TAFFY»? <small>solo una vez</small></h2>
        <p class="hint">Todo se crea desde la página. La importación es solo para traer lo que ya tenías anotado en el Excel; después no hace falta volver a usarlo.</p>
        <a class="btn btn-ghost btn-sm" routerLink="/admin/tienda/importar" style="margin-top:.6rem">Importar datos del Excel</a>
      </section>
    }
  `,
  styles: `.form { display: grid; gap: .9rem; } h3 { font-size: 1rem; margin-top: .4rem; }`,
})
export default class GoalsPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly days = DAYS;
  protected readonly s = signal<StoreSettings | null>(null);
  protected readonly busy = signal(false);
  protected cost: { id: string | null; concept: string; amount: number | null; everyDays: number } = { id: null, concept: '', amount: null, everyDays: 30 };

  constructor() {
    this.load();
  }

  protected save(s: StoreSettings): void {
    this.busy.set(true);
    this.api.updateSettings({
      monthlySalesGoal: +s.monthlySalesGoal || 0, monthlySalaryGoal: +s.monthlySalaryGoal || 0, initialInvestment: +s.initialInvestment || 0,
      investmentSharePercent: +s.investmentSharePercent || 0, businessStartDate: s.businessStartDate || null, foodTargetMargin: +s.foodTargetMargin || 0,
      otherTargetMargin: +s.otherTargetMargin || 0, nuAnnualYieldPercent: +s.nuAnnualYieldPercent || 0, restDay: s.restDay,
    }).subscribe({
      next: () => { this.toast.ok('Metas guardadas.'); this.busy.set(false); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  protected edit(c: FixedCost): void {
    this.cost = { id: c.id, concept: c.concept, amount: c.amount, everyDays: c.everyDays };
  }

  protected saveCost(): void {
    if (!this.cost.concept.trim() || !(Number(this.cost.amount) > 0)) {
      this.toast.error('Escribe el concepto y el valor.');
      return;
    }
    this.api.upsertFixedCost({ id: this.cost.id, concept: this.cost.concept.trim(), amount: Number(this.cost.amount), everyDays: Number(this.cost.everyDays) || 30 }).subscribe({
      next: () => { this.cost = { id: null, concept: '', amount: null, everyDays: 30 }; this.load(); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected removeCost(c: FixedCost): void {
    if (!confirm(`¿Borrar «${c.concept}»?`)) return;
    this.api.deleteFixedCost(c.id).subscribe({ next: () => this.load(), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  private load(): void {
    this.api.settings().subscribe({ next: (s) => this.s.set(s), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }
}
