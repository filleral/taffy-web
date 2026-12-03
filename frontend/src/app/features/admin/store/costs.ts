import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { MenuStore } from '../../../core/api/menu.store';
import { ProductCost, StoreApi, Supply } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';
import { QuickSupply } from './quick-supply';

interface Ingredient { supplyId: string; quantity: number }

/** Recetas, costos y precios recomendados (hojas Recetas y Productos). */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule, DecimalPipe, QuickSupply],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Recetas y costos</p>
        <h1>Cuánto te <em>cuesta</em></h1>
        <p class="sub">Escribe qué lleva UNA unidad de cada plato. Con eso se calcula el costo, el margen y el precio recomendado
          (margen objetivo: comidas {{ foodMargin() }}%, bebidas y mecato {{ otherMargin() }}%).</p>
      </div>
    </header>

    <div class="kpis">
      <div class="kpi pink"><span class="k">Para subir precio</span><span class="v">{{ count('Subir precio') }}</span></div>
      <div class="kpi"><span class="k">Sin receta</span><span class="v">{{ count('Sin receta') }}</span></div>
      <div class="kpi"><span class="k">Margen promedio</span><span class="v">{{ avgMargin() }}%</span><span class="s">platos con receta</span></div>
    </div>

    <div class="toolbar">
      <input class="search" type="search" placeholder="Buscar plato…" [ngModel]="term()" (ngModelChange)="term.set($event)" aria-label="Buscar plato">
      <div class="seg">
        <button type="button" [class.on]="!filter()" (click)="filter.set('')">Todos</button>
        <button type="button" [class.on]="filter() === 'Subir precio'" (click)="filter.set('Subir precio')">Subir precio</button>
        <button type="button" [class.on]="filter() === 'Sin receta'" (click)="filter.set('Sin receta')">Sin receta</button>
      </div>
    </div>

    <div class="table-wrap">
      <table class="compact">
        <thead><tr><th>Plato</th><th class="r">Precio</th><th class="r">Costo</th><th class="r">Margen</th><th class="r">Objetivo</th><th class="r">Recomendado</th><th>Acción</th><th></th></tr></thead>
        <tbody>
          @for (p of visible(); track p.productId) {
            <tr>
              <td><b>{{ p.name }}</b> <div class="hint">{{ p.category }}</div></td>
              <td class="r num">{{ p.price | money }}</td>
              <td class="r num">{{ p.cost ? (p.cost | money) : '—' }}</td>
              <td class="r num" [class.neg]="p.recipe.length && p.margin < p.targetMargin" [class.pos]="p.recipe.length && p.margin >= p.targetMargin">{{ p.recipe.length ? p.margin + '%' : '—' }}</td>
              <td class="r num">{{ p.targetMargin }}%</td>
              <td class="r num">{{ p.recommendedPrice ? (p.recommendedPrice | money) : '—' }}</td>
              <td><span class="state" [class.ok]="p.action === 'OK'" [class.danger]="p.action === 'Subir precio'" [class.info]="p.action === 'Sin receta'">{{ p.action }}</span></td>
              <td class="r" style="white-space:nowrap">
                @if (p.action === 'Subir precio') { <button class="btn btn-ghost btn-sm" type="button" (click)="apply(p)">Usar {{ p.recommendedPrice | money }}</button> }
                <button class="btn btn-ghost btn-sm" type="button" (click)="open(p)">Receta</button>
              </td>
            </tr>
          } @empty { <tr><td colspan="8" class="empty">Nada por aquí.</td></tr> }
        </tbody>
      </table>
    </div>

    @if (editing(); as p) {
      <div class="scrim" (click)="editing.set(null)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Receta">
        <form (ngSubmit)="save(p)">
          <h2>Receta: {{ p.name }}</h2>
          <p class="hint">Cantidades para <b>una</b> unidad, en la unidad de cada insumo.</p>
          @for (ing of ingredients(); track $index; let i = $index) {
            <div class="row3">
              <div class="field">
                <label [for]="'r-s' + i">Insumo</label>
                <select [id]="'r-s' + i" [name]="'s' + i" [ngModel]="ing.supplyId" (ngModelChange)="pick(i, $event)">
                  <option value="" disabled>Elige…</option>
                  <option value="__new">+ Crear insumo nuevo…</option>
                  @for (s of supplies(); track s.id) { <option [value]="s.id">{{ s.name }} ({{ s.unit }})</option> }
                </select>
              </div>
              <div class="field"><label [for]="'r-q' + i">Cantidad</label>
                <input [id]="'r-q' + i" type="number" min="0.001" step="any" [name]="'q' + i" [ngModel]="ing.quantity" (ngModelChange)="patch(i, { quantity: +$event })"></div>
              <div class="field"><label>Costo</label><span class="num">{{ lineCost(ing) | money }}</span></div>
              <button class="x" type="button" (click)="removeIng(i)" aria-label="Quitar">✕</button>
            </div>
            @if (creatingAt() === i) { <app-quick-supply (created)="created(i, $event)" (cancel)="creatingAt.set(null)" /> }
          }
          <button class="btn btn-ghost btn-sm" type="button" (click)="addIng()">+ Ingrediente</button>
          <dl class="lines">
            <div><dt>Costo de la receta</dt><dd>{{ draftCost() | money }}</dd></div>
            <div><dt>Precio actual</dt><dd>{{ p.price | money }}</dd></div>
            <div><dt>Margen</dt><dd>{{ p.price ? ((p.price - draftCost()) / p.price * 100 | number: '1.0-1') : 0 }}%</dd></div>
            <div class="total"><dt>Precio recomendado ({{ p.targetMargin }}%)</dt><dd>{{ recommended(p) | money }}</dd></div>
          </dl>
          <div class="acts"><span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="editing.set(null)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar receta</button>
          </div>
        </form>
      </aside>
    }
  `,
})
export default class CostsPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);
  private readonly menu = inject(MenuStore);

  protected readonly items = signal<ProductCost[]>([]);
  protected readonly supplies = signal<Supply[]>([]);
  protected readonly term = signal('');
  protected readonly filter = signal<'' | 'Subir precio' | 'Sin receta'>('');
  protected readonly editing = signal<ProductCost | null>(null);
  protected readonly ingredients = signal<Ingredient[]>([]);
  protected readonly busy = signal(false);
  protected readonly creatingAt = signal<number | null>(null);

  protected readonly visible = computed(() => {
    const t = this.term().trim().toLowerCase();
    return this.items().filter((p) => (!this.filter() || p.action === this.filter()) && (!t || p.name.toLowerCase().includes(t)));
  });
  protected readonly foodMargin = computed(() => this.items().find((p) => p.isFood)?.targetMargin ?? 55);
  protected readonly otherMargin = computed(() => this.items().find((p) => !p.isFood)?.targetMargin ?? 35);
  protected readonly avgMargin = computed(() => {
    const withRecipe = this.items().filter((p) => p.recipe.length);
    return withRecipe.length ? Math.round(withRecipe.reduce((s, p) => s + p.margin, 0) / withRecipe.length) : 0;
  });
  protected readonly draftCost = computed(() => Math.round(this.ingredients().reduce((s, i) => s + this.lineCost(i), 0)));

  constructor() {
    this.load();
    this.api.supplies().subscribe({ next: (s) => this.supplies.set([...s].sort((a, b) => a.name.localeCompare(b.name))) });
  }

  protected count(action: string): number {
    return this.items().filter((p) => p.action === action).length;
  }

  protected lineCost(i: Ingredient): number {
    const s = this.supplies().find((x) => x.id === i.supplyId);
    return s ? (i.quantity || 0) * s.unitCost : 0;
  }

  protected recommended(p: ProductCost): number {
    const cost = this.draftCost();
    return cost > 0 ? Math.ceil(cost / (1 - p.targetMargin / 100) / 100) * 100 : 0;
  }

  protected open(p: ProductCost): void {
    this.ingredients.set(p.recipe.length ? p.recipe.map((r) => ({ supplyId: r.supplyId, quantity: r.quantity })) : [{ supplyId: '', quantity: 1 }]);
    this.editing.set(p);
  }

  protected addIng(): void {
    this.ingredients.update((l) => [...l, { supplyId: '', quantity: 1 }]);
  }

  protected pick(i: number, supplyId: string): void {
    if (supplyId === '__new') {
      this.patch(i, { supplyId: '' });
      this.creatingAt.set(i);
    } else {
      this.patch(i, { supplyId });
    }
  }

  protected created(i: number, id: string): void {
    this.creatingAt.set(null);
    this.api.supplies().subscribe((list) => {
      this.supplies.set([...list].sort((a, b) => a.name.localeCompare(b.name)));
      this.patch(i, { supplyId: id });
    });
  }

  protected removeIng(i: number): void {
    this.ingredients.update((l) => l.filter((_, j) => j !== i));
  }

  protected patch(i: number, change: Partial<Ingredient>): void {
    this.ingredients.update((l) => l.map((x, j) => (j === i ? { ...x, ...change } : x)));
  }

  protected save(p: ProductCost): void {
    const items = this.ingredients().filter((i) => i.supplyId && i.quantity > 0);
    if (new Set(items.map((i) => i.supplyId)).size !== items.length) {
      this.toast.error('Hay un insumo repetido: súmalo en una sola fila.');
      return;
    }
    this.busy.set(true);
    this.api.setRecipe(p.productId, items).subscribe({
      next: () => { this.toast.ok('Receta guardada.'); this.busy.set(false); this.editing.set(null); this.load(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  protected apply(p: ProductCost): void {
    if (!confirm(`¿Cambiar el precio de ${p.name} de ${p.price} a ${p.recommendedPrice}? Se ve de inmediato en el menú.`)) return;
    this.api.applyRecommendedPrice(p.productId).subscribe({
      next: () => { this.toast.ok('Precio actualizado.'); this.load(); this.menu.load(true); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  private load(): void {
    this.api.costs().subscribe({ next: (c) => this.items.set(c), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }
}
