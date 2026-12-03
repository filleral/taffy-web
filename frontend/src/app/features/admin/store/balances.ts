import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { ACCOUNTS, Balances, MOVEMENT_KINDS, MOVEMENT_LABEL, OwnMovementKind, StoreAccount, StoreApi, todayIso } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Saldos (hoja Saldos): cuánto DEBERÍA haber en cada cuenta y los movimientos propios. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Saldos y cuentas</p>
        <h1>¿Dónde está la <em>plata</em>?</h1>
        <p class="sub">Punto de partida + ventas cobradas − compras pagadas ± tus movimientos + rendimiento de Nu = lo que debería haber.</p>
      </div>
      <div class="acts">
        <button class="btn btn-ghost" type="button" (click)="countOpen.set(true)">Contar saldos reales</button>
        <button class="btn btn-brand" type="button" (click)="openMove()">+ Movimiento</button>
      </div>
    </header>

    @if (data(); as d) {
      <div class="kpis">
        <div class="kpi dark"><span class="k">Total en cuentas</span><span class="v">{{ d.total | money }}</span>
          <span class="s">desde el conteo del {{ d.countedAt ? d.countedAt.slice(0, 10) : '— (aún no has contado)' }}</span></div>
      </div>
      <div class="grid2">
        @for (a of d.accounts; track a.account) {
          <section class="box">
            <h2>{{ a.label }} <small>debería haber</small></h2>
            <p class="big num" [class.neg]="a.expected < 0">{{ a.expected | money }}</p>
            <dl class="lines">
              <div><dt>Saldo de partida</dt><dd>{{ a.startBalance | money }}</dd></div>
              <div><dt>+ Ventas cobradas</dt><dd>{{ a.sales | money }}</dd></div>
              @if (a.creditPayments) { <div><dt>+ Fiados pagados</dt><dd>{{ a.creditPayments | money }}</dd></div> }
              <div><dt>− Compras pagadas</dt><dd>{{ a.expenses | money }}</dd></div>
              <div><dt>± Movimientos propios</dt><dd>{{ a.ownIn - a.ownOut | money }}</dd></div>
              @if (a.account === 'CajitaNu') { <div><dt>+ Rendimiento Nu (estimado)</dt><dd>{{ a.yield | money }}</dd></div> }
            </dl>
          </section>
        }
      </div>

      <section class="box">
        <h2>Movimientos propios <small>sueldo, traslados, aportes, ajustes</small></h2>
        <div class="table-wrap">
          <table class="compact">
            <thead><tr><th>Fecha</th><th>Tipo</th><th>Sale de</th><th>Entra a</th><th class="r">Valor</th><th>Nota</th><th></th></tr></thead>
            <tbody>
              @for (m of d.movements; track m.id) {
                <tr>
                  <td class="num">{{ m.at.slice(0, 10) }}</td><td><span class="chip">{{ label[m.kind] }}</span></td>
                  <td>{{ m.from ?? '—' }}</td><td>{{ m.to ?? '—' }}</td><td class="r num">{{ m.amount | money }}</td><td>{{ m.note }}</td>
                  <td class="r"><button class="danger-link" type="button" (click)="remove(m.id)">Borrar</button></td>
                </tr>
              } @empty { <tr><td colspan="7" class="empty">Sin movimientos.</td></tr> }
            </tbody>
          </table>
        </div>
      </section>
    }

    @if (countOpen()) {
      <div class="scrim" (click)="countOpen.set(false)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Contar saldos">
        <form (ngSubmit)="saveCount()">
          <h2>Saldos reales de hoy</h2>
          <p class="hint">Cuenta el efectivo y mira la app de Nu. Desde ahora todo se calcula a partir de estos valores.</p>
          <div class="field"><label for="b-cash">Efectivo</label><input id="b-cash" type="number" min="0" step="50" name="cash" [(ngModel)]="cash"></div>
          <div class="field"><label for="b-nu">Cajita Nu (incluye lo de Nequi y Llave)</label><input id="b-nu" type="number" min="0" step="1" name="nu" [(ngModel)]="nu"></div>
          <div class="acts"><span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="countOpen.set(false)">Cancelar</button>
            <button class="btn btn-brand" type="submit">Guardar</button>
          </div>
        </form>
      </aside>
    }

    @if (moveOpen()) {
      <div class="scrim" (click)="moveOpen.set(false)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Movimiento propio">
        <form (ngSubmit)="saveMove()">
          <h2>Movimiento propio</h2>
          <div class="seg">
            @for (k of kinds; track k.value) { <button type="button" [class.on]="kind === k.value" (click)="setKind(k.value)" [title]="k.hint">{{ k.label }}</button> }
          </div>
          <p class="hint">{{ hint() }}</p>
          <div class="row2">
            <div class="field"><label for="m-from">Sale de</label>
              <select id="m-from" name="from" [(ngModel)]="from"><option [ngValue]="null">— (nada)</option>@for (a of accounts; track a.value) { <option [ngValue]="a.value">{{ a.label }}</option> }</select></div>
            <div class="field"><label for="m-to">Entra a</label>
              <select id="m-to" name="to" [(ngModel)]="to"><option [ngValue]="null">— (nada)</option>@for (a of accounts; track a.value) { <option [ngValue]="a.value">{{ a.label }}</option> }</select></div>
          </div>
          <div class="row2">
            <div class="field"><label for="m-amount">Valor</label><input id="m-amount" type="number" min="1" step="1" name="amount" [(ngModel)]="amount"></div>
            <div class="field"><label for="m-date">Fecha</label><input id="m-date" type="date" name="date" [max]="today" [(ngModel)]="date"></div>
          </div>
          <div class="field"><label for="m-note">Nota</label><input id="m-note" name="note" [(ngModel)]="note" maxlength="200"></div>
          <div class="acts"><span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="moveOpen.set(false)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar</button>
          </div>
        </form>
      </aside>
    }
  `,
  styles: `.big { font-family: var(--font-display); font-size: 2.2rem; font-weight: 700; margin: -.4rem 0 .8rem; }`,
})
export default class BalancesPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly accounts = ACCOUNTS;
  protected readonly kinds = MOVEMENT_KINDS;
  protected readonly label = MOVEMENT_LABEL;
  protected readonly today = todayIso();
  protected readonly data = signal<Balances | null>(null);
  protected readonly countOpen = signal(false);
  protected readonly moveOpen = signal(false);
  protected readonly busy = signal(false);
  protected cash = 0;
  protected nu = 0;
  protected kind: OwnMovementKind = 'Salario';
  protected from: StoreAccount | null = 'Efectivo';
  protected to: StoreAccount | null = null;
  protected amount: number | null = null;
  protected date = this.today;
  protected note = '';

  constructor() {
    this.load();
  }

  protected hint(): string {
    return MOVEMENT_KINDS.find((k) => k.value === this.kind)?.hint ?? '';
  }

  protected setKind(k: OwnMovementKind): void {
    this.kind = k;
    if (k === 'Traslado') { this.from = 'Efectivo'; this.to = 'CajitaNu'; }
    else if (k === 'Aporte') { this.from = null; this.to = 'Efectivo'; }
    else if (k === 'Salario' || k === 'PagoInversion' || k === 'Retiro') { this.from = this.from ?? 'Efectivo'; this.to = null; }
  }

  protected openMove(): void {
    this.setKind('Salario');
    this.amount = null;
    this.note = '';
    this.date = this.today;
    this.moveOpen.set(true);
  }

  protected saveMove(): void {
    if (!(Number(this.amount) > 0) || (!this.from && !this.to)) {
      this.toast.error('Escribe el valor y al menos una cuenta.');
      return;
    }
    this.busy.set(true);
    this.api.addOwnMovement({ kind: this.kind, from: this.from, to: this.to, amount: Number(this.amount), note: this.note.trim() || null, date: this.date === this.today ? null : this.date }).subscribe({
      next: () => { this.toast.ok('Movimiento guardado.'); this.busy.set(false); this.moveOpen.set(false); this.load(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  protected saveCount(): void {
    this.api.setBalances(Number(this.cash) || 0, Number(this.nu) || 0).subscribe({
      next: () => { this.toast.ok('Saldos actualizados.'); this.countOpen.set(false); this.load(); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected remove(id: string): void {
    if (!confirm('¿Borrar este movimiento?')) return;
    this.api.deleteOwnMovement(id).subscribe({ next: () => this.load(), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  private load(): void {
    this.api.balances().subscribe({
      next: (d) => {
        this.data.set(d);
        this.cash = d.accounts.find((a) => a.account === 'Efectivo')?.expected ?? 0;
        this.nu = d.accounts.find((a) => a.account === 'CajitaNu')?.expected ?? 0;
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }
}
