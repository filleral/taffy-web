import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { CreditCustomer, Credits, PAYMENTS, StoreApi, StorePayment } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Fiados (hoja Por cobrar): quién debe, desde cuándo, y sus abonos. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Por cobrar</p>
        <h1><em>Fiados</em></h1>
        <p class="sub">Las ventas marcadas como «Fiado» en la caja llegan aquí solas. Cuando te paguen, registra el abono.</p>
      </div>
      <button class="btn btn-ghost" type="button" (click)="openForm(null, 'Cargo')">+ Fiado manual</button>
    </header>

    @if (data(); as d) {
      <div class="kpis">
        <div class="kpi pink"><span class="k">Total por cobrar</span><span class="v">{{ d.totalOwed | money }}</span><span class="s">{{ d.customersOwing }} cliente(s)</span></div>
      </div>

      <div class="toolbar">
        <label class="check"><input type="checkbox" [ngModel]="showPaid()" (ngModelChange)="showPaid.set($event)"> Ver también los que ya pagaron</label>
      </div>

      <div class="cards">
        @for (c of visible(); track c.customer) {
          <article class="box cust" [class.paid]="c.balance <= 0">
            <header>
              <div>
                <h3>{{ c.customer }}</h3>
                @if (c.daysUnpaid !== null) {
                  <span class="state" [class.danger]="c.daysUnpaid >= 8" [class.warn]="c.daysUnpaid < 8">{{ c.daysUnpaid }} días sin pagar</span>
                } @else { <span class="state ok">Al día</span> }
              </div>
              <span class="v num" [class.neg]="c.balance > 0">{{ c.balance | money }}</span>
            </header>
            <ul>
              @for (e of c.entries.slice(0, expanded() === c.customer ? 100 : 4); track e.id) {
                <li>
                  <span class="num">{{ e.at.slice(5, 10) }}</span>
                  <span>{{ e.kind === 'Cargo' ? 'Fió' : 'Abonó' }} @if (e.methodLabel) { <small class="hint">({{ e.methodLabel }})</small> } @if (e.note) { <small class="hint">· {{ e.note }}</small> }</span>
                  <span class="num" [class.pos]="e.kind === 'Abono'">{{ e.kind === 'Abono' ? '−' : '+' }}{{ e.amount | money }}</span>
                  @if (!e.fromSale) { <button class="x sm" type="button" (click)="remove(e.id)" aria-label="Borrar movimiento">✕</button> }
                </li>
              }
            </ul>
            @if (c.entries.length > 4) {
              <button class="danger-link" type="button" (click)="expanded.set(expanded() === c.customer ? null : c.customer)">{{ expanded() === c.customer ? 'Ver menos' : 'Ver todo (' + c.entries.length + ')' }}</button>
            }
            <div class="acts">
              @if (c.balance > 0) {
                <button class="btn btn-brand btn-sm" type="button" (click)="openForm(c, 'Abono')">Registrar pago</button>
              }
              <button class="btn btn-ghost btn-sm" type="button" (click)="openForm(c, 'Cargo')">+ Fiar</button>
            </div>
          </article>
        } @empty { <p class="hint">Nadie te debe. 🎉</p> }
      </div>
    }

    @if (form(); as f) {
      <div class="scrim" (click)="form.set(null)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Fiado">
        <form (ngSubmit)="save()">
          <h2>{{ f.kind === 'Abono' ? 'Registrar pago' : 'Fiado manual' }}</h2>
          <div class="field"><label for="c-name">Cliente</label><input id="c-name" name="customer" [(ngModel)]="f.customer" maxlength="80" required></div>
          <div class="field"><label for="c-amount">Valor</label><input id="c-amount" type="number" min="100" step="100" name="amount" [(ngModel)]="f.amount" required></div>
          @if (f.kind === 'Abono') {
            <p class="hint">¿Con qué pagó?</p>
            <div class="seg">
              @for (m of methods; track m.value) { <button type="button" [class.on]="f.method === m.value" (click)="f.method = m.value">{{ m.icon }} {{ m.label }}</button> }
            </div>
          }
          <div class="field"><label for="c-note">Nota</label><input id="c-note" name="note" [(ngModel)]="f.note" maxlength="200" [placeholder]="f.kind === 'Cargo' ? 'Qué se llevó' : ''"></div>
          <div class="acts"><span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="form.set(null)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar</button>
          </div>
        </form>
      </aside>
    }
  `,
  styles: `
    .cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 1rem; }
    .cust { display: grid; gap: .7rem; align-content: start; }
    .cust.paid { opacity: .65; }
    .cust header { display: flex; justify-content: space-between; gap: .8rem; align-items: flex-start; }
    .cust h3 { font-size: 1.1rem; margin-bottom: .3rem; word-break: break-word; }
    .cust .v { font-size: 1.4rem; }
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: .35rem; font-size: .86rem; }
    li { display: grid; grid-template-columns: auto 1fr auto auto; gap: .5rem; align-items: center; }
    .x.sm { width: 24px; height: 24px; font-size: .7rem; }
    .check { display: flex; gap: .4rem; align-items: center; font-weight: 700; cursor: pointer; }
  `,
})
export default class CreditsPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly methods = PAYMENTS.filter((p) => p.value !== 'Fiado');
  protected readonly data = signal<Credits | null>(null);
  protected readonly showPaid = signal(false);
  protected readonly expanded = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly form = signal<{ customer: string; kind: 'Cargo' | 'Abono'; amount: number | null; method: StorePayment; note: string } | null>(null);

  protected readonly visible = computed(() => (this.data()?.customers ?? []).filter((c) => this.showPaid() || c.balance > 0));

  constructor() {
    this.load();
  }

  protected openForm(c: CreditCustomer | null, kind: 'Cargo' | 'Abono'): void {
    this.form.set({ customer: c?.customer ?? '', kind, amount: kind === 'Abono' && c ? c.balance : null, method: 'Efectivo', note: '' });
  }

  protected save(): void {
    const f = this.form();
    if (!f || !f.customer.trim() || !(Number(f.amount) > 0)) {
      this.toast.error('Escribe el cliente y el valor.');
      return;
    }
    this.busy.set(true);
    this.api.addCredit({ customer: f.customer.trim(), kind: f.kind, amount: Number(f.amount), method: f.kind === 'Abono' ? f.method : null, note: f.note.trim() || null }).subscribe({
      next: () => { this.toast.ok(f.kind === 'Abono' ? 'Pago registrado.' : 'Fiado registrado.'); this.busy.set(false); this.form.set(null); this.load(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  protected remove(id: string): void {
    if (!confirm('¿Borrar este movimiento?')) return;
    this.api.deleteCredit(id).subscribe({ next: () => this.load(), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  private load(): void {
    this.api.credits().subscribe({ next: (d) => this.data.set(d), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }
}
