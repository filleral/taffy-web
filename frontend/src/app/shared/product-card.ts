import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Product } from '../core/api/models';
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
        @if (product().imageUrl) {
          <img [src]="product().imageUrl" [alt]="product().name" loading="lazy" referrerpolicy="no-referrer">
        } @else {
          <app-food-icon [name]="icon()" [size]="variant() === 'featured' ? 92 : 56" />
        }
      </div>
      <div class="body">
        <h3>{{ product().name }}</h3>
        @if (product().description) {
          <p class="desc">{{ product().description }}</p>
        }
      </div>
      <div class="foot">
        <span class="price">{{ product().price | money }}</span>
        @if (qty() === 0) {
          <button class="add" type="button" (click)="cart.add(product())" [attr.aria-label]="'Agregar ' + product().name">
            <span aria-hidden="true">+</span>
          </button>
        } @else {
          <div class="stepper" role="group" [attr.aria-label]="'Cantidad de ' + product().name">
            <button type="button" (click)="cart.setQuantity(product().id, qty() - 1)" aria-label="Quitar uno">−</button>
            <span aria-live="polite">{{ qty() }}</span>
            <button type="button" (click)="cart.add(product())" aria-label="Agregar uno">+</button>
          </div>
        }
      </div>
    </article>
  `,
  styles: `
    :host { display: block; }
    .tag-card {
      position: relative; height: 100%; display: grid; grid-template-rows: auto 1fr auto; gap: .9rem;
      padding: 1.2rem; background: #fffaf1; border: 2px solid var(--ink); border-radius: var(--radius);
      transition: transform .2s var(--ease), box-shadow .2s var(--ease), background .2s;
    }
    .tag-card:hover { transform: translate(-3px, -3px) rotate(-.4deg); box-shadow: var(--shadow-hard-lg); }
    .tag-card.in-cart { background: #fff3cf; }
    .badge {
      position: absolute; top: -12px; right: 14px; z-index: 1; padding: .3rem .7rem;
      background: var(--red); color: var(--paper); border: 2px solid var(--ink); border-radius: 999px;
      font-family: var(--font-mono); font-size: .68rem; font-weight: 700; letter-spacing: .06em; text-transform: uppercase;
      transform: rotate(3deg);
    }
    .art {
      display: grid; place-items: center; aspect-ratio: 16 / 9; border-radius: 12px;
      background: var(--paper-2); border: 2px dashed color-mix(in srgb, var(--ink) 25%, transparent); overflow: hidden;
    }
    .art img { width: 100%; height: 100%; object-fit: cover; }
    .tag-card:hover app-food-icon { animation: wobble .6s var(--ease); }
    h3 { font-size: 1.25rem; line-height: 1.1; }
    .desc { margin-top: .35rem; font-size: .9rem; color: var(--ink-soft); line-height: 1.35; }
    .foot { display: flex; align-items: center; justify-content: space-between; gap: .5rem; }
    .price { font-family: var(--font-mono); font-weight: 700; font-size: 1.15rem; }
    .add {
      width: 44px; height: 44px; border-radius: 50%; border: 2px solid var(--ink); background: var(--mustard);
      font-size: 1.6rem; font-weight: 800; line-height: 1; cursor: pointer; box-shadow: 3px 3px 0 var(--ink);
      transition: transform .15s var(--ease), background .15s;
    }
    .add:hover { background: var(--red); color: var(--paper); transform: rotate(90deg); }
    .stepper {
      display: flex; align-items: center; gap: .2rem; border: 2px solid var(--ink); border-radius: 999px;
      background: var(--ink); color: var(--paper); padding: 3px;
    }
    .stepper button {
      width: 32px; height: 32px; border-radius: 50%; border: none; background: var(--paper); color: var(--ink);
      font-weight: 800; cursor: pointer;
    }
    .stepper span { min-width: 26px; text-align: center; font-family: var(--font-mono); font-weight: 700; }
    .big { padding: 1.5rem; }
    .big h3 { font-size: 1.6rem; }
    .big .art { aspect-ratio: 4 / 3; background: var(--mustard-soft); }
    @keyframes wobble { 30% { transform: rotate(-8deg) scale(1.06); } 60% { transform: rotate(5deg); } }
  `,
})
export class ProductCard {
  protected readonly cart = inject(CartService);

  readonly product = input.required<Product>();
  readonly icon = input('combo');
  readonly variant = input<'default' | 'featured'>('default');

  protected readonly qty = computed(() => this.cart.quantityOf(this.product().id));
}
