import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { problemMessage } from '../../../core/api/api.service';
import { StoreApi, StoreImportRequest, StoreImportResult } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';
import { parseCajaTaffy } from './excel-import';

/** Pasa el Excel «Caja TAFFY» a la base de datos (una sola vez). El archivo se lee en este navegador. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink],
  styleUrls: ['../admin.scss', './store.scss'],
  template: `
    <header class="top">
      <div>
        <p class="eyebrow">Importar</p>
        <h1>Trae tu <em>Excel</em></h1>
        <p class="sub">Solo una vez: trae lo que ya tenías en «Caja TAFFY» (ventas, gastos, insumos, recetas, cierres, saldos, metas y lista de compras). De aquí en adelante todo se anota directo en la página.</p>
      </div>
    </header>

    <div class="grid2">
      <section class="box">
        <h2>1. Descarga el Excel</h2>
        <ol class="steps">
          <li>Abre «Caja TAFFY» en Google Sheets.</li>
          <li><b>Archivo → Descargar → Microsoft Excel (.xlsx)</b>.</li>
          <li>Selecciónalo aquí abajo. Se lee en tu navegador: el archivo no se sube a ningún otro lado.</li>
        </ol>
        <label class="drop" [class.busy]="reading()">
          <input type="file" accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" (change)="pick($event)">
          <span>{{ reading() ? 'Leyendo…' : fileName() || 'Elegir archivo .xlsx' }}</span>
        </label>
        @if (missing().length) { <p class="hint">No encontré estas hojas: {{ missing().join(', ') }}. Se importa lo demás.</p> }
      </section>

      <section class="box">
        <h2>2. Revisa e importa</h2>
        @if (req(); as r) {
          <dl class="lines">
            <div><dt>Filas del Registro (ventas, gastos, mermas)</dt><dd>{{ r.registro.length }}</dd></div>
            <div><dt>Insumos</dt><dd>{{ r.supplies.length }}</dd></div>
            <div><dt>Ingredientes en recetas</dt><dd>{{ r.recipes.length }}</dd></div>
            <div><dt>Compras con factura (se importa la inversión inicial)</dt><dd>{{ r.purchases.length }}</dd></div>
            <div><dt>Cierres de caja</dt><dd>{{ r.closings.length }}</dd></div>
            <div><dt>Movimientos propios</dt><dd>{{ r.movements.length }}</dd></div>
            <div><dt>Gastos fijos / lista de compras</dt><dd>{{ r.fixedCosts.length }} / {{ r.shopping.length }}</dd></div>
            <div><dt>Saldos de partida</dt><dd>{{ r.balances ? r.balances.date : 'no encontrados' }}</dd></div>
          </dl>
          <label class="check"><input type="checkbox" [(ngModel)]="force"> Ya hay ventas registradas en la página y quiero importar igual</label>
          <p class="hint">Importa una sola vez: si lo haces dos veces, las ventas quedan repetidas.</p>
          <button class="btn btn-brand" type="button" (click)="run(r)" [disabled]="sending()">{{ sending() ? 'Importando…' : 'Importar a la base de datos' }}</button>
        } @else {
          <p class="hint">Primero elige el archivo.</p>
        }
      </section>
    </div>

    @if (result(); as res) {
      <section class="box">
        <h2>✅ Listo</h2>
        <p>Se importaron <b>{{ res.sales }}</b> ventas, <b>{{ res.expenses }}</b> compras/gastos, <b>{{ res.supplies }}</b> insumos, <b>{{ res.recipes }}</b> ingredientes,
          <b>{{ res.credits }}</b> fiados, <b>{{ res.closings }}</b> cierres y <b>{{ res.movements }}</b> movimientos.</p>
        @if (res.unmatchedProducts.length) {
          <p class="hint" style="margin-top:.8rem"><b>Productos del Excel que no están en el menú web</b> (sus ventas quedaron guardadas con su nombre y su costo):
            {{ res.unmatchedProducts.join(', ') }}. Si quieres que sus recetas descuenten inventario, créalos en <a routerLink="/admin/productos">Menú</a> con el mismo nombre y vuelve a poner la receta.</p>
        }
        @if (res.warnings.length) {
          <details style="margin-top:.8rem"><summary>Avisos ({{ res.warnings.length }})</summary><ul>@for (w of res.warnings; track $index) { <li class="hint">{{ w }}</li> }</ul></details>
        }
        <a class="btn btn-brand" routerLink="/admin/tienda" style="margin-top:1rem">Ver el panel de la tienda</a>
      </section>
    }
  `,
  styles: `
    .steps { margin: 0 0 1rem; padding-left: 1.2rem; display: grid; gap: .4rem; }
    .drop { position: relative; display: grid; place-items: center; min-height: 120px; border: 3px dashed var(--brand); border-radius: 20px; background: var(--blush);
      font-weight: 800; cursor: pointer; text-align: center; padding: 1rem; }
    .drop input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
    .drop.busy { opacity: .6; }
    .check { display: flex; gap: .5rem; align-items: center; font-weight: 700; margin: 1rem 0 .3rem; cursor: pointer; }
  `,
})
export default class ImportPage {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  protected readonly reading = signal(false);
  protected readonly sending = signal(false);
  protected readonly fileName = signal('');
  protected readonly req = signal<StoreImportRequest | null>(null);
  protected readonly missing = signal<string[]>([]);
  protected readonly result = signal<StoreImportResult | null>(null);
  protected force = false;

  protected async pick(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    if (file.size > 15 * 1024 * 1024) {
      this.toast.error('El archivo es demasiado grande.');
      return;
    }
    this.reading.set(true);
    this.result.set(null);
    try {
      // La librería se descarga solo cuando se usa (no pesa en el resto del panel).
      const { default: readXlsxFile } = await import('read-excel-file/browser');
      const sheets = await readXlsxFile(file);
      const parsed = parseCajaTaffy(sheets);
      this.req.set(parsed.request);
      this.missing.set(parsed.missing);
      this.fileName.set(file.name);
      if (parsed.found.length === 0) this.toast.error('Este archivo no parece ser «Caja TAFFY».');
    } catch {
      this.toast.error('No se pudo leer el archivo. ¿Es un .xlsx?');
    } finally {
      this.reading.set(false);
    }
  }

  protected run(r: StoreImportRequest): void {
    this.sending.set(true);
    this.api.import({ ...r, force: this.force }).subscribe({
      next: (res) => { this.result.set(res); this.sending.set(false); this.toast.ok('Datos importados.'); },
      error: (e: unknown) => { this.toast.error(problemMessage(e)); this.sending.set(false); },
    });
  }
}
