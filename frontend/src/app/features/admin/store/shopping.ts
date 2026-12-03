import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { problemMessage } from '../../../core/api/api.service';
import { ShoppingItem, ShoppingList, ShoppingSuggestion, StoreApi } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';

/** Lista de compras (hoja Por comprar) con sugerencias automáticas de lo que se está acabando. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule, DecimalPipe, RouterLink],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Lista de compras</p>
        <h1>Por <em>comprar</em></h1>
        <p class="sub">Márcalo cuando lo compres. Luego registra la factura en <a routerLink="/admin/tienda/compras">Compras</a> para que sume al inventario.</p>
      </div>
      @if (hasBought()) { <button class="btn btn-ghost" type="button" (click)="clearBought()">Quitar lo comprado</button> }
    </header>

    @if (data(); as d) {
      @if (d.suggestions.length) {
        <section class="box sugg">
          <h2>Se está acabando <small>según el inventario</small></h2>
          <div class="chips">
            @for (s of d.suggestions; track s.supplyId) {
              <button type="button" class="sug" (click)="addSuggestion(s)">
                <b>+ {{ s.name }}</b> <small>hay {{ s.stock | number: '1.0-1' }} {{ s.unit }}, mínimo {{ s.minStock | number: '1.0-1' }}</small>
              </button>
            }
          </div>
        </section>
      }

      <section class="box">
        <h2>Lista <small>estimado {{ d.estimatedTotal | money }}</small></h2>
        <ul class="list">
          @for (i of d.items; track i.id) {
            <li [class.done]="i.bought">
              <input type="checkbox" [checked]="i.bought" (change)="toggle(i, $any($event.target).checked)" [attr.aria-label]="'Comprado ' + i.name">
              <div class="txt" (click)="edit(i)" title="Tocar para editar" style="cursor:pointer">
                <b>{{ i.name }}</b> @if (i.quantity) { <span class="chip">{{ i.quantity }}</span> }
                <div class="hint">{{ i.purpose }} @if (i.note) { · {{ i.note }} }</div>
              </div>
              <span class="num">{{ i.estimatedPrice | money }}</span>
              @if (i.bought) {
                <input class="cell real" type="number" min="0" step="50" placeholder="Precio real" [value]="i.realPrice ?? ''" (change)="setReal(i, $any($event.target).value)" aria-label="Precio real">
              }
              <button class="x" type="button" (click)="remove(i)" aria-label="Borrar">✕</button>
            </li>
          } @empty { <li class="hint">La lista está vacía.</li> }
        </ul>

        <form class="add" (ngSubmit)="add()">
          <input class="cell" name="name" [(ngModel)]="name" placeholder="Producto" maxlength="120" aria-label="Producto">
          <input class="cell" name="qty" [(ngModel)]="qty" placeholder="Cantidad (ej. 2 paquetes)" maxlength="40" aria-label="Cantidad">
          <input class="cell" name="purpose" [(ngModel)]="purpose" placeholder="Para qué" maxlength="120" aria-label="Para qué">
          <input class="cell" type="number" min="0" step="100" name="price" [(ngModel)]="price" placeholder="Precio estimado" aria-label="Precio estimado">
          <button class="btn btn-brand btn-sm" type="submit">{{ editingId ? 'Guardar' : 'Agregar' }}</button>
        </form>
      </section>
    }
  `,
  styles: `
    .chips { display: flex; flex-wrap: wrap; gap: .5rem; }
    .sug { display: grid; text-align: left; padding: .5rem .8rem; border-radius: 14px; border: 2px dashed var(--brand); background: var(--blush); cursor: pointer; font: inherit; }
    .sug small { color: var(--cocoa-soft); }
    .list { list-style: none; margin: 0 0 1rem; padding: 0; display: grid; gap: .3rem; }
    .list li { display: flex; align-items: center; gap: .7rem; padding: .6rem .3rem; border-bottom: 1px dashed var(--line); flex-wrap: wrap; }
    .list li input[type=checkbox] { width: 22px; height: 22px; accent-color: var(--brand); }
    .list .txt { flex: 1; min-width: 160px; }
    .list li.done .txt b { text-decoration: line-through; opacity: .6; }
    .real { width: 130px; }
    .add { display: grid; grid-template-columns: 2fr 1.3fr 1.3fr 1fr auto; gap: .5rem; }
    @media (max-width: 760px) { .add { grid-template-columns: 1fr 1fr; } }
  `,
})
export default class ShoppingPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly data = signal<ShoppingList | null>(null);
  protected name = '';
  protected qty = '';
  protected purpose = '';
  protected price: number | null = null;
  protected editingId: string | null = null;
  protected editingNote: string | null = null;

  constructor() {
    this.load();
  }

  protected hasBought(): boolean {
    return (this.data()?.items ?? []).some((i) => i.bought);
  }

  protected add(): void {
    if (!this.name.trim()) return;
    this.api.upsertShopping({ id: this.editingId, name: this.name.trim(), purpose: this.purpose.trim() || null, quantity: this.qty.trim() || null, estimatedPrice: Number(this.price) || 0, note: this.editingNote }).subscribe({
      next: () => { this.name = this.qty = this.purpose = ''; this.price = null; this.editingId = null; this.editingNote = null; this.load(); },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected edit(i: ShoppingItem): void {
    this.editingId = i.id;
    this.name = i.name;
    this.qty = i.quantity ?? '';
    this.purpose = i.purpose ?? '';
    this.price = i.estimatedPrice || null;
    this.editingNote = i.note;
  }

  protected addSuggestion(s: ShoppingSuggestion): void {
    this.api.upsertShopping({ id: null, name: s.name, purpose: 'Se está acabando', quantity: '1 paquete', estimatedPrice: s.packPrice, note: null, supplyId: s.supplyId }).subscribe({
      next: () => this.load(),
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected toggle(i: ShoppingItem, bought: boolean): void {
    this.api.markShopping(i.id, bought, i.realPrice).subscribe({ next: () => this.load(), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  protected setReal(i: ShoppingItem, value: string): void {
    const n = value === '' ? null : Number(value);
    this.api.markShopping(i.id, i.bought, n).subscribe({ next: () => this.load() });
  }

  protected remove(i: ShoppingItem): void {
    this.api.deleteShopping(i.id).subscribe({ next: () => this.load(), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  protected clearBought(): void {
    this.api.clearBought().subscribe({ next: () => this.load() });
  }

  private load(): void {
    this.api.shopping().subscribe({ next: (d) => this.data.set(d), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }
}
