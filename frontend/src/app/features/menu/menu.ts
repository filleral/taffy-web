import {
  AfterViewChecked, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal,
} from '@angular/core';
import { MenuStore } from '../../core/api/menu.store';
import { CartService } from '../../core/cart/cart.service';
import { FoodIcon } from '../../shared/food-icon';
import { MoneyPipe } from '../../shared/money.pipe';
import { ProductCard } from '../../shared/product-card';

const normalize = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ProductCard, FoodIcon, MoneyPipe],
  template: `
    <section class="head wrap">
      <p class="eyebrow">La carta completa</p>
      <div class="head-row">
        <h1>Menú<span class="dot">.</span></h1>
        <label class="search">
          <span class="sr-only">Buscar en el menú</span>
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-4-4"/></svg>
          <input type="search" placeholder="Busca: empanada, combo, patacón…" maxlength="60"
            [value]="query()" (input)="query.set($any($event.target).value)">
        </label>
      </div>
    </section>

    <nav class="chips" aria-label="Categorías">
      <div class="wrap chips-row">
        @for (c of store.categories(); track c.id) {
          <button type="button" class="chip" [class.on]="active() === c.slug" (click)="goTo(c.slug)">
            <app-food-icon [name]="c.icon" [size]="22" /> {{ c.name }}
          </button>
        }
      </div>
    </nav>

    <div class="wrap body">
      @if (store.loading() && !store.menu()) {
        <div class="grid">
          @for (i of [1, 2, 3, 4, 5, 6, 7, 8]; track i) { <div class="skeleton" style="height: 300px"></div> }
        </div>
      } @else if (store.error()) {
        <div class="card state">
          <p>{{ store.error() }}</p>
          <button class="btn btn-sm" type="button" (click)="store.load(true)">Reintentar</button>
        </div>
      } @else {
        @for (c of visible(); track c.id) {
          <section class="cat" [id]="c.slug">
            <header class="cat-head">
              <app-food-icon [name]="c.icon" [size]="56" />
              <h2>{{ c.name }}</h2>
              <span class="mono count">{{ c.products.length }}</span>
            </header>
            <div class="grid">
              @for (p of c.products; track p.id) {
                <app-product-card [product]="p" [icon]="c.icon" />
              }
            </div>
          </section>
        } @empty {
          <div class="card state">
            <p class="script big">Nada con “{{ query() }}”.</p>
            <button class="btn btn-sm" type="button" (click)="query.set('')">Ver todo</button>
          </div>
        }
      }
    </div>

    @if (cart.count() > 0) {
      <button class="float btn btn-brand" type="button" (click)="cart.isOpen.set(true)">
        Ver pedido · {{ cart.count() }} · {{ cart.subtotal() | money }}
      </button>
    }
  `,
  styleUrl: './menu.scss',
})
export default class MenuPage implements AfterViewChecked {
  protected readonly store = inject(MenuStore);
  protected readonly cart = inject(CartService);
  private readonly host = inject(ElementRef<HTMLElement>);

  protected readonly query = signal('');
  protected readonly active = signal<string | null>(null);
  private observer?: IntersectionObserver;
  private observed = 0;
  /** Fragmento (#combos) llegado desde el índice del home: se aplica cuando el menú ya está pintado. */
  private pendingFragment: string | null = typeof location !== 'undefined' && location.hash ? decodeURIComponent(location.hash.slice(1)) : null;

  protected readonly visible = computed(() => {
    const q = normalize(this.query().trim());
    const cats = this.store.categories();
    if (!q) return cats;
    return cats
      .map((c) => ({
        ...c,
        products: c.products.filter((p) => normalize(`${p.name} ${p.description ?? ''} ${c.name}`).includes(q)),
      }))
      .filter((c) => c.products.length > 0);
  });

  constructor() {
    this.store.load();
    inject(DestroyRef).onDestroy(() => this.observer?.disconnect());
  }

  ngAfterViewChecked(): void {
    if (typeof IntersectionObserver === 'undefined') return; // pre-render
    const sections = this.host.nativeElement.querySelectorAll('section.cat') as NodeListOf<HTMLElement>;
    if (sections.length === this.observed) return;
    this.observed = sections.length;

    this.observer?.disconnect();
    this.observer = new IntersectionObserver(
      (entries) => {
        const top = entries.filter((e) => e.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)[0];
        if (top) this.active.set(top.target.id);
      },
      { rootMargin: '-140px 0px -55% 0px' },
    );
    sections.forEach((s) => this.observer!.observe(s));

    if (this.pendingFragment && sections.length > 0) {
      const slug = this.pendingFragment;
      this.pendingFragment = null;
      requestAnimationFrame(() => this.goTo(slug));
    }
  }

  protected goTo(slug: string): void {
    const el = document.getElementById(slug);
    if (!el) return;
    const y = el.getBoundingClientRect().top + window.scrollY - 140;
    window.scrollTo({ top: y, behavior: 'smooth' });
    this.active.set(slug);
  }
}
