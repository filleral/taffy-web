import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { problemMessage } from '../../../core/api/api.service';
import { StockMovement, StoreApi, Supply, UpsertSupply } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

type Adjust = { supply: Supply; kind: 'Conteo' | 'Merma' };

/** Insumos e inventario (hoja Insumos): stock que baja solo con cada venta según la receta. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule, DecimalPipe, RouterLink],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Insumos e inventario</p>
        <h1>Lo que <em>tienes</em></h1>
        <p class="sub">El stock se descuenta solo con cada venta (según las <a routerLink="/admin/tienda/costos">recetas</a>), sube con las compras y se corrige con el conteo.</p>
      </div>
      <button class="btn btn-brand" type="button" (click)="openNew()">+ Nuevo insumo</button>
    </header>

    <div class="kpis">
      <div class="kpi pink"><span class="k">Comprar ya</span><span class="v">{{ low() }}</span><a class="s" routerLink="/admin/tienda/por-comprar">ir a la lista →</a></div>
      <div class="kpi"><span class="k">Insumos</span><span class="v">{{ items().length }}</span></div>
      <div class="kpi"><span class="k">Valor del inventario</span><span class="v">{{ stockValue() | money }}</span><span class="s">a costo de compra</span></div>
    </div>

    <div class="toolbar">
      <div class="seg">
        <button type="button" [class.on]="tab() === 'list'" (click)="tab.set('list')">Inventario</button>
        <button type="button" [class.on]="tab() === 'moves'" (click)="tab.set('moves'); loadMoves()">Conteos y mermas</button>
      </div>
      @if (tab() === 'list') {
        <input class="search" type="search" placeholder="Buscar insumo…" [ngModel]="term()" (ngModelChange)="term.set($event)" aria-label="Buscar insumo">
      }
    </div>

    @if (tab() === 'list') {
      <div class="table-wrap">
        <table class="compact">
          <thead>
            <tr><th>Insumo</th><th>Estado</th><th class="r">Stock hoy</th><th class="r">Mínimo</th><th class="r">Uso diario</th><th class="r">Alcanza</th>
              <th class="r">Paquete</th><th class="r">Costo unidad</th><th></th></tr>
          </thead>
          <tbody>
            @for (s of filtered(); track s.id) {
              <tr>
                <td><b>{{ s.name }}</b> <small class="hint">({{ s.unit }})</small>
                  @if (s.usedInProducts) { <div class="hint">en {{ s.usedInProducts }} receta(s)</div> }</td>
                <td><span class="state" [class.danger]="s.state === 'Comprar ya'" [class.ok]="s.state === 'OK'" [class.info]="s.state === 'Sin contar'">{{ s.state }}</span></td>
                <td class="r num" [class.neg]="s.stock < 0">{{ s.stock | number: '1.0-1' }}</td>
                <td class="r num">{{ s.minStock | number: '1.0-1' }}</td>
                <td class="r num">{{ s.dailyUse ? (s.dailyUse | number: '1.0-1') : '—' }}</td>
                <td class="r num">{{ s.daysLeft === null ? '—' : (s.daysLeft | number: '1.0-1') + ' d' }}</td>
                <td class="r num">{{ s.packPrice | money }} <small class="hint">x{{ s.packSize | number: '1.0-0' }}</small></td>
                <td class="r num">{{ s.unitCost | money }}</td>
                <td class="r acts-cell">
                  <button class="btn btn-ghost btn-sm" type="button" (click)="startAdjust(s, 'Conteo')">Contar</button>
                  <button class="btn btn-ghost btn-sm" type="button" (click)="startAdjust(s, 'Merma')">Merma</button>
                  <button class="btn btn-ghost btn-sm" type="button" (click)="edit(s)">Editar</button>
                </td>
              </tr>
            } @empty { <tr><td colspan="9" class="empty">No hay insumos. Crea uno o importa tu Excel.</td></tr> }
          </tbody>
        </table>
      </div>
    } @else {
      <div class="table-wrap">
        <table class="compact">
          <thead><tr><th>Fecha</th><th>Insumo</th><th>Tipo</th><th class="r">Cantidad</th><th class="r">Valor</th><th>Nota</th></tr></thead>
          <tbody>
            @for (m of moves(); track m.id) {
              <tr>
                <td class="num">{{ m.at.slice(0, 10) }}</td><td>{{ m.supply }}</td>
                <td><span class="state" [class.danger]="m.kind === 'Merma'" [class.info]="m.kind === 'Conteo'">{{ m.kind === 'Conteo' ? 'Conteo (ajuste)' : 'Merma' }}</span></td>
                <td class="r num">{{ m.kind === 'Conteo' && m.quantity > 0 ? '+' : '' }}{{ m.quantity | number: '1.0-1' }} {{ m.unit }}</td>
                <td class="r num">{{ m.value | money }}</td><td>{{ m.note }}</td>
              </tr>
            } @empty { <tr><td colspan="6" class="empty">Sin conteos ni mermas en los últimos 60 días.</td></tr> }
          </tbody>
        </table>
      </div>
    }

    @if (editing() !== undefined) {
      <div class="scrim" (click)="editing.set(undefined)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Insumo">
        <form (ngSubmit)="save()">
          <h2>{{ editing() ? 'Editar insumo' : 'Nuevo insumo' }}</h2>
          <div class="field"><label for="s-name">Nombre</label><input id="s-name" name="name" [(ngModel)]="draft.name" maxlength="120" required placeholder="Carne molida"></div>
          <div class="row2">
            <div class="field"><label for="s-unit">Unidad de la receta</label><input id="s-unit" name="unit" [(ngModel)]="draft.unit" maxlength="20" list="units" placeholder="g, ml, und…"></div>
            <div class="field"><label for="s-min">Stock mínimo</label><input id="s-min" type="number" min="0" step="any" name="min" [(ngModel)]="draft.minStock"></div>
          </div>
          <datalist id="units"><option value="g"></option><option value="ml"></option><option value="und"></option><option value="disco"></option><option value="porción"></option><option value="paquete"></option></datalist>
          <div class="row2">
            <div class="field"><label for="s-price">Precio del paquete</label><input id="s-price" type="number" min="0" step="50" name="price" [(ngModel)]="draft.packPrice"></div>
            <div class="field"><label for="s-size">¿Cuánto trae? ({{ draft.unit || 'unidades' }})</label><input id="s-size" type="number" min="0.001" step="any" name="size" [(ngModel)]="draft.packSize"></div>
          </div>
          <p class="hint">Costo por {{ draft.unit || 'unidad' }}: <b>{{ (draft.packSize > 0 ? draft.packPrice / draft.packSize : 0) | money }}</b> {{ draft.packSize > 0 && draft.packPrice / draft.packSize < 10 ? '(' + (draft.packPrice / draft.packSize | number: '1.1-2') + ')' : '' }}</p>
          @if (!editing()) {
            <div class="field"><label for="s-stock">Stock actual (opcional)</label><input id="s-stock" type="number" step="any" name="stock" [(ngModel)]="draft.stock"></div>
          }
          <div class="acts">
            @if (editing(); as s) { <button class="danger-link" type="button" (click)="remove(s)">Eliminar</button> }
            <span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="editing.set(undefined)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar</button>
          </div>
        </form>
      </aside>
    }

    @if (adjusting(); as a) {
      <div class="scrim" (click)="adjusting.set(null)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" [attr.aria-label]="a.kind">
        <form (ngSubmit)="saveAdjust(a)">
          <h2>{{ a.kind === 'Conteo' ? 'Contar' : 'Registrar merma' }}: {{ a.supply.name }}</h2>
          <p class="hint">{{ a.kind === 'Conteo'
            ? 'Escribe cuánto hay de verdad. El sistema dice ' + (a.supply.stock | number: '1.0-1') + ' ' + a.supply.unit + '; la diferencia queda registrada.'
            : 'Lo que se dañó, se quemó o se botó. Se descuenta del stock (no mueve plata).' }}</p>
          <div class="field"><label for="a-q">{{ a.kind === 'Conteo' ? 'Hay' : 'Cantidad perdida' }} ({{ a.supply.unit }})</label>
            <input id="a-q" type="number" min="0" step="any" name="q" [(ngModel)]="adjustQty" required></div>
          <div class="field"><label for="a-n">Nota</label><input id="a-n" name="n" [(ngModel)]="adjustNote" maxlength="200"></div>
          <div class="acts"><span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="adjusting.set(null)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">Guardar</button>
          </div>
        </form>
      </aside>
    }
  `,
  styles: `.acts-cell { white-space: nowrap; } .acts-cell .btn { margin-left: .2rem; }`,
})
export default class SuppliesPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly tab = signal<'list' | 'moves'>('list');
  protected readonly items = signal<Supply[]>([]);
  protected readonly moves = signal<StockMovement[]>([]);
  protected readonly term = signal('');
  protected readonly editing = signal<Supply | null | undefined>(undefined);
  protected readonly adjusting = signal<Adjust | null>(null);
  protected readonly busy = signal(false);
  protected draft: UpsertSupply = { name: '', unit: 'und', packPrice: 0, packSize: 1, minStock: 0, stock: null };
  protected adjustQty: number | null = null;
  protected adjustNote = '';

  protected readonly filtered = computed(() => {
    const t = this.term().trim().toLowerCase();
    return this.items().filter((s) => !t || s.name.toLowerCase().includes(t));
  });
  protected readonly low = computed(() => this.items().filter((s) => s.state === 'Comprar ya').length);
  protected readonly stockValue = computed(() => this.items().reduce((sum, s) => sum + Math.max(0, s.stock) * s.unitCost, 0));

  constructor() {
    this.load();
  }

  protected load(): void {
    this.api.supplies().subscribe({ next: (s) => this.items.set(s), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  protected loadMoves(): void {
    this.api.movements(60).subscribe({ next: (m) => this.moves.set(m) });
  }

  protected openNew(): void {
    this.draft = { name: '', unit: 'und', packPrice: 0, packSize: 1, minStock: 0, stock: null };
    this.editing.set(null);
  }

  protected edit(s: Supply): void {
    this.draft = { name: s.name, unit: s.unit, packPrice: s.packPrice, packSize: s.packSize, minStock: s.minStock };
    this.editing.set(s);
  }

  protected save(): void {
    const d = { ...this.draft, name: this.draft.name.trim(), unit: this.draft.unit.trim() || 'und', packPrice: +this.draft.packPrice || 0, packSize: +this.draft.packSize || 1, minStock: +this.draft.minStock || 0 };
    if (!d.name) return;
    const current = this.editing();
    this.busy.set(true);
    const req: Observable<unknown> = current ? this.api.updateSupply(current.id, d) : this.api.createSupply({ ...d, stock: d.stock === null || d.stock === undefined || `${d.stock}` === '' ? null : +d.stock });
    req.subscribe({
      next: () => { this.toast.ok('Insumo guardado.'); this.busy.set(false); this.editing.set(undefined); this.load(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }

  protected remove(s: Supply): void {
    if (!confirm(`¿Eliminar «${s.name}»?`)) return;
    this.api.deleteSupply(s.id).subscribe({
      next: () => { this.toast.ok('Insumo eliminado.'); this.editing.set(undefined); this.load(); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected startAdjust(supply: Supply, kind: 'Conteo' | 'Merma'): void {
    this.adjustQty = kind === 'Conteo' ? Math.max(0, supply.stock) : null;
    this.adjustNote = '';
    this.adjusting.set({ supply, kind });
  }

  protected saveAdjust(a: Adjust): void {
    const q = Number(this.adjustQty);
    if (!Number.isFinite(q) || q < 0 || (a.kind === 'Merma' && q === 0)) {
      this.toast.error('Escribe una cantidad válida.');
      return;
    }
    this.busy.set(true);
    this.api.adjustSupply(a.supply.id, a.kind, q, this.adjustNote.trim() || null).subscribe({
      next: () => { this.toast.ok(a.kind === 'Conteo' ? 'Conteo guardado.' : 'Merma registrada.'); this.busy.set(false); this.adjusting.set(null); this.load(); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.busy.set(false); },
    });
  }
}
