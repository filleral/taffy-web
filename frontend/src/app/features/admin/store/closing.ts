import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { Closing, StoreApi, todayIso } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Cierre de caja: base + efectivo que entró − lo que salió = esperado; se compara con lo contado. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Cierre de caja</p>
        <h1>¿<em>Cuadra</em>?</h1>
        <p class="sub">Al abrir escribe la base. Al cerrar cuenta los billetes y monedas: te decimos si cuadra, sobra o falta.</p>
      </div>
      <input type="date" class="cell" style="width:auto" [max]="today" [ngModel]="date()" (ngModelChange)="date.set($event); load()" aria-label="Fecha del cierre">
    </header>

    @if (c(); as c) {
      <div class="grid2">
        <section class="box">
          <h2>Efectivo del día</h2>
          <dl class="lines">
            <div><dt>Base inicial</dt><dd>{{ base | money }}</dd></div>
            <div><dt>+ Ventas en efectivo</dt><dd>{{ c.cashSales | money }}</dd></div>
            <div><dt>+ Fiados pagados en efectivo</dt><dd>{{ c.cashCreditPayments | money }}</dd></div>
            <div><dt>− Compras pagadas en efectivo</dt><dd>{{ c.cashExpenses | money }}</dd></div>
            <div><dt>+ Entró (aportes, traslados)</dt><dd>{{ c.cashOwnIn | money }}</dd></div>
            <div><dt>− Salió (sueldo, consignaciones)</dt><dd>{{ c.cashOwnOut | money }}</dd></div>
            <div class="total"><dt>Debería haber</dt><dd>{{ expected() | money }}</dd></div>
          </dl>
        </section>

        <section class="box">
          <h2>Contar</h2>
          <form (ngSubmit)="save()" class="form">
            <div class="row2">
              <div class="field"><label for="cl-base">Base inicial</label><input id="cl-base" type="number" min="0" step="100" name="base" [(ngModel)]="base"></div>
              <div class="field"><label for="cl-count">Efectivo contado</label><input id="cl-count" type="number" min="0" step="50" name="counted" [(ngModel)]="counted" placeholder="Cuenta y escribe"></div>
            </div>
            <div class="field"><label for="cl-note">Nota</label><input id="cl-note" name="note" [(ngModel)]="note" maxlength="200"></div>
            @if (counted !== null && counted !== undefined && $any(counted) !== '') {
              <div class="verdict" [class]="verdict().state">
                <span>{{ verdict().state }}</span>
                <b class="num">{{ verdict().diff | money }}</b>
              </div>
            }
            <button class="btn btn-brand" type="submit" [disabled]="busy()">{{ c.saved ? 'Actualizar cierre' : 'Guardar cierre' }}</button>
          </form>
          <h2 style="margin-top:1.2rem">Ventas del día <small>{{ c.totalSales | money }}</small></h2>
          <div class="bars">
            @for (p of c.salesByPayment; track p.method) {
              <div class="bar"><span>{{ p.label }}</span><span class="track"><span class="fill" style="display:block" [style.width.%]="c.totalSales ? p.total / c.totalSales * 100 : 0"></span></span><span class="num">{{ p.total | money }}</span></div>
            }
          </div>
        </section>
      </div>
    }

    <section class="box">
      <h2>Cierres anteriores</h2>
      <div class="table-wrap">
        <table class="compact">
          <thead><tr><th>Fecha</th><th class="r">Base</th><th class="r">Ventas efectivo</th><th class="r">Gastos efectivo</th><th class="r">Esperado</th><th class="r">Contado</th><th class="r">Diferencia</th><th>Estado</th><th>Nota</th></tr></thead>
          <tbody>
            @for (h of history(); track h.date) {
              <tr (click)="date.set(h.date); load()" style="cursor:pointer">
                <td class="num">{{ h.date }}</td><td class="r num">{{ h.openingBase | money }}</td><td class="r num">{{ h.cashSales | money }}</td>
                <td class="r num">{{ h.cashExpenses | money }}</td><td class="r num">{{ h.expectedCash | money }}</td><td class="r num">{{ h.countedCash | money }}</td>
                <td class="r num" [class.neg]="(h.difference ?? 0) < 0" [class.pos]="(h.difference ?? 0) > 0">{{ h.difference | money }}</td>
                <td><span class="state" [class.ok]="h.state === 'Cuadra'" [class.warn]="h.state === 'Sobra'" [class.danger]="h.state === 'Falta'" [class.info]="h.state === 'Sin contar'">{{ h.state }}</span></td>
                <td>{{ h.note }}</td>
              </tr>
            } @empty { <tr><td colspan="9" class="empty">Aún no hay cierres guardados.</td></tr> }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    .form { display: grid; gap: .9rem; }
    .verdict { display: flex; justify-content: space-between; align-items: center; padding: .9rem 1.1rem; border-radius: 16px; border: 2px solid var(--cocoa);
      font-family: var(--font-display); font-size: 1.4rem; font-weight: 700; }
    .verdict.Cuadra { background: #e6f6ec; } .verdict.Sobra { background: var(--sun-soft); } .verdict.Falta { background: var(--blush); }
  `,
})
export default class ClosingPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly today = todayIso();
  protected readonly date = signal(this.today);
  protected readonly c = signal<Closing | null>(null);
  protected readonly history = signal<Closing[]>([]);
  protected readonly busy = signal(false);
  protected base = 0;
  protected counted: number | null = null;
  protected note = '';

  constructor() {
    this.load();
    this.loadHistory();
  }

  protected expected(): number {
    const c = this.c();
    return c ? c.expectedCash - c.openingBase + (Number(this.base) || 0) : 0;
  }

  protected verdict(): { state: string; diff: number } {
    const diff = (Number(this.counted) || 0) - this.expected();
    return { state: diff === 0 ? 'Cuadra' : diff > 0 ? 'Sobra' : 'Falta', diff };
  }

  protected load(): void {
    this.api.closing(this.date()).subscribe({
      next: (c) => { this.c.set(c); this.base = c.openingBase; this.counted = c.countedCash; this.note = c.note ?? ''; },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected save(): void {
    const counted = this.counted === null || `${this.counted}` === '' ? null : Number(this.counted);
    this.busy.set(true);
    this.api.saveClosing(this.date(), { openingBase: Number(this.base) || 0, countedCash: counted, note: this.note.trim() || null }).subscribe({
      next: (c) => { this.c.set(c); this.busy.set(false); this.toast.ok(`Cierre guardado: ${c.state}.`); this.loadHistory(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  private loadHistory(): void {
    this.api.closings(60).subscribe({ next: (h) => this.history.set(h) });
  }
}
