import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { CartService } from '../core/cart/cart.service';
import { MoneyPipe } from '../shared/money.pipe';

/** El carrito es una "comanda" de cocina: papel térmico, tipografía mono y borde dentado. */
@Component({
  selector: 'app-cart-drawer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe],
  host: { '(document:keydown.escape)': 'close()' },
  template: `
    @if (cart.isOpen()) {
      <div class="scrim" (click)="close()" aria-hidden="true"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="cart-title">
        <div class="ticket">
          <header>
            <p class="mono small">COMIDAS TAFFY · COMANDA</p>
            <h2 id="cart-title">Tu pedido</h2>
            <p class="mono small">{{ today }}</p>
            <button class="close" type="button" (click)="close()" aria-label="Cerrar">✕</button>
          </header>

          @if (cart.lines().length === 0) {
            <div class="empty">
              <p class="script big">Todavía no hay nada aquí.</p>
              <p>Agrega algo rico del menú.</p>
              <button class="btn btn-sun" type="button" (click)="goMenu()">Ver el menú</button>
            </div>
          } @else {
            <ul class="lines">
              @for (line of cart.lines(); track line.productId) {
                <li>
                  <div class="line-top">
                    <span class="name">{{ line.name }}</span>
                    <span class="leader"></span>
                    <span class="mono">{{ line.price * line.quantity | money }}</span>
                  </div>
                  <div class="qty">
                    <button type="button" (click)="cart.setQuantity(line.productId, line.quantity - 1)"
                      [attr.aria-label]="'Quitar uno de ' + line.name">−</button>
                    <span class="mono" aria-live="polite">{{ line.quantity }}</span>
                    <button type="button" (click)="cart.setQuantity(line.productId, line.quantity + 1)"
                      [attr.aria-label]="'Agregar uno de ' + line.name">+</button>
                    <span class="mono unit">× {{ line.price | money }}</span>
                  </div>
                </li>
              }
            </ul>

            <div class="totals mono">
              <div><span>Subtotal</span><span>{{ cart.subtotal() | money }}</span></div>
              <div class="muted"><span>Domicilio</span><span>se calcula al confirmar</span></div>
              <div class="grand"><span>TOTAL</span><span>{{ cart.subtotal() | money }}</span></div>
            </div>

            <button class="btn btn-brand btn-block" type="button" (click)="checkout()">
              Confirmar pedido · {{ items() }}
            </button>
            <button class="link" type="button" (click)="cart.clear()">Vaciar pedido</button>
          }
          <p class="mono small thanks">*** GRACIAS POR PREFERIRNOS ***</p>
        </div>
      </aside>
    }
  `,
  styles: `
    .scrim { position: fixed; inset: 0; background: rgba(58,30,18,.45); z-index: 60; animation: fade .2s; }
    .drawer {
      position: fixed; z-index: 61; top: 0; right: 0; height: 100dvh; width: min(440px, 100%);
      padding: 1rem; overflow-y: auto; animation: slide .35s var(--ease);
    }
    .ticket {
      position: relative; background: #fffefb; padding: 1.6rem 1.4rem 2.2rem;
      border: 2px solid var(--cocoa); border-bottom: none; box-shadow: var(--shadow-hard-lg);
      font-family: var(--font-mono); min-height: calc(100% - 20px);
    }
    .ticket::after {
      content: ''; position: absolute; left: -2px; right: -2px; bottom: -14px; height: 14px;
      background: linear-gradient(135deg, #fffefb 50%, transparent 50%) 0 0 / 14px 14px,
                  linear-gradient(-135deg, #fffefb 50%, transparent 50%) 0 0 / 14px 14px;
    }
    header { text-align: center; border-bottom: 2px dashed var(--cocoa); padding-bottom: 1rem; margin-bottom: 1rem; position: relative; }
    h2 { font-family: var(--font-display); font-size: 2.2rem; margin: .3rem 0; }
    .small { font-size: .72rem; letter-spacing: .15em; color: var(--cocoa-soft); }
    .close {
      position: absolute; top: -.6rem; right: -.4rem; width: 36px; height: 36px; border-radius: 50%;
      border: 2px solid var(--cocoa); background: var(--cream); cursor: pointer; font-weight: 700;
    }
    .empty { text-align: center; display: grid; gap: .8rem; justify-items: center; padding: 2rem 0; font-family: var(--font-display); }
    .big { font-size: 1.6rem; }
    .lines { list-style: none; padding: 0; margin: 0; display: grid; gap: 1rem; }
    .line-top { display: flex; align-items: baseline; gap: .5rem; font-size: .92rem; }
    .name { font-weight: 700; }
    .leader { flex: 1; border-bottom: 2px dotted var(--cocoa-soft); transform: translateY(-4px); }
    .qty { display: flex; align-items: center; gap: .6rem; margin-top: .35rem; }
    .qty button {
      width: 28px; height: 28px; border-radius: 8px; border: 2px solid var(--cocoa);
      background: var(--cream); cursor: pointer; font-weight: 800; line-height: 1;
    }
    .qty button:hover { background: var(--sun); }
    .unit { color: var(--cocoa-soft); font-size: .8rem; }
    .totals { border-top: 2px dashed var(--cocoa); margin: 1.4rem 0 1.2rem; padding-top: 1rem; display: grid; gap: .4rem; font-size: .9rem; }
    .totals div { display: flex; justify-content: space-between; }
    .muted { color: var(--cocoa-soft); font-size: .78rem; }
    .grand { font-weight: 700; font-size: 1.15rem; border-top: 2px solid var(--cocoa); padding-top: .6rem; margin-top: .3rem; }
    .link { display: block; margin: .9rem auto 0; background: none; border: none; text-decoration: underline; cursor: pointer; color: var(--cocoa-soft); font-family: var(--font-mono); font-size: .8rem; }
    .thanks { text-align: center; margin-top: 2rem; }
    @keyframes slide { from { transform: translateX(105%); } }
    @keyframes fade { from { opacity: 0; } }
  `,
})
export class CartDrawer {
  protected readonly cart = inject(CartService);
  private readonly router = inject(Router);

  protected readonly today = new Intl.DateTimeFormat('es-CO', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date());
  protected readonly items = computed(() => {
    const n = this.cart.count();
    return `${n} ${n === 1 ? 'producto' : 'productos'}`;
  });

  protected close(): void {
    this.cart.isOpen.set(false);
  }

  protected goMenu(): void {
    this.close();
    void this.router.navigateByUrl('/menu');
  }

  protected checkout(): void {
    this.close();
    void this.router.navigateByUrl('/pedido');
  }
}
