import { Injectable, signal } from '@angular/core';

export interface RecentOrder {
  code: string;
  number: number;
  createdAt: string;
}

const KEY = 'taffy.recent-orders.v1';

/** Guarda en este navegador los códigos de seguimiento de pedidos hechos sin cuenta. */
@Injectable({ providedIn: 'root' })
export class RecentOrders {
  readonly list = signal<RecentOrder[]>(this.load());

  add(order: RecentOrder): void {
    this.list.update((l) => [order, ...l.filter((o) => o.code !== order.code)].slice(0, 10));
    try {
      localStorage.setItem(KEY, JSON.stringify(this.list()));
    } catch {
      /* sin almacenamiento disponible */
    }
  }

  private load(): RecentOrder[] {
    try {
      const raw: unknown = JSON.parse(localStorage.getItem(KEY) ?? '[]');
      return Array.isArray(raw)
        ? raw
            .filter((o): o is RecentOrder => typeof o?.code === 'string' && /^[\w-]{16,32}$/.test(o.code) && typeof o?.number === 'number')
            .slice(0, 10)
        : [];
    } catch {
      return [];
    }
  }
}
