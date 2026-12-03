import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { MenuStore } from '../../../core/api/menu.store';
import { Category, Product, UpsertProduct } from '../../../core/api/models';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, ReactiveFormsModule],
  template: `
    <div class="top">
      <div>
        <p class="eyebrow">{{ products().length }} productos · {{ unavailable() }} agotados</p>
        <h1>Productos <em class="script">y precios</em></h1>
      </div>
      <button class="btn btn-brand" type="button" (click)="openNew()">+ Nuevo producto</button>
    </div>

    <div class="toolbar">
      <input class="search" type="search" placeholder="Buscar producto…" maxlength="60"
        [value]="term()" (input)="term.set($any($event.target).value)">
      <select class="search sel" [value]="catFilter()" (change)="catFilter.set($any($event.target).value)" aria-label="Filtrar por categoría">
        <option value="">Todas las categorías</option>
        @for (c of categories(); track c.id) { <option [value]="c.id">{{ c.name }}</option> }
      </select>
    </div>

    <div class="table-wrap table-cards">
      <table>
        <thead>
          <tr><th>Producto</th><th>Categoría</th><th>Precio</th><th>Destacado</th><th>Disponible</th><th></th></tr>
        </thead>
        <tbody>
          @for (p of filtered(); track p.id) {
            <tr [class.off]="!p.isAvailable">
              <td class="main">
                <b>{{ p.name }}</b>
                @if (p.badge) { <span class="tag mini">{{ p.badge }}</span> }
                @if (p.description) { <div class="desc">{{ p.description }}</div> }
              </td>
              <td data-label="Categoría">{{ p.categoryName }}</td>
              <td class="num" data-label="Precio">{{ p.price | money }}</td>
              <td data-label="Destacado">{{ p.isFeatured ? '★' : '—' }}</td>
              <td data-label="Disponible">
                <button type="button" class="switch" [class.on]="p.isAvailable" (click)="toggle(p)"
                  [attr.aria-label]="(p.isAvailable ? 'Marcar agotado: ' : 'Marcar disponible: ') + p.name"
                  [attr.aria-pressed]="p.isAvailable"></button>
              </td>
              <td data-label=""><button class="btn btn-ghost btn-sm" type="button" (click)="edit(p)">Editar</button></td>
            </tr>
          }
        </tbody>
      </table>
    </div>

    @if (editing() !== undefined) {
      <div class="scrim" (click)="close()" aria-hidden="true"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="pf-title">
        <form [formGroup]="form" (ngSubmit)="save()" novalidate>
          <h2 id="pf-title">{{ editing() ? 'Editar producto' : 'Nuevo producto' }}</h2>
          <div class="field">
            <label for="pf-name">Nombre</label>
            <input id="pf-name" formControlName="name" maxlength="120">
          </div>
          <div class="field">
            <label for="pf-cat">Categoría</label>
            <select id="pf-cat" formControlName="categoryId">
              @for (c of categories(); track c.id) { <option [value]="c.id">{{ c.name }}</option> }
            </select>
          </div>
          <div class="row2">
            <div class="field">
              <label for="pf-price">Precio (COP)</label>
              <input id="pf-price" type="number" min="1" step="100" formControlName="price">
            </div>
            <div class="field">
              <label for="pf-order">Orden</label>
              <input id="pf-order" type="number" min="0" formControlName="sortOrder">
            </div>
          </div>
          <div class="field">
            <label for="pf-desc">Descripción</label>
            <textarea id="pf-desc" rows="3" formControlName="description" maxlength="500"></textarea>
          </div>
          <div class="field">
            <label for="pf-img">URL de imagen (https, opcional)</label>
            <input id="pf-img" type="url" formControlName="imageUrl" maxlength="500" placeholder="https://…">
          </div>
          <div class="row2">
            <div class="field">
              <label for="pf-badge">Etiqueta</label>
              <input id="pf-badge" formControlName="badge" maxlength="30" placeholder="Ej: Nuevo">
            </div>
            <label class="check">
              <input type="checkbox" formControlName="isFeatured"> Destacar en inicio
            </label>
          </div>
          <div class="acts">
            <button class="btn btn-ghost" type="button" (click)="close()">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="saving() || form.invalid">{{ saving() ? 'Guardando…' : 'Guardar' }}</button>
          </div>
        </form>
      </aside>
    }
  `,
  styleUrls: ['../admin.scss'],
  styles: `
    .sel { flex: 0 1 260px; min-width: 200px; }
    .desc { font-size: .8rem; color: var(--cocoa-soft); max-width: 420px; }
    .mini { font-size: .6rem; padding: .1rem .45rem; margin-left: .4rem; }
    .scrim { position: fixed; inset: 0; background: rgba(58,30,18,.45); z-index: 60; }
    .drawer { position: fixed; z-index: 61; top: 0; right: 0; height: 100dvh; width: min(480px, 100%); background: var(--cream); border-left: 2px solid var(--cocoa); overflow-y: auto; animation: slide .3s var(--ease); }
    form { padding: 2rem; display: grid; gap: 1rem; }
    h2 { font-size: 2rem; margin-bottom: .5rem; }
    .row2 { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; align-items: end; }
    @media (max-width: 520px) { form { padding: 1.3rem; } .row2 { grid-template-columns: 1fr; } .sel { flex: 1 1 100%; } }
    .check { display: flex; gap: .5rem; align-items: center; font-weight: 600; padding-bottom: .9rem; }
    .check input { width: 20px; height: 20px; accent-color: var(--brand); }
    .acts { display: flex; justify-content: flex-end; gap: .6rem; margin-top: 1rem; }
    @keyframes slide { from { transform: translateX(100%); } }
  `,
})
export default class ProductsAdmin {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly menu = inject(MenuStore);

