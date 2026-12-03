import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Sale } from '../../../core/api/store.api';
import { BRAND } from '../../../core/brand';
import { MoneyPipe } from '../../../shared/money.pipe';

const money = (n: number) => `$${new Intl.NumberFormat('es-CO', { maximumFractionDigits: 0 }).format(n)}`;
const when = (iso: string) =>
  new Intl.DateTimeFormat('es-CO', { dateStyle: 'short', timeStyle: 'short', timeZone: 'America/Bogota' }).format(new Date(iso));

/** Número corto y legible del recibo (los últimos caracteres del id). */
export const receiptNumber = (s: Sale) => s.id.replace(/-/g, '').slice(-6).toUpperCase();

/** Texto del recibo para WhatsApp (con *negritas* de WhatsApp). */
export function receiptText(s: Sale): string {
  const lines = s.lines.map((l) => `${l.quantity} x ${l.product}  ${money(l.amount)}`).join('\n');
  return [
    `*${BRAND.name}* 🧡`,
    `Recibo #${receiptNumber(s)} · ${when(s.at)}`,
    '',
    lines,
    '',
    `*Total: ${money(s.total)}*`,
    `Pago: ${s.paymentLabel}${s.payment === 'Fiado' ? ' (pendiente)' : ''}`,
    '',
    `¡Gracias por tu compra! 📍 ${BRAND.address}, ${BRAND.city}`,
    `Pide por la web o al WhatsApp ${BRAND.whatsapp[0].label}`,
  ].join('\n');
}

const esc = (t: string) => t.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);

/** Imprime el recibo en formato tirilla (58/80 mm) en una ventana aparte. */
export function printReceipt(s: Sale): void {
  const w = window.open('', '_blank', 'width=380,height=640');
  if (!w) return;
  const rows = s.lines
    .map((l) => `<tr><td>${l.quantity} x ${esc(l.product)}</td><td class="r">${money(l.amount)}</td></tr>`)
    .join('');
  w.document.write(`<!doctype html><html lang="es"><head><meta charset="utf-8"><title>Recibo ${receiptNumber(s)}</title>
<style>
  @page { size: 80mm auto; margin: 4mm; }
  body { font: 13px/1.35 ui-monospace, Menlo, Consolas, monospace; color: #000; width: 72mm; margin: 0 auto; }
  h1 { font-size: 17px; text-align: center; margin: 0; } p { margin: 2px 0; text-align: center; }
  table { width: 100%; border-collapse: collapse; margin: 8px 0; } td { padding: 2px 0; vertical-align: top; } .r { text-align: right; white-space: nowrap; }
  .tot td { border-top: 1px dashed #000; font-weight: 700; font-size: 15px; padding-top: 6px; } hr { border: 0; border-top: 1px dashed #000; }
</style></head><body>
  <h1>${esc(BRAND.name)}</h1><p>${esc(BRAND.address)} · ${esc(BRAND.city)}</p><p>WhatsApp ${esc(BRAND.whatsapp[0].label)}</p><hr>
  <p>Recibo #${receiptNumber(s)}<br>${when(s.at)}</p>
  ${s.customer ? `<p>Cliente: ${esc(s.customer)}</p>` : ''}
  <table>${rows}<tr class="tot"><td>TOTAL</td><td class="r">${money(s.total)}</td></tr></table>
  <p>Pago: ${esc(s.paymentLabel)}${s.payment === 'Fiado' ? ' (pendiente)' : ''}</p><hr><p>¡Gracias por tu compra!</p>
</body></html>`);
  w.document.close();
  w.focus();
  w.print();
}

/** Ventana con el recibo: compartir por WhatsApp, imprimir o copiar. */
@Component({
  selector: 'app-receipt',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, FormsModule],
  template: `
    <div class="scrim" (click)="closed.emit()"></div>
    <div class="dlg" role="dialog" aria-modal="true" aria-label="Recibo">
      <div class="paper">
        <h3>{{ brand.name }}</h3>
        <p class="c">Recibo #{{ number() }} · {{ date() }}</p>
        @if (sale().customer) { <p class="c">Cliente: {{ sale().customer }}</p> }
        <table>
          @for (l of sale().lines; track $index) { <tr><td>{{ l.quantity }} x {{ l.product }}</td><td class="r">{{ l.amount | money }}</td></tr> }
          <tr class="tot"><td>Total</td><td class="r">{{ sale().total | money }}</td></tr>
        </table>
        <p class="c">Pago: {{ sale().paymentLabel }}</p>
      </div>
      <div class="field">
        <label for="rc-phone">Celular del cliente (opcional)</label>
        <input id="rc-phone" inputmode="tel" maxlength="13" placeholder="300 123 4567" [ngModel]="phone()" (ngModelChange)="phone.set($event)">
      </div>
      <div class="acts">
        <a class="btn btn-brand" [href]="waLink()" target="_blank" rel="noopener">WhatsApp</a>
        <button class="btn btn-ghost" type="button" (click)="print()">Imprimir</button>
        <button class="btn btn-ghost" type="button" (click)="copy()">{{ copied() ? '¡Copiado!' : 'Copiar' }}</button>
        <span class="spacer"></span>
        <button class="btn btn-ghost" type="button" (click)="closed.emit()">Cerrar</button>
      </div>
    </div>
  `,
  styles: `
    .scrim { position: fixed; inset: 0; background: rgba(58, 30, 18, .5); z-index: 70; }
    .dlg {
      position: fixed; z-index: 71; left: 50%; top: 50%; transform: translate(-50%, -50%); width: min(420px, calc(100% - 2rem)); max-height: 92dvh; overflow-y: auto;
      background: var(--cream); border: 2px solid var(--cocoa); border-radius: var(--radius); box-shadow: var(--shadow-hard-lg); padding: 1.2rem; display: grid; gap: .9rem;
    }
    .paper { background: #fff; border: 1px dashed var(--cocoa-soft); border-radius: 10px; padding: 1rem; font-family: var(--font-mono); font-size: .85rem; }
    h3 { text-align: center; font-family: var(--font-display); font-size: 1.3rem; }
    .c { text-align: center; color: var(--cocoa-soft); }
    table { width: 100%; border-collapse: collapse; margin: .6rem 0; } td { padding: .15rem 0; } .r { text-align: right; white-space: nowrap; }
    .tot td { border-top: 1px dashed var(--cocoa); font-weight: 800; padding-top: .4rem; }
    .acts { display: flex; gap: .5rem; flex-wrap: wrap; } .spacer { flex: 1; }
  `,
})
export class ReceiptDialog {
  readonly sale = input.required<Sale>();
  readonly closed = output<void>();

  protected readonly brand = BRAND;
  protected readonly phone = signal('');
  protected readonly copied = signal(false);
  protected readonly number = computed(() => receiptNumber(this.sale()));
  protected readonly date = computed(() => when(this.sale().at));
  protected readonly waLink = computed(() => {
    const digits = this.phone().replace(/\D/g, '');
    const to = digits.length === 10 ? `57${digits}` : digits.length === 12 && digits.startsWith('57') ? digits : '';
    return `https://wa.me/${to}?text=${encodeURIComponent(receiptText(this.sale()))}`;
  });

  protected print(): void {
    printReceipt(this.sale());
  }

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(receiptText(this.sale()));
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1800);
    } catch {
      /* el navegador no dio permiso: no pasa nada */
    }
  }
}
