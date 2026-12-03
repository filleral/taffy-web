import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { NEXT_STATUS, Order, OrderStatus, PAYMENT_LABEL, PAYMENT_STATUS_LABEL, STATUS_LABEL } from '../../../core/api/models';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Tablero de cocina en vivo: columnas por estado, se actualiza solo. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, DatePipe],
  template: `
    <div class="top">
      <div>
        <p class="eyebrow">En vivo · se actualiza cada 15 s</p>
        <h1>Pedidos <em class="script">en cocina</em></h1>
      </div>
      <button class="btn btn-cream btn-sm" type="button" (click)="load()" [disabled]="loading()">
        {{ loading() ? 'Actualizando…' : '↻ Actualizar' }}
      </button>
    </div>

    <div class="board">
      @for (col of columns; track col.status) {
        <section class="col" [class]="'col col-' + col.status">
          <header>
            <h2>{{ labels[col.status] }}</h2>
            <span class="count mono">{{ byStatus()[col.status].length }}</span>
          </header>
          <div class="cards">
            @for (o of byStatus()[col.status]; track o.id) {
              <article class="ticket">
                <div class="t-head">
                  <span class="mono n">#{{ o.number }}</span>
                  <span class="mono t">{{ o.createdAt | date: 'h:mm a' }}</span>
                </div>
                @if (o.paymentMethod === 'Online') {
                  <p class="paystate" [class.ok]="o.paymentStatus === 'Approved'" [class.bad]="o.paymentStatus === 'Rejected'">
                    💳 {{ paymentStatus[o.paymentStatus] }}
                  </p>
                }
                <p class="who">@if (o.isGuest) { <span class="tag guest">Invitado</span> } {{ o.customerName }} @if (o.customerPhone) { <a class="mono" [href]="'tel:' + o.customerPhone">{{ o.customerPhone }}</a> }</p>
                <ul class="mono">
                  @for (i of o.items; track i.productId) { <li><b>{{ i.quantity }}×</b> {{ i.productName }}</li> }
                </ul>
                @if (o.notes) { <p class="note">“{{ o.notes }}”</p> }
                <div class="meta">
                  <span class="tag" [class.deliv]="o.deliveryType === 'Delivery'">{{ o.deliveryType === 'Delivery' ? 'Domicilio' : 'Recoger' }}</span>
                  <span class="tag plain">{{ payment[o.paymentMethod] }}</span>
                  <span class="mono total">{{ o.total | money }}</span>
                </div>
                @if (o.address) {
                  <p class="addr">📍 {{ o.address }}@if (o.neighborhood) { · <b>{{ o.neighborhood }}</b>}</p>
                  @if (o.addressReference) { <p class="addr">↳ {{ o.addressReference }}</p> }
                }
                <div class="acts">
                  @if (next[o.status]; as n) {
                    <button class="btn btn-sm btn-sun" type="button" (click)="move(o, n)"
                      [disabled]="busy() === o.id || (o.paymentMethod === 'Online' && o.paymentStatus !== 'Approved')"
                      [title]="o.paymentMethod === 'Online' && o.paymentStatus !== 'Approved' ? 'Esperando el pago en línea' : ''">
                      {{ labels[n] }} →
                    </button>
                  }
                  @if (o.status === 'Pending' || o.status === 'Preparing') {
                    <button class="btn btn-sm btn-ghost" type="button" (click)="move(o, 'Cancelled')" [disabled]="busy() === o.id">Cancelar</button>
                  }
                </div>
              </article>
            } @empty {
              <p class="empty mono">— vacío —</p>
            }
          </div>
        </section>
      }
    </div>
  `,
  styleUrls: ['../admin.scss'],
  styles: `
    .board { display: grid; grid-template-columns: repeat(4, minmax(240px, 1fr)); gap: 1rem; overflow-x: auto; padding-bottom: 1rem; }
    @media (max-width: 1100px) { .board { grid-template-columns: repeat(2, minmax(0, 1fr)); overflow: visible; } }
    @media (max-width: 640px) { .board { grid-template-columns: 1fr; } .col { min-height: 0; } }
    .col { border: 2px solid var(--cocoa); border-radius: var(--radius); background: var(--blush); min-height: 60vh; display: flex; flex-direction: column; }
    .col header { display: flex; align-items: center; justify-content: space-between; padding: .9rem 1rem; border-bottom: 2px solid var(--cocoa); border-radius: 16px 16px 0 0; background: #fffdf9; }
    .col-Pending header { background: var(--sun); }
    .col-Preparing header { background: var(--brand); color: var(--cream); }
    .col-Ready header { background: var(--green); color: var(--cream); }
    h2 { font-size: 1.25rem; }
    .count { display: grid; place-items: center; min-width: 30px; height: 30px; border-radius: 50%; background: var(--cocoa); color: var(--cream); font-weight: 700; }
    .cards { display: grid; gap: .8rem; padding: .8rem; align-content: start; }
    .ticket { background: #fffefb; border: 2px solid var(--cocoa); border-radius: 10px; padding: .9rem; display: grid; gap: .55rem; animation: rise .3s var(--ease); }
    .t-head { display: flex; justify-content: space-between; align-items: baseline; }
    .n { font-weight: 700; font-size: 1.15rem; }
    .t { font-size: .75rem; color: var(--cocoa-soft); }
    .who { font-weight: 700; font-size: .92rem; display: flex; gap: .5rem; flex-wrap: wrap; }
    .who a { font-weight: 400; font-size: .8rem; }
    ul { list-style: none; padding: .5rem 0; margin: 0; border-block: 1px dashed var(--line); font-size: .82rem; display: grid; gap: .2rem; }
    .note { font-family: var(--font-script); font-style: italic; font-size: 1.05rem; background: var(--sun-soft); padding: .3rem .5rem; border-radius: 6px; }
    .meta { display: flex; gap: .35rem; align-items: center; flex-wrap: wrap; }
    .tag.deliv { background: var(--brand); color: var(--cream); }
    .tag.plain { background: var(--cream); }
    .total { margin-left: auto; font-weight: 700; }
    .addr { font-size: .82rem; }
    .paystate { font-size: .78rem; font-weight: 800; padding: .25rem .5rem; border-radius: 8px; background: var(--sun-soft); justify-self: start; }
    .paystate.ok { background: #d8f3e1; color: #1d6b3b; }
    .paystate.bad { background: #ffe3ef; color: var(--brand-deep); }
    .tag.guest { background: var(--blush); font-size: .6rem; padding: .1rem .4rem; }
    .acts { display: flex; gap: .4rem; flex-wrap: wrap; }
    .empty { text-align: center; color: var(--cocoa-soft); font-size: .8rem; padding: 2rem 0; }
  `,
})
export default class OrdersBoard {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly labels = STATUS_LABEL;
  protected readonly payment = PAYMENT_LABEL;
  protected readonly paymentStatus = PAYMENT_STATUS_LABEL;
  protected readonly next = NEXT_STATUS;
  protected readonly columns: { status: OrderStatus }[] = [
    { status: 'Pending' }, { status: 'Preparing' }, { status: 'Ready' }, { status: 'Delivered' },
  ];

