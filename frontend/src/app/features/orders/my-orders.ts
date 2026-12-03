import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api/api.service';
import { Loyalty, Order, PAYMENT_LABEL } from '../../core/api/models';
import { LoyaltyCard } from '../../shared/loyalty-card';
import { ToastService } from '../../core/ui/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { StatusTrack } from '../../shared/status-track';

const ACTIVE = new Set(['Pending', 'Preparing', 'Ready']);

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, DatePipe, RouterLink, StatusTrack, LoyaltyCard],
  template: `
    <section class="wrap page">
      <p class="eyebrow">Tu historial</p>
      <h1>Mis <em class="script">pedidos</em></h1>

      @if (loyalty(); as l) {
        <app-loyalty-card [loyalty]="l" (changed)="loadLoyalty()" />
      }

      @if (loading() && orders().length === 0) {
        @for (i of [1, 2]; track i) { <div class="skeleton" style="height: 220px; margin-bottom: 1.5rem"></div> }
      } @else if (orders().length === 0) {
        <div class="card empty">
          <p class="script big">Aún no has pedido nada.</p>
          <a class="btn btn-brand" routerLink="/menu">Pedir ahora</a>
        </div>
      } @else {
        <div class="list">
          @for (o of orders(); track o.id) {
            <article class="order card" [class.fresh]="o.id === nuevo()">
              <header>
                <div>
                  <p class="mono num">#{{ o.number }}</p>
                  <p class="mono when">{{ o.createdAt | date: 'd MMM, h:mm a' }}</p>
                </div>
                <div class="right">
                  <p class="total mono">{{ o.total | money }}</p>
                  <a class="see" [routerLink]="['/pedido/seguimiento', o.trackingCode]">Ver detalle →</a>
                </div>
              </header>
              <app-status-track [status]="o.status" />
              <ul class="items mono">
                @for (i of o.items; track i.productId) {
                  <li><span>{{ i.quantity }}× {{ i.productName }}</span><span>{{ i.lineTotal | money }}</span></li>
                }
              </ul>
              <footer>
                <span class="tag">{{ o.deliveryType === 'Delivery' ? 'Domicilio' : 'Recoger' }}</span>
                <span class="tag pay">{{ payment[o.paymentMethod] }}</span>
                @if (o.status === 'Pending') {
                  <button class="btn btn-ghost btn-sm" type="button" (click)="cancel(o)">Cancelar</button>
                }
              </footer>
            </article>
          }
        </div>
      }
    </section>
  `,
  styles: `
    .page { padding: 3rem 0 6rem; }
    h1 { font-size: clamp(2.8rem, 7vw, 5rem); margin: .5rem 0 2.5rem; }
    h1 em { color: var(--brand); }
    .empty { padding: 2.5rem; display: grid; gap: 1rem; justify-items: start; }
    .big { font-size: 2rem; }
    .list { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 460px), 1fr)); gap: 1.6rem; }
    @media (max-width: 480px) { .order { padding: 1.1rem !important; } .num { font-size: 1.3rem !important; } }
    .order { padding: 1.5rem; display: grid; gap: 1.3rem; animation: rise .4s var(--ease) both; }
    .order.fresh { background: #ffe9f2; box-shadow: var(--shadow-hard-lg); }
    header { display: flex; justify-content: space-between; align-items: flex-start; }
    .num { font-size: 1.6rem; font-weight: 700; }
    .when { font-size: .78rem; color: var(--cocoa-soft); }
    .total { font-size: 1.4rem; font-weight: 700; background: var(--sun); padding: .2rem .6rem; border: 2px solid var(--cocoa); border-radius: 8px; }
    .items { list-style: none; padding: 1rem 0 0; margin: 0; border-top: 2px dashed var(--line); display: grid; gap: .35rem; font-size: .85rem; }
    .items li { display: flex; justify-content: space-between; }
    footer { display: flex; gap: .5rem; align-items: center; flex-wrap: wrap; }
    .pay { background: var(--cream); }
    footer .btn { margin-left: auto; }
    .right { display: grid; justify-items: end; gap: .3rem; }
    .see { font-size: .82rem; color: var(--brand); font-weight: 700; }
  `,
})
export default class MyOrders {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  /** ?nuevo=<id> resalta el pedido recién creado. */
  readonly nuevo = input<string>();

  protected readonly orders = signal<Order[]>([]);
  protected readonly loading = signal(true);
  protected readonly payment = PAYMENT_LABEL;
  protected readonly loyalty = signal<Loyalty | null>(null);

  constructor() {
    this.load();
    this.loadLoyalty();
    // Actualiza el estado cada 20 s mientras haya pedidos activos.
    const timer = setInterval(() => {
      if (document.visibilityState === 'visible' && this.orders().some((o) => ACTIVE.has(o.status))) this.load();
    }, 20_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected loadLoyalty(): void {
    this.api.loyalty().subscribe({ next: (l) => this.loyalty.set(l), error: () => this.loyalty.set(null) });
  }

  protected cancel(order: Order): void {
    if (!confirm(`¿Cancelar el pedido #${order.number}?`)) return;
    this.api.cancelOrder(order.id).subscribe({
      next: (updated) => {
        this.orders.update((list) => list.map((o) => (o.id === updated.id ? updated : o)));
        this.toast.info('Pedido cancelado.');
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  private load(): void {
    this.api.myOrders().subscribe({
      next: (list) => {
        this.orders.set(list);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }
}
