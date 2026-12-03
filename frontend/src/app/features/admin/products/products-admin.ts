import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { MenuStore } from '../../../core/api/menu.store';
import { CATEGORY_ICONS, Category, Product, UpsertProduct } from '../../../core/api/models';
import { ToastService } from '../../../core/ui/toast.service';
import { FoodIcon } from '../../../shared/food-icon';
import { MoneyPipe } from '../../../shared/money.pipe';
import { PhotoManager } from './photo-manager';

type Tab = 'platos' | 'categorias';

/** Administración completa del menú: platos, precios, inventario y categorías. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, ReactiveFormsModule, FoodIcon, PhotoManager],
  templateUrl: './products-admin.html',
  styleUrls: ['../admin.scss', './products-admin.scss'],
})
export default class ProductsAdmin {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly menu = inject(MenuStore);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly icons = CATEGORY_ICONS;
  protected readonly tab = signal<Tab>('platos');

  // ---------- Platos ----------
  protected readonly products = signal<Product[]>([]);
  protected readonly categories = signal<Category[]>([]);
  protected readonly term = signal('');
  protected readonly catFilter = signal('');
  protected readonly stockFilter = signal<'' | 'low' | 'out'>('');
  /** undefined = cerrado, null = nuevo, Product = edición. */
  protected readonly editing = signal<Product | null | undefined>(undefined);
  protected readonly saving = signal(false);
  protected readonly savingRow = signal<string | null>(null);

  protected readonly unavailable = computed(() => this.products().filter((p) => !p.isAvailable).length);
  protected readonly lowStock = computed(() => this.products().filter((p) => p.stock !== null && p.stock <= 5).length);
  protected readonly filtered = computed(() => {
    const t = this.term().trim().toLowerCase();
    const c = this.catFilter();
    const s = this.stockFilter();
    return this.products().filter(
      (p) =>
        (!c || p.categoryId === c) &&
        (!t || p.name.toLowerCase().includes(t)) &&
        (s !== 'low' || (p.stock !== null && p.stock <= 5)) &&
        (s !== 'out' || !p.isAvailable),
    );
  });

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    categoryId: ['', Validators.required],
    price: [0, [Validators.required, Validators.min(1), Validators.max(10_000_000)]],
    sortOrder: [0, [Validators.min(0)]],
    description: ['', Validators.maxLength(500)],
    imageUrl: ['', [Validators.maxLength(500), Validators.pattern(/^(https:\/\/.+)?$/)]],
    badge: ['', Validators.maxLength(30)],
    isFeatured: [false],
    trackStock: [false],
    stock: [0, [Validators.min(0), Validators.max(100_000)]],
  });

  // ---------- Ajuste masivo ----------
  protected readonly adjustOpen = signal(false);
  protected readonly adjustForm = this.fb.group({
    categoryId: [''],
    percent: [10, [Validators.required, Validators.min(-50), Validators.max(100)]],
    roundTo: [100],
  });

  // ---------- Categorías ----------
  protected readonly catEditing = signal<Category | null | undefined>(undefined);
  protected readonly catForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(80)]],
    icon: ['combo', Validators.required],
    sortOrder: [10, [Validators.min(0), Validators.max(1000)]],
  });

  constructor() {
    this.reload();
  }

  // ===== Platos =====

  protected openNew(): void {
    this.form.reset({ categoryId: this.catFilter() || this.categories()[0]?.id || '', price: 1000, trackStock: false, stock: 0 });
    this.editing.set(null);
  }

  protected edit(p: Product): void {
    this.form.reset({
      name: p.name, categoryId: p.categoryId, price: p.price, sortOrder: p.sortOrder,
      description: p.description ?? '', imageUrl: p.imageUrl ?? '', badge: p.badge ?? '', isFeatured: p.isFeatured,
      trackStock: p.stock !== null, stock: p.stock ?? 0,
    });
    this.editing.set(p);
  }

  protected close(): void {
    this.editing.set(undefined);
  }

  /** Las fotos se guardan al instante (no esperan al botón Guardar). */
  protected photosChanged(p: Product, images: string[]): void {
    const updated = { ...p, images };
    this.editing.set(updated);
    this.products.update((list) => list.map((x) => (x.id === p.id ? updated : x)));
    this.menu.load(true);
  }

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const body: UpsertProduct = {
      categoryId: v.categoryId,
      name: v.name.trim(),
      description: v.description.trim() || null,
      price: Number(v.price),
      imageUrl: v.imageUrl.trim() || null,
      isFeatured: v.isFeatured,
      badge: v.badge.trim() || null,
      sortOrder: Number(v.sortOrder),
      stock: v.trackStock ? Number(v.stock) : null,
    };
    const current = this.editing();
    this.saving.set(true);
    (current ? this.api.updateProduct(current.id, body) : this.api.createProduct(body)).subscribe({
      next: () => {
        this.toast.ok(current ? 'Plato actualizado.' : 'Plato creado. Ya aparece en el menú.');
        this.saving.set(false);
        this.close();
        this.reload();
        this.menu.load(true);
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.saving.set(false);
      },
    });
  }

  /** Precio editado directamente en la tabla. */
  protected savePrice(p: Product, raw: string): void {
    const price = Number(raw);
    if (!raw || price === p.price) return;
    if (!Number.isFinite(price) || price <= 0) {
      this.toast.error('Precio inválido.');
      this.refreshRows();
      return;
    }
    this.quick(p, { price }, `${p.name}: nuevo precio guardado.`);
  }

  /** Inventario editado en la tabla. Vacío = sin límite. */
  protected saveStock(p: Product, raw: string): void {
    const value = raw.trim();
    const stock = value === '' ? null : Number(value);
    if (stock === p.stock) return;
    if (stock !== null && (!Number.isInteger(stock) || stock < 0)) {
      this.toast.error('Cantidad inválida.');
      this.refreshRows();
      return;
    }
    this.quick(p, { setStock: true, stock }, stock === null ? `${p.name}: sin límite.` : `${p.name}: quedan ${stock}.`);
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

  protected remove(p: Product): void {
    if (!confirm(`¿Eliminar "${p.name}" del menú?\n\nLos pedidos anteriores conservan su historial.`)) return;
    this.api.deleteProduct(p.id).subscribe({
      next: () => {
        this.products.update((list) => list.filter((x) => x.id !== p.id));
        this.toast.ok(`"${p.name}" eliminado.`);
        this.menu.load(true);
        this.loadCategories();
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected applyAdjust(): void {
    if (this.adjustForm.invalid) return;
    const v = this.adjustForm.getRawValue();
    const percent = Number(v.percent);
    const scope = v.categoryId ? this.categories().find((c) => c.id === v.categoryId)?.name : 'todo el menú';
    if (!confirm(`¿${percent > 0 ? 'Subir' : 'Bajar'} ${Math.abs(percent)} % los precios de ${scope}?`)) return;
    this.api.adjustPrices(v.categoryId || null, percent, Number(v.roundTo)).subscribe({
      next: ({ updated }) => {
        this.toast.ok(`${updated} precios actualizados.`);
        this.adjustOpen.set(false);
        this.reload();
        this.menu.load(true);
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  /** Vista previa del ajuste sobre un precio de ejemplo (misma fórmula que el servidor). */
  protected preview(price: number): number {
    const v = this.adjustForm.getRawValue();
    const round = Number(v.roundTo) || 1;
    return Math.max(round, Math.round((price * (1 + Number(v.percent) / 100)) / round) * round);
  }

  // ===== Categorías =====

  protected newCategory(): void {
    const next = Math.max(0, ...this.categories().map((c) => c.sortOrder)) + 1;
    this.catForm.reset({ name: '', icon: 'combo', sortOrder: next });
    this.catEditing.set(null);
  }

  protected editCategory(c: Category): void {
    this.catForm.reset({ name: c.name, icon: c.icon, sortOrder: c.sortOrder });
    this.catEditing.set(c);
  }

  protected saveCategory(): void {
    if (this.catForm.invalid) return;
    const v = this.catForm.getRawValue();
    const body = { name: v.name.trim(), icon: v.icon, sortOrder: Number(v.sortOrder) };
    const current = this.catEditing();
    (current ? this.api.updateCategory(current.id, body) : this.api.createCategory(body)).subscribe({
      next: () => {
        this.toast.ok(current ? 'Categoría actualizada.' : 'Categoría creada.');
        this.catEditing.set(undefined);
        this.loadCategories();
        this.menu.load(true);
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected removeCategory(c: Category): void {
    if (c.productCount > 0) {
      this.toast.error(`"${c.name}" tiene ${c.productCount} platos. Muévelos o elimínalos primero.`);
      return;
    }
    if (!confirm(`¿Eliminar la categoría "${c.name}"?`)) return;
    this.api.deleteCategory(c.id).subscribe({
      next: () => {
        this.toast.ok('Categoría eliminada.');
        this.loadCategories();
        this.menu.load(true);
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  /** Sube o baja la categoría intercambiando su orden con la vecina. */
  protected moveCategory(c: Category, delta: -1 | 1): void {
    const list = this.categories();
    const i = list.findIndex((x) => x.id === c.id);
    const other = list[i + delta];
    if (!other) return;
    const a = { name: c.name, icon: c.icon, sortOrder: other.sortOrder };
    const b = { name: other.name, icon: other.icon, sortOrder: c.sortOrder === other.sortOrder ? c.sortOrder + delta : c.sortOrder };
    this.api.updateCategory(c.id, a).subscribe({
      next: () =>
        this.api.updateCategory(other.id, b).subscribe({
          next: () => {
            this.loadCategories();
            this.menu.load(true);
          },
          error: (e: unknown) => this.toast.error(problemMessage(e)),
        }),
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  // ===== Utilidades =====

  private quick(p: Product, change: { price?: number; setStock?: boolean; stock?: number | null }, ok: string): void {
    this.savingRow.set(p.id);
    this.api.quickEditProduct(p.id, change).subscribe({
      next: (updated) => {
        this.products.update((list) => list.map((x) => (x.id === p.id ? { ...updated, categoryName: x.categoryName } : x)));
        this.savingRow.set(null);
        this.toast.ok(ok);
        this.menu.load(true);
      },
      error: (e: unknown) => {
        this.savingRow.set(null);
        this.toast.error(problemMessage(e));
        this.reload();
      },
    });
  }

  private reload(): void {
    this.api.adminProducts().subscribe((list) => this.products.set(list));
    this.loadCategories();
  }

  /** Re-pinta las filas para descartar un valor inválido escrito en un input. */
  private refreshRows(): void {
    this.products.update((l) => l.map((p) => ({ ...p })));
  }

  private loadCategories(): void {
    this.api.adminCategories().subscribe((c) => this.categories.set(c));
  }
}