  protected readonly products = signal<Product[]>([]);
  protected readonly categories = signal<Category[]>([]);
  protected readonly term = signal('');
  protected readonly catFilter = signal('');
  /** undefined = cerrado, null = nuevo, Product = edición. */
  protected readonly editing = signal<Product | null | undefined>(undefined);
  protected readonly saving = signal(false);

  protected readonly unavailable = computed(() => this.products().filter((p) => !p.isAvailable).length);
  protected readonly filtered = computed(() => {
    const t = this.term().trim().toLowerCase();
    const c = this.catFilter();
    return this.products().filter((p) => (!c || p.categoryId === c) && (!t || p.name.toLowerCase().includes(t)));
  });

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    categoryId: ['', Validators.required],
    price: [0, [Validators.required, Validators.min(1), Validators.max(10_000_000)]],
    sortOrder: [0, [Validators.min(0)]],
    description: ['', Validators.maxLength(500)],
    imageUrl: ['', [Validators.maxLength(500), Validators.pattern(/^(https:\/\/.+)?$/)]],
    badge: ['', Validators.maxLength(30)],
    isFeatured: [false],
  });

  constructor() {
    this.reload();
    this.api.categories().subscribe((c) => this.categories.set(c));
  }

  protected openNew(): void {
    this.form.reset({ categoryId: this.categories()[0]?.id ?? '', price: 1000 });
    this.editing.set(null);
  }

  protected edit(p: Product): void {
    this.form.reset({
      name: p.name, categoryId: p.categoryId, price: p.price, sortOrder: p.sortOrder,
      description: p.description ?? '', imageUrl: p.imageUrl ?? '', badge: p.badge ?? '', isFeatured: p.isFeatured,
    });
    this.editing.set(p);
  }

  protected close(): void {
    this.editing.set(undefined);
  }

  protected save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body: UpsertProduct = {
      ...v,
      description: v.description.trim() || null,
      imageUrl: v.imageUrl.trim() || null,
      badge: v.badge.trim() || null,
    };
    const current = this.editing();
    const req = current ? this.api.updateProduct(current.id, body) : this.api.createProduct(body);

    this.saving.set(true);
    req.subscribe({
      next: () => {
        this.toast.ok(current ? 'Producto actualizado.' : 'Producto creado.');
        this.saving.set(false);
        this.close();
        this.reload();
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.saving.set(false);
      },
    });
  }

  protected toggle(p: Product): void {
    const next = !p.isAvailable;
    this.products.update((list) => list.map((x) => (x.id === p.id ? { ...x, isAvailable: next } : x)));
    this.api.setAvailability(p.id, next).subscribe({
      next: () => {
        this.toast.info(`${p.name}: ${next ? 'disponible' : 'agotado'}`);
        this.menu.load(true);
      },
      error: (e: unknown) => {
        this.products.update((list) => list.map((x) => (x.id === p.id ? { ...x, isAvailable: !next } : x)));
        this.toast.error(problemMessage(e));
      },
    });
  }

  private reload(): void {
    this.api.adminProducts().subscribe((list) => this.products.set(list));
  }
}
