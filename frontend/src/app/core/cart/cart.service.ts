import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { AnalyticsService } from '../analytics/analytics.service';
import { Product } from '../api/models';

export interface CartLine {
  productId: string;
  name: string;
  price: number;
  quantity: number;
}

const STORAGE_KEY = 'taffy.cart.v1';
const MAX_QTY = 50;

/**
 * Carrito con signals, persistido en localStorage.
 * Los precios aquí son solo para mostrar: la API recalcula todo con los precios reales.
 */
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly analytics = inject(AnalyticsService);
  private readonly _lines = signal<CartLine[]>(this.load());

  readonly lines = this._lines.asReadonly();
  readonly count = computed(() => this._lines().reduce((n, l) => n + l.quantity, 0));
  readonly subtotal = computed(() => this._lines().reduce((s, l) => s + l.price * l.quantity, 0));
  readonly isOpen = signal(false);
  readonly bump = signal(0);

  constructor() {
    effect(() => {
      try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(this._lines()));
      } catch {
        /* modo privado o cuota llena: el carrito sigue en memoria */
      }
    });
  }

  quantityOf(productId: string): number {
    return this._lines().find((l) => l.productId === productId)?.quantity ?? 0;
  }

  add(product: Product, quantity = 1): void {
    this._lines.update((lines) => {
      const existing = lines.find((l) => l.productId === product.id);
      if (existing) {
        return lines.map((l) =>
          l.productId === product.id ? { ...l, quantity: Math.min(MAX_QTY, l.quantity + quantity) } : l,
        );
      }
      return [...lines, { productId: product.id, name: product.name, price: product.price, quantity }];
    });
    this.bump.update((n) => n + 1);
    this.analytics.addToCart({ item_id: product.id, item_name: product.name, item_category: product.categoryName, price: product.price, quantity });
  }

  setQuantity(productId: string, quantity: number): void {
    if (quantity <= 0) {
      this.remove(productId);
      return;
    }
    this._lines.update((lines) =>
      lines.map((l) => (l.productId === productId ? { ...l, quantity: Math.min(MAX_QTY, quantity) } : l)),
    );
  }

  remove(productId: string): void {
    this._lines.update((lines) => lines.filter((l) => l.productId !== productId));
  }

  clear(): void {
    this._lines.set([]);
  }

  /** Sincroniza nombres y precios con el menú actual y descarta productos que ya no existen. */
  syncWith(products: Product[]): void {
    const byId = new Map(products.map((p) => [p.id, p]));
    this._lines.update((lines) =>
      lines
        .filter((l) => byId.has(l.productId))
        .map((l) => {
          const p = byId.get(l.productId)!;
          return { ...l, name: p.name, price: p.price };
        }),
    );
  }

  private load(): CartLine[] {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      const parsed: unknown = raw ? JSON.parse(raw) : [];
      if (!Array.isArray(parsed)) return [];
      // Validación defensiva: localStorage es entrada no confiable.
      return parsed
        .filter(
          (l): l is CartLine =>
            typeof l?.productId === 'string' &&
            typeof l?.name === 'string' &&
            typeof l?.price === 'number' &&
            Number.isInteger(l?.quantity) &&
            l.quantity > 0,
        )
        .map((l) => ({ ...l, quantity: Math.min(MAX_QTY, l.quantity) }))
        .slice(0, 40);
    } catch {
      return [];
    }
  }
}
