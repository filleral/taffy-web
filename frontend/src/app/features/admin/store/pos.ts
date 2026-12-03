import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { Product } from '../../../core/api/models';
import { DaySales, PAYMENTS, StoreApi, StorePayment, todayIso } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

interface TicketLine { key: string; productId: string | null; name: string; price: number; listPrice: number; qty: number }

/** Caja rápida del local (hoja Registro): tocar productos, elegir cómo pagó y cobrar. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Registro de caja</p>
        <h1>Caja <em>rápida</em></h1>
        <p class="sub">Toca los productos, elige cómo te pagaron y cobra. Los pedidos de la web entregados entran solos.</p>
      </div>
    </header>

    <div class="pos">
      <section class="catalog">
        <div class="toolbar">
          <input class="search" type="search" placeholder="Buscar producto…" [ngModel]="term()" (ngModelChange)="term.set($event)" aria-label="Buscar producto">
        </div>
        <div class="seg cats">
          <button type="button" [class.on]="!cat()" (click)="cat.set('')">Todo</button>
          @for (c of categories(); track c) { <button type="button" [class.on]="cat() === c" (click)="cat.set(c)">{{ c }}</button> }
        </div>
        <div class="tiles">
          @for (p of visible(); track p.id) {
            <button type="button" class="tile" [class.out]="!p.isAvailable" (click)="add(p)">
              <b>{{ p.name }}</b>
              <span class="num">{{ p.price | money }}</span>
              @if (count(p.id); as n) { <span class="n">{{ n }}</span> }
            </button>
          } @empty { <p class="hint">No hay productos con ese filtro.</p> }
        </div>
      </section>

      @if (lines().length) {
        <button type="button" class="jump" (click)="toTicket()">Ver venta · {{ total() | money }} →</button>
      }
      <aside class="ticket box" id="ticket">
        <h2>Venta <small>{{ lines().length }} producto(s)</small></h2>
        @for (l of lines(); track l.key) {
          <div class="tl">
            <div class="tn"><b>{{ l.name }}</b>
              <input class="cell" type="number" min="0" step="100" [ngModel]="l.price" (ngModelChange)="setPrice(l.key, $event)" [attr.aria-label]="'Precio de ' + l.name">
            </div>
            <div class="stepper">
              <button type="button" (click)="setQty(l.key, l.qty - 1)" aria-label="Quitar uno">−</button>
              <span>{{ l.qty }}</span>
              <button type="button" (click)="setQty(l.key, l.qty + 1)" aria-label="Agregar uno">+</button>
            </div>
            <span class="num">{{ l.price * l.qty | money }}</span>
          </div>
        } @empty {
          <p class="hint">Toca un producto para agregarlo.</p>
        }

        <details class="free">
          <summary>+ Producto que no está en el menú</summary>
          <div class="row2" style="margin-top:.5rem">
            <input class="cell" placeholder="Nombre (ej. Bolsa)" [(ngModel)]="freeName" maxlength="120">
            <input class="cell" type="number" min="0" step="100" placeholder="Precio" [(ngModel)]="freePrice">
          </div>
          <button class="btn btn-ghost btn-sm" type="button" style="margin-top:.5rem" (click)="addFree()">Agregar</button>
        </details>

        <p class="lbl">¿Cómo pagó?</p>
        <div class="seg">
          @for (m of payments; track m.value) {
            <button type="button" [class.on]="payment() === m.value" (click)="payment.set(m.value)">{{ m.icon }} {{ m.label }}</button>
          }
        </div>
        <div class="field">
          <label for="pos-customer">{{ payment() === 'Fiado' ? 'Cliente (obligatorio para fiar)' : 'Cliente / nota (opcional)' }}</label>
          <input id="pos-customer" [ngModel]="customer()" (ngModelChange)="customer.set($event)" maxlength="80" [class.err]="payment() === 'Fiado' && !customer().trim()">
        </div>
        <div class="field">
          <label for="pos-date">Fecha</label>
          <input id="pos-date" type="date" [max]="today" [ngModel]="date()" (ngModelChange)="date.set($event)">
        </div>
        <div class="total">
          <span>Total</span><span class="num">{{ total() | money }}</span>
        </div>
        <div class="acts">
          <button class="btn btn-ghost" type="button" (click)="clear()" [disabled]="!lines().length">Limpiar</button>
          <span class="spacer"></span>
          <button class="btn btn-brand" type="button" (click)="charge()" [disabled]="!lines().length || busy() || (payment() === 'Fiado' && !customer().trim())">
            {{ busy() ? 'Guardando…' : 'Cobrar ' + (total() | money) }}
          </button>
        </div>
      </aside>
    </div>

    <section class="box" style="margin-top:1.4rem">
      <h2>
        Ventas del día
        <input type="date" class="cell" style="width:auto" [max]="today" [ngModel]="listDate()" (ngModelChange)="listDate.set($event); loadDay()">
      </h2>
      @if (day(); as d) {
        <div class="kpis">
          <div class="kpi hot"><span class="k">Total</span><span class="v">{{ d.total | money }}</span><span class="s">{{ d.count }} ventas</span></div>
          <div class="kpi"><span class="k">Ganancia por receta</span><span class="v">{{ d.profit | money }}</span></div>
          <div class="kpi"><span class="k">Ticket promedio</span><span class="v">{{ d.averageTicket | money }}</span></div>
          @for (p of d.byPayment; track p.method) {
            <div class="kpi"><span class="k">{{ p.label }}</span><span class="v">{{ p.total | money }}</span><span class="s">{{ p.count }} ventas</span></div>
          }
        </div>
        <div class="table-wrap">
          <table class="compact">
            <thead><tr><th>Hora</th><th>Productos</th><th>Pago</th><th>Cliente</th><th class="r">Total</th><th class="r">Ganancia</th><th></th></tr></thead>
            <tbody>
              @for (s of d.sales; track s.id) {
                <tr [class.void]="s.isVoided">
                  <td class="num">{{ time(s.at) }}</td>
                  <td>
                    @if (s.channel === 'Web') { <span class="chip">Web</span> }
                    @for (l of s.lines; track $index) { {{ l.quantity }}× {{ l.product }}@if (!$last) {, } }
                  </td>
                  <td>{{ s.paymentLabel }}</td>
                  <td>{{ s.customer }}</td>
                  <td class="r num">{{ s.total | money }}</td>
                  <td class="r num">{{ s.profit | money }}</td>
                  <td class="r">@if (!s.isVoided) { <button class="danger-link" type="button" (click)="voidSale(s.id)">Anular</button> } @else { <span class="hint">Anulada</span> }</td>
                </tr>
              } @empty { <tr><td colspan="7" class="empty">No hay ventas este día.</td></tr> }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
  styles: `
    .pos { display: grid; grid-template-columns: 1fr minmax(320px, 400px); gap: 1.2rem; align-items: start; }
    .cats { margin-bottom: 1rem; }
    .tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: .6rem; }
    .tile {
      position: relative; display: grid; gap: .3rem; text-align: left; padding: .8rem; min-height: 86px; border: 2px solid var(--cocoa);
      border-radius: 16px; background: #fffdf9; color: var(--cocoa); cursor: pointer; font: inherit; transition: transform .12s var(--ease), background .12s;
      b { font-size: .92rem; line-height: 1.15; }
      &:hover { background: var(--sun-soft); transform: translateY(-2px); }
      &:active { transform: scale(.97); }
      &.out { opacity: .55; }
    }
    .tile .n {
      position: absolute; top: -8px; right: -8px; min-width: 26px; height: 26px; padding: 0 .3rem; border-radius: 999px; display: grid; place-items: center;
      background: var(--brand); color: #fff; font-weight: 800; font-size: .8rem; border: 2px solid var(--cocoa);
    }
    .ticket { position: sticky; top: 1rem; display: grid; gap: .8rem; }
    .tl { display: grid; grid-template-columns: 1fr auto auto; gap: .5rem; align-items: center; padding-bottom: .6rem; border-bottom: 1px dashed var(--line); }
    .tn { display: grid; gap: .25rem; } .tn input { max-width: 110px; padding: .25rem .5rem; }
    .stepper { display: flex; align-items: center; gap: .15rem; background: var(--cocoa); color: var(--cream); border-radius: 999px; padding: 2px; }
    .stepper button { width: 28px; height: 28px; border-radius: 50%; border: none; background: var(--cream); font-weight: 800; cursor: pointer; }
    .stepper span { min-width: 22px; text-align: center; font-weight: 700; }
    .lbl { font-family: var(--font-mono); font-size: .72rem; letter-spacing: .12em; text-transform: uppercase; font-weight: 700; }
    .free summary { cursor: pointer; font-weight: 700; font-size: .85rem; color: var(--cocoa-soft); }
    .total { display: flex; justify-content: space-between; font-family: var(--font-display); font-size: 1.6rem; font-weight: 700; border-top: 2px solid var(--cocoa); padding-top: .6rem; }
    input.err { border-color: var(--brand) !important; }
    .jump { display: none; }
    @media (max-width: 960px) {
      .pos { grid-template-columns: 1fr; } .ticket { position: static; }
      .jump {
        display: block; position: fixed; left: 1rem; right: 1rem; bottom: 1rem; z-index: 30; padding: .9rem; border-radius: 999px;
        border: 2px solid var(--cocoa); background: var(--brand); color: #fff; font-weight: 800; font-size: 1rem; box-shadow: var(--shadow-hard);
      }
    }
  `,
})
export default class PosPage {
  private readonly api = inject(ApiService);
  private readonly store = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly payments = PAYMENTS;
  protected readonly today = todayIso();
  protected readonly products = signal<Product[]>([]);
  protected readonly term = signal('');
  protected readonly cat = signal('');
  protected readonly lines = signal<TicketLine[]>([]);
  protected readonly payment = signal<StorePayment>('Efectivo');
  protected readonly customer = signal('');
  protected readonly date = signal(this.today);
  protected readonly busy = signal(false);
  protected readonly listDate = signal(this.today);
  protected readonly day = signal<DaySales | null>(null);
  protected freeName = '';
  protected freePrice: number | null = null;

  protected readonly categories = computed(() => [...new Set(this.products().map((p) => p.categoryName))]);
  protected readonly visible = computed(() => {
    const t = this.term().trim().toLowerCase();
    return this.products().filter((p) => (!this.cat() || p.categoryName === this.cat()) && (!t || p.name.toLowerCase().includes(t)));
  });
  protected readonly total = computed(() => this.lines().reduce((s, l) => s + l.price * l.qty, 0));

  constructor() {
    this.api.adminProducts().subscribe({ next: (p) => this.products.set(p), error: (e: unknown) => this.toast.error(problemMessage(e)) });
    this.loadDay();
  }

  protected count(id: string): number {
    return this.lines().find((l) => l.productId === id)?.qty ?? 0;
  }

  protected add(p: Product): void {
    this.lines.update((ls) => {
      const found = ls.find((l) => l.productId === p.id);
      return found
        ? ls.map((l) => (l === found ? { ...l, qty: l.qty + 1 } : l))
        : [...ls, { key: p.id, productId: p.id, name: p.name, price: p.price, listPrice: p.price, qty: 1 }];
    });
  }

  protected addFree(): void {
    const name = this.freeName.trim();
    const price = Number(this.freePrice);
    if (!name || !(price > 0)) {
      this.toast.error('Escribe el nombre y el precio.');
      return;
    }
    this.lines.update((ls) => [...ls, { key: crypto.randomUUID(), productId: null, name, price, listPrice: price, qty: 1 }]);
    this.freeName = '';
    this.freePrice = null;
  }

  protected setQty(key: string, qty: number): void {
    this.lines.update((ls) => (qty <= 0 ? ls.filter((l) => l.key !== key) : ls.map((l) => (l.key === key ? { ...l, qty: Math.min(qty, 500) } : l))));
  }

  protected setPrice(key: string, price: number): void {
    this.lines.update((ls) => ls.map((l) => (l.key === key ? { ...l, price: Math.max(0, Number(price) || 0) } : l)));
  }

  protected toTicket(): void {
    document.getElementById('ticket')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  protected clear(): void {
    this.lines.set([]);
    this.customer.set('');
  }

  protected charge(): void {
    this.busy.set(true);
    this.store.createSale({
      payment: this.payment(),
      customer: this.customer().trim() || null,
      date: this.date() === this.today ? null : this.date(),
      lines: this.lines().map((l) => ({
        productId: l.productId, quantity: l.qty, unitPrice: l.productId && l.price === l.listPrice ? null : l.price, name: l.productId ? null : l.name,
      })),
    }).subscribe({
      next: (s) => {
        this.toast.ok(`Venta registrada: ${s.total.toLocaleString('es-CO', { style: 'currency', currency: 'COP', maximumFractionDigits: 0 })}`);
        this.busy.set(false);
        this.clear();
        this.payment.set('Efectivo');
        this.listDate.set(this.date());
        this.loadDay();
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected voidSale(id: string): void {
    if (!confirm('¿Anular esta venta? Se devuelven los insumos y, si era fiada, se borra la deuda.')) return;
    this.store.voidSale(id).subscribe({
      next: () => { this.toast.ok('Venta anulada.'); this.loadDay(); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected loadDay(): void {
    this.store.daySales(this.listDate()).subscribe({ next: (d) => this.day.set(d), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  protected time(at: string): string {
    return new Intl.DateTimeFormat('es-CO', { hour: 'numeric', minute: '2-digit', timeZone: 'America/Bogota' }).format(new Date(at));
  }
}
