import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { OrderStatus, STATUS_LABEL } from '../core/api/models';

const STEPS: OrderStatus[] = ['Pending', 'Preparing', 'Ready', 'Delivered'];

/** Línea de progreso del pedido: Recibido → En cocina → Listo → Entregado. */
@Component({
  selector: 'app-status-track',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (status() === 'Cancelled') {
      <p class="cancelled mono">✕ Pedido cancelado</p>
    } @else {
      <ol class="track" [attr.aria-label]="'Estado: ' + label()">
        @for (s of steps; track s; let i = $index) {
          <li [class.done]="i <= current()" [class.now]="i === current()">
            <span class="dot"></span>
            <span class="txt">{{ labels[s] }}</span>
          </li>
        }
      </ol>
    }
  `,
  styles: `
    .track { list-style: none; display: grid; grid-template-columns: repeat(4, 1fr); padding: 0; margin: 0; }
    li { position: relative; display: grid; justify-items: center; gap: .4rem; text-align: center; }
    li::before {
      content: ''; position: absolute; top: 9px; left: -50%; right: 50%; height: 3px; background: var(--blush);
    }
    li:first-child::before { display: none; }
    li.done::before { background: var(--cocoa); }
    .dot { position: relative; z-index: 1; width: 20px; height: 20px; border-radius: 50%; border: 2px solid var(--cocoa); background: var(--cream); }
    li.done .dot { background: var(--cocoa); }
    li.now .dot { background: var(--sun); animation: pulse 1.6s infinite; }
    .txt { font-family: var(--font-mono); font-size: .68rem; text-transform: uppercase; letter-spacing: .06em; color: var(--cocoa-soft); }
    li.done .txt { color: var(--cocoa); font-weight: 700; }
    .cancelled { color: var(--brand); font-weight: 700; }
    @keyframes pulse { 50% { box-shadow: 0 0 0 7px color-mix(in srgb, var(--sun) 35%, transparent); } }
  `,
})
export class StatusTrack {
  readonly status = input.required<OrderStatus>();
  protected readonly steps = STEPS;
  protected readonly labels = STATUS_LABEL;
  protected readonly current = computed(() => STEPS.indexOf(this.status()));
  protected readonly label = computed(() => STATUS_LABEL[this.status()]);
}