  protected readonly orders = signal<Order[]>([]);
  protected readonly loading = signal(false);
  protected readonly busy = signal<string | null>(null);
  private knownIds = new Set<string>();

  protected readonly byStatus = computed(() => {
    const groups: Record<OrderStatus, Order[]> = { Pending: [], Preparing: [], Ready: [], Delivered: [], Cancelled: [] };
    for (const o of this.orders()) groups[o.status].push(o);
    // Más antiguos primero en las columnas activas (se atienden en orden de llegada).
    for (const s of ['Pending', 'Preparing', 'Ready'] as const) groups[s].reverse();
    groups.Delivered = groups.Delivered.slice(0, 12);
    return groups;
  });

  constructor() {
    this.load();
    const timer = setInterval(() => document.visibilityState === 'visible' && this.load(), 15_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected load(): void {
    this.loading.set(true);
    this.api.adminOrders(null, 1, 100).subscribe({
      next: (page) => {
        const fresh = page.items.filter((o) => o.status === 'Pending' && !this.knownIds.has(o.id));
        if (this.knownIds.size > 0 && fresh.length > 0) {
          this.toast.info(`🔔 ${fresh.length} pedido(s) nuevo(s)`);
        }
        this.knownIds = new Set(page.items.map((o) => o.id));
        this.orders.set(page.items);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  protected move(order: Order, status: OrderStatus): void {
    if (status === 'Cancelled' && !confirm(`¿Cancelar el pedido #${order.number}?`)) return;
    this.busy.set(order.id);
    this.api.updateOrderStatus(order.id, status).subscribe({
      next: (updated) => {
        this.orders.update((list) => list.map((o) => (o.id === updated.id ? updated : o)));
        this.busy.set(null);
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.busy.set(null);
      },
    });
  }
}
