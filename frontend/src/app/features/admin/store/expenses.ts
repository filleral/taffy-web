import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { EXPENSE_KINDS, Expense, ExpenseKind, PAYMENTS, StoreApi, StorePayment, Supply, todayIso } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { MoneyPipe } from '../../../shared/money.pipe';
import { QuickSupply } from './quick-supply';

interface Line { supplyId: string; description: string; quantity: number; unitPrice: number }

/** Compras con factura y gastos (hoja Compras). Si el producto es un insumo, suma al inventario. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule, QuickSupply],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Compras y gastos</p>
        <h1>Lo que <em>compras</em></h1>
        <p class="sub">Anota cada factura. Si eliges un insumo, la cantidad (en paquetes) se suma sola al inventario y se actualiza su precio.</p>
      </div>
      <button class="btn btn-brand" type="button" (click)="openNew()">+ Nueva compra</button>
    </header>

    <div class="toolbar">
      <label class="hint">Desde <input type="date" class="cell" [ngModel]="from()" (ngModelChange)="from.set($event); load()"></label>
      <label class="hint">Hasta <input type="date" class="cell" [ngModel]="to()" (ngModelChange)="to.set($event); load()"></label>
    </div>

    <div class="kpis">
      <div class="kpi dark"><span class="k">Total del periodo</span><span class="v">{{ total() | money }}</span><span class="s">{{ items().length }} compras</span></div>
      @for (k of byKind(); track k.kind) {
        <div class="kpi"><span class="k">{{ k.label }}</span><span class="v">{{ k.total | money }}</span></div>
      }
    </div>

    <div class="table-wrap">
      <table class="compact">
        <thead><tr><th>Fecha</th><th>Proveedor</th><th>Productos</th><th>Tipo</th><th>Pagado con</th><th class="r">Total</th><th></th></tr></thead>
        <tbody>
          @for (e of items(); track e.id) {
            <tr>
              <td class="num">{{ e.at.slice(0, 10) }}</td>
              <td>{{ e.supplier ?? '—' }} @if (e.invoice) { <small class="hint">· {{ e.invoice }}</small> }</td>
              <td>@for (l of e.lines; track $index) { <div>{{ l.quantity }}× {{ l.description }} <small class="hint">{{ l.total | money }}</small>@if (l.supplyId) { <span class="chip">inventario</span> }</div> }
                @if (e.note) { <small class="hint">{{ e.note }}</small> }</td>
              <td>{{ kindLabel(e.kind) }}</td>
              <td>{{ e.paidWithLabel }}</td>
              <td class="r num">{{ e.total | money }}</td>
              <td class="r" style="white-space:nowrap"><button class="danger-link" type="button" (click)="edit(e)">Editar</button> · <button class="danger-link" type="button" (click)="remove(e)">Borrar</button></td>
            </tr>
          } @empty { <tr><td colspan="7" class="empty">No hay compras en estas fechas.</td></tr> }
        </tbody>
      </table>
    </div>

    @if (open()) {
      <div class="scrim" (click)="open.set(false)"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-label="Compra">
        <form (ngSubmit)="save()">
          <h2>{{ editingId ? 'Editar compra' : 'Nueva compra' }}</h2>
          @if (editingId) { <p class="hint">Al guardar se corrige también lo que esta compra había sumado al inventario.</p> }
          <div class="row2">
            <div class="field"><label for="e-date">Fecha</label><input id="e-date" type="date" name="date" [max]="today" [(ngModel)]="date"></div>
            <div class="field"><label for="e-sup">Proveedor</label><input id="e-sup" name="supplier" [(ngModel)]="supplier" maxlength="120" placeholder="D1, Mercacentro…"></div>
          </div>
          <div class="row2">
            <div class="field"><label for="e-inv">N.º de factura</label><input id="e-inv" name="invoice" [(ngModel)]="invoice" maxlength="60"></div>
            <div class="field"><label for="e-kind">Tipo</label>
              <select id="e-kind" name="kind" [(ngModel)]="kind">@for (k of kinds; track k.value) { <option [value]="k.value">{{ k.label }}</option> }</select>
            </div>
          </div>
          <div class="field"><label for="e-paid">Pagado con</label>
            <select id="e-paid" name="paidWith" [(ngModel)]="paidWith">@for (p of payments; track p.value) { <option [value]="p.value">{{ p.label }}</option> }</select>
          </div>

          <p class="hint"><b>Productos.</b> Elige el insumo para que sume al inventario; la cantidad es en paquetes como los compras.</p>
          @for (l of lines(); track $index; let i = $index) {
            <div class="row3">
              <div class="field">
                <label [for]="'l-s' + i">Insumo o descripción</label>
                <select [id]="'l-s' + i" [name]="'s' + i" [ngModel]="l.supplyId" (ngModelChange)="pickSupply(i, $event)">
                  <option value="">— Otro (escribir) —</option>
                  <option value="__new">+ Crear insumo nuevo…</option>
                  @for (s of supplies(); track s.id) { <option [value]="s.id">{{ s.name }}</option> }
                </select>
                @if (!l.supplyId) { <input class="cell" [name]="'d' + i" [ngModel]="l.description" (ngModelChange)="patch(i, { description: $event })" placeholder="Ej. Gas, servilletas…" maxlength="120"> }
              </div>
              <div class="field"><label [for]="'l-q' + i">Cant.</label><input [id]="'l-q' + i" type="number" min="0.001" step="any" [name]="'q' + i" [ngModel]="l.quantity" (ngModelChange)="patch(i, { quantity: +$event })"></div>
              <div class="field"><label [for]="'l-p' + i">Valor unit.</label><input [id]="'l-p' + i" type="number" min="0" step="50" [name]="'p' + i" [ngModel]="l.unitPrice" (ngModelChange)="patch(i, { unitPrice: +$event })"></div>
              <button class="x" type="button" (click)="removeLine(i)" aria-label="Quitar">✕</button>
            </div>
            @if (creatingAt() === i) {
              <app-quick-supply (created)="supplyCreated(i, $event)" (cancel)="creatingAt.set(null)" />
            }
          }
          <button class="btn btn-ghost btn-sm" type="button" (click)="addLine()">+ Otro producto</button>
          <div class="field"><label for="e-note">Nota</label><input id="e-note" name="note" [(ngModel)]="note" maxlength="200"></div>
          <div class="acts">
            <span class="num" style="font-size:1.3rem">Total {{ draftTotal() | money }}</span>
            <span class="spacer"></span>
            <button class="btn btn-ghost" type="button" (click)="open.set(false)">Cancelar</button>
            <button class="btn btn-brand" type="submit" [disabled]="busy()">{{ busy() ? 'Guardando…' : 'Guardar compra' }}</button>
          </div>
        </form>
      </aside>
    }
  `,
})
export default class ExpensesPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly kinds = EXPENSE_KINDS;
  protected readonly payments = PAYMENTS.filter((p) => p.value !== 'Fiado');
  protected readonly today = todayIso();
  protected readonly from = signal(this.today.slice(0, 8) + '01');
  protected readonly to = signal(this.today);
  protected readonly items = signal<Expense[]>([]);
  protected readonly supplies = signal<Supply[]>([]);
  protected readonly open = signal(false);
  protected readonly busy = signal(false);
  protected readonly lines = signal<Line[]>([]);
  protected readonly creatingAt = signal<number | null>(null);
  protected editingId: string | null = null;
  protected date = this.today;
  protected supplier = '';
  protected invoice = '';
  protected kind: ExpenseKind = 'Insumos';
  protected paidWith: StorePayment = 'Efectivo';
  protected note = '';

  protected readonly total = computed(() => this.items().reduce((s, e) => s + e.total, 0));
  protected readonly byKind = computed(() =>
    EXPENSE_KINDS.map((k) => ({ kind: k.value, label: k.label, total: this.items().filter((e) => e.kind === k.value).reduce((s, e) => s + e.total, 0) }))
      .filter((k) => k.total > 0));
  protected readonly draftTotal = computed(() => this.lines().reduce((s, l) => s + (l.quantity || 0) * (l.unitPrice || 0), 0));

  constructor() {
    this.load();
    this.api.supplies().subscribe({ next: (s) => this.supplies.set([...s].sort((a, b) => a.name.localeCompare(b.name))) });
  }

  protected kindLabel(k: ExpenseKind): string {
    return EXPENSE_KINDS.find((x) => x.value === k)?.label ?? k;
  }

  protected load(): void {
    this.api.expenses(this.from(), this.to()).subscribe({ next: (e) => this.items.set(e), error: (e: unknown) => this.toast.error(problemMessage(e)) });
  }

  protected edit(e: Expense): void {
    this.editingId = e.id;
    this.date = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Bogota' }).format(new Date(e.at));
    this.supplier = e.supplier ?? '';
    this.invoice = e.invoice ?? '';
    this.note = e.note ?? '';
    this.kind = e.kind;
    this.paidWith = e.paidWith;
    this.lines.set(e.lines.map((l) => ({ supplyId: l.supplyId ?? '', description: l.description, quantity: l.quantity, unitPrice: l.unitPrice })));
    this.creatingAt.set(null);
    this.open.set(true);
  }

  protected openNew(): void {
    this.editingId = null;
    this.creatingAt.set(null);
    this.date = this.today;
    this.supplier = this.invoice = this.note = '';
    this.kind = 'Insumos';
    this.paidWith = 'Efectivo';
    this.lines.set([{ supplyId: '', description: '', quantity: 1, unitPrice: 0 }]);
    this.open.set(true);
  }

  protected addLine(): void {
    this.lines.update((ls) => [...ls, { supplyId: '', description: '', quantity: 1, unitPrice: 0 }]);
  }

  protected removeLine(i: number): void {
    this.lines.update((ls) => ls.filter((_, j) => j !== i));
  }

  protected patch(i: number, change: Partial<Line>): void {
    this.lines.update((ls) => ls.map((l, j) => (j === i ? { ...l, ...change } : l)));
  }

  protected supplyCreated(i: number, id: string): void {
    this.creatingAt.set(null);
    this.api.supplies().subscribe((list) => {
      this.supplies.set([...list].sort((a, b) => a.name.localeCompare(b.name)));
      this.pickSupply(i, id);
    });
  }

  protected pickSupply(i: number, supplyId: string): void {
    if (supplyId === '__new') {
      this.patch(i, { supplyId: '' });
      this.creatingAt.set(i);
      return;
    }
    const s = this.supplies().find((x) => x.id === supplyId);
    this.patch(i, s ? { supplyId, description: s.name, unitPrice: s.packPrice } : { supplyId: '', description: '' });
  }

  protected save(): void {
    const lines = this.lines().filter((l) => (l.supplyId || l.description.trim()) && l.quantity > 0);
    if (!lines.length) {
      this.toast.error('Agrega al menos un producto con cantidad.');
      return;
    }
    this.busy.set(true);
    const body = {
      date: this.date === this.today && !this.editingId ? null : this.date,
      supplier: this.supplier.trim() || null,
      invoice: this.invoice.trim() || null,
      kind: this.kind,
      paidWith: this.paidWith,
      note: this.note.trim() || null,
      lines: lines.map((l) => ({ description: l.description.trim() || 'Compra', supplyId: l.supplyId || null, quantity: l.quantity, unitPrice: l.unitPrice || 0 })),
    };
    (this.editingId ? this.api.updateExpense(this.editingId, body) : this.api.createExpense(body)).subscribe({
      next: () => {
        this.toast.ok('Compra guardada. El inventario quedó actualizado.');
        this.busy.set(false);
        this.open.set(false);
        this.load();
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected remove(e: Expense): void {
    if (!confirm('¿Borrar esta compra? Lo que sumó al inventario se descuenta.')) return;
    this.api.deleteExpense(e.id).subscribe({
      next: () => { this.toast.ok('Compra borrada.'); this.load(); },
      error: (err: unknown) => this.toast.error(problemMessage(err)),
    });
  }
}
