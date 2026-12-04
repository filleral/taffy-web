import { isPlatformBrowser } from '@angular/common';
import { Injectable, computed, inject, signal, PLATFORM_ID } from '@angular/core';
import { ApiService } from './api.service';
import { Menu, Product } from './models';
import { CartService } from '../cart/cart.service';

/** Estado del menú compartido por home, menú y checkout. Se carga una sola vez. */
@Injectable({ providedIn: 'root' })
export class MenuStore {
  private readonly api = inject(ApiService);
  private readonly cart = inject(CartService);

  private readonly _menu = signal<Menu | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  readonly menu = this._menu.asReadonly();
  readonly categories = computed(() => this._menu()?.categories ?? []);
  readonly featured = computed(() => this._menu()?.featured ?? []);
  readonly allProducts = computed<Product[]>(() => this.categories().flatMap((c) => c.products));

  load(force = false): void {
    // En el pre-render no se llama a la API: precios y disponibilidad siempre frescos desde el navegador.
    if (!this.isBrowser) return;
    if ((this._menu() && !force) || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.api.menu().subscribe({
      next: (menu) => {
        this._menu.set(menu);
        this.cart.syncWith(menu.categories.flatMap((c) => c.products));
        this.loading.set(false);
      },
      error: () => {
        this.error.set('No pudimos cargar el menú.');
        this.loading.set(false);
      },
    });
  }
}
