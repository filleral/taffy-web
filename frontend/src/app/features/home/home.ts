import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MenuStore } from '../../core/api/menu.store';
import { BRAND, whatsappLink } from '../../core/brand';
import { CartService } from '../../core/cart/cart.service';
import { FoodIcon } from '../../shared/food-icon';
import { MoneyPipe } from '../../shared/money.pipe';
import { ProductCard } from '../../shared/product-card';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ProductCard, FoodIcon, MoneyPipe],
  templateUrl: './home.html',
  styleUrl: './home.scss',
})
export default class Home {
  protected readonly store = inject(MenuStore);
  protected readonly cart = inject(CartService);
  protected readonly brand = BRAND;

  protected readonly wa = whatsappLink('¡Hola Taffy! Quiero hacer un pedido 😊');
  protected readonly waEvents = whatsappLink('¡Hola Taffy! Quiero cotizar un pedido grande de empanadas para un evento.');
  protected waLink(i: number): string {
    return whatsappLink('¡Hola Taffy! Quiero hacer un pedido a domicilio.', i);
  }

  protected readonly hero = computed(() =>
    this.store.featured().find((p) => p.slug === 'combo-pareja') ?? this.store.featured()[0] ?? null,
  );
  protected readonly featured = computed(() => this.store.featured().filter((p) => p.id !== this.hero()?.id).slice(0, 4));
  protected readonly iconByCategory = computed(
    () => new Map(this.store.categories().map((c) => [c.id, c.icon] as const)),
  );

  protected readonly ticker = ['Empanadas', 'Arepas', 'Hamburguesas', 'Patacones', 'Salchipapas', 'DoriLocos', 'Combos'];

  constructor() {
    this.store.load();
  }
}
