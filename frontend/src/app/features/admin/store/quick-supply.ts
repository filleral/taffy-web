import { ChangeDetectionStrategy, Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { problemMessage } from '../../../core/api/api.service';
import { StoreApi } from '../../../core/api/store.api';
import { ToastService } from '../../../core/ui/toast.service';

/** Crear un insumo sin salir de la compra o de la receta. Emite el id creado. */
@Component({
  selector: 'app-quick-supply',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    <div class="qs">
      <b>Nuevo insumo</b>
      <div class="g">
        <input class="cell" placeholder="Nombre (ej. Queso costeño)" [(ngModel)]="name" maxlength="120" aria-label="Nombre del insumo">
        <input class="cell" placeholder="Unidad (g, und…)" [(ngModel)]="unit" maxlength="20" list="qs-units" aria-label="Unidad">
        <input class="cell" type="number" min="0" step="50" placeholder="Precio paquete" [(ngModel)]="price" aria-label="Precio del paquete">
        <input class="cell" type="number" min="0.001" step="any" placeholder="Trae (cantidad)" [(ngModel)]="size" aria-label="Cantidad que trae">
      </div>
      <datalist id="qs-units"><option value="g"></option><option value="ml"></option><option value="und"></option><option value="disco"></option><option value="porción"></option></datalist>
      <div class="a">
        <button class="btn btn-ghost btn-sm" type="button" (click)="cancel.emit()">Cancelar</button>
        <button class="btn btn-brand btn-sm" type="button" (click)="save()" [disabled]="busy()">Crear insumo</button>
      </div>
    </div>
  `,
  styles: `
    .qs { border: 2px dashed var(--brand); border-radius: 14px; padding: .8rem; display: grid; gap: .5rem; background: #fff; }
    .g { display: grid; grid-template-columns: 2fr 1fr 1fr 1fr; gap: .4rem; }
    .g > * { min-width: 0; }
    .cell { width: 100%; padding: .45rem .6rem; border: 2px solid var(--line); border-radius: 10px; background: #fff; font: inherit; }
    .cell:focus { border-color: var(--brand); outline: none; }
    .a { display: flex; justify-content: flex-end; gap: .4rem; }
    @media (max-width: 560px) { .g { grid-template-columns: 1fr 1fr; } }
  `,
})
export class QuickSupply implements OnInit {
  private readonly api = inject(StoreApi);
  private readonly toast = inject(ToastService);

  readonly initialName = input('');
  readonly created = output<string>();
  readonly cancel = output<void>();

  protected readonly busy = signal(false);
  protected name = '';
  protected unit = 'und';
  protected price: number | null = null;
  protected size: number | null = 1;

  ngOnInit(): void {
    this.name = this.initialName();
  }

  protected save(): void {
    if (!this.name.trim()) {
      this.toast.error('Escribe el nombre del insumo.');
      return;
    }
    this.busy.set(true);
    this.api.createSupply({ name: this.name.trim(), unit: this.unit.trim() || 'und', packPrice: Number(this.price) || 0, packSize: Number(this.size) || 1, minStock: 0, stock: 0 })
      .subscribe({
        next: ({ id }) => { this.busy.set(false); this.toast.ok('Insumo creado.'); this.created.emit(id); },
        error: (e: unknown) => { this.busy.set(false); this.toast.error(problemMessage(e)); },
      });
  }
}
