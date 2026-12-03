import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { Product } from '../core/api/models';
import { photoFor } from '../core/brand';
import { CartService } from '../core/cart/cart.service';
import { FoodIcon } from './food-icon';
import { MoneyPipe } from './money.pipe';

@Component({
  selector: 'app-product-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FoodIcon],
  template: `
    <article class="tag-card" [class.big]="variant() === 'featured'" [class.in-cart]="qty() > 0">
      @if (product().badge) {
        <span class="badge">{{ product().badge }}</span>
      }
      <div class="art">
        @if (photo(); as src) {
          <img [src]="src" [alt]="product().name" loading="lazy" decoding="async" referrerpolicy="no-referrer">
        } @else {
          <app-food-icon [name]="icon()" [size]="variant() === 'featured' ? 92 : 56" />
        }
      </div>
      <div class="body">
        @if (left() !== null && left()! <= 5) {
          <p class="left">🔥 ¡Quedan {{ left() }}!</p>
        }
        <h3>{{ product().name }}</h3>
        @if (product().description) {
          <p class="desc">{{ product().description }}</p>
        }
      </div>
      <div class="foot">
        <span class="price">{{ product().price | money }}</span>
        <button class="buy" type="button" (click)="buyNow()" [attr.aria-label]="'Comprar ya ' + product().name">Comprar ya</button>
        @if (qty() === 0) {
          <button class="add" type="button" (click)="cart.add(product())" [attr.aria-label]="'Agregar ' + product().name">
            <span aria-hidden="true">+</span>
          </button>
        } @else {
          <div class="stepper" role="group" [attr.aria-label]="'Cantidad de ' + product().name">
            <button type="button" (click)="cart.setQuantity(product().id, qty() - 1)" aria-label="Quitar uno">−</button>
            <span aria-live="polite">{{ qty() }}</span>
            <button type="button" (click)="cart.add(product())" [disabled]="maxed()" aria-label="Agregar uno">+</button>
          </div>
        }
      </div>
    </article>
  `,
  styles: `
    :host { display: block; }
    .tag-card {
      position: relative; height: 100%; display: grid; grid-template-rows: auto 1fr auto; gap: .9rem;
      padding: 1.2rem; background: #fffdf9; border: 2px solid var(--cocoa); border-radius: var(--radius);
      transition: transform .2s var(--ease), box-shadow .2s var(--ease), background .2s;
    }
    .tag-card:hover { transform: translate(-3px, -3px) rotate(-.4deg); box-shadow: var(--shadow-hard-lg); }
    .tag-card.in-cart { background: #ffe9f2; border-color: var(--brand); }
    .badge {
      position: absolute; top: -12px; right: 14px; z-index: 1; padding: .3rem .7rem;
      background: var(--brand); color: var(--cream); border: 2px solid var(--cocoa); border-radius: 999px;
      font-family: var(--font-mono); font-size: .68rem; font-weight: 700; letter-spacing: .06em; text-transform: uppercase;
      transform: rotate(3deg);
    }
    .art {
      display: grid; place-items: center; aspect-ratio: 16 / 9; border-radius: 12px;
      background: var(--blush) var(--checker-soft); border: 2px solid var(--cocoa); overflow: hidden;
    }
    .art img { width: 100%; height: 100%; object-fit: cover; }
    .tag-card:hover app-food-icon { animation: wobble .6s var(--ease); }
    h3 { font-size: 1.3rem; line-height: 1.1; font-weight: 600; }
    .desc { margin-top: .35rem; font-size: .9rem; color: var(--cocoa-soft); line-height: 1.35; }
    .foot { display: flex; align-items: center; justify-content: space-between; gap: .5rem; }
    .price { font-family: var(--font-mono); font-weight: 700; font-size: 1.15rem; margin-right: auto; }
    .buy {
      padding: .45rem .8rem; border-radius: 999px; border: 2px solid var(--cocoa); background: var(--brand); color: #fff;
      font-family: var(--font-display); font-weight: 600; font-size: .82rem; cursor: pointer; white-space: nowrap;
      transition: transform .15s var(--ease), background .15s;
    }
    .buy:hover { background: var(--brand-deep); transform: translateY(-2px); }
    .add {
      width: 44px; height: 44px; border-radius: 50%; border: 2px solid var(--cocoa); background: var(--sun);
      font-size: 1.6rem; font-weight: 800; line-height: 1; cursor: pointer; box-shadow: 3px 3px 0 var(--cocoa);
      transition: transform .15s var(--ease), background .15s;
    }
    .add:hover { background: var(--brand); color: #fff; transform: rotate(90deg); }
    .stepper {
      display: flex; align-items: center; gap: .2rem; border: 2px solid var(--cocoa); border-radius: 999px;
      background: var(--cocoa); color: var(--cream); padding: 3px;
    }
    .stepper button {
      width: 32px; height: 32px; border-radius: 50%; border: none; background: var(--cream); color: var(--cocoa);
      font-weight: 800; cursor: pointer;
    }
    .stepper button:disabled { opacity: .4; cursor: not-allowed; }
    .left { font-size: .78rem; font-weight: 800; color: var(--brand-deep); margin-bottom: .2rem; }
    .stepper span { min-width: 26px; text-align: center; font-family: var(--font-mono); font-weight: 700; }
    .big { padding: 1.5rem; }
    .big h3 { font-size: 1.6rem; }
    .big .art { aspect-ratio: 4 / 3; }
    @keyframes wobble { 30% { transform: rotate(-8deg) scale(1.06); } 60% { transform: rotate(5deg); } }
  `,
})
export class ProductCard {
  protected readonly cart = inject(CartService);
  private readonly router = inject(Router);

  readonly product = input.required<Product>();
  readonly icon = input('combo');
  readonly variant = input<'default' | 'featured'>('default');

  protected readonly qty = computed(() => this.cart.quantityOf(this.product().id));
  /** Agrega (si no estaba) y va directo a pagar. */
  protected buyNow(): void {
    if (this.qty() === 0) this.cart.add(this.product());
    void this.router.navigateByUrl('/pedido');
  }

  /** Unidades disponibles (null = sin límite). */
  protected readonly left = computed(() => this.product().stock);
  protected readonly maxed = computed(() => this.left() !== null && this.qty() >= this.left()!);

  protected readonly photo = computed(() => photoFor(this.product().slug, this.product().imageUrl));
}
