import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api/api.service';
import { Order, PAYMENT_LABEL, PAYMENT_STATUS_LABEL, isSafeCheckoutUrl } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { BRAND, whatsappLink } from '../../core/brand';
import { ToastService } from '../../core/ui/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { StatusTrack } from '../../shared/status-track';

const ACTIVE = new Set(['Pending', 'Preparing', 'Ready']);

/** Seguimiento público del pedido con su código secreto (sirve para invitados y para volver de Mercado Pago). */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MoneyPipe, DatePipe, RouterLink, StatusTrack],
  template: `
    <section class="wrap page">
      @if (order(); as o) {
        <p class="eyebrow">Pedido #{{ o.number }} · {{ o.createdAt | date: 'd MMM, h:mm a' }}</p>
        <h1>
          @switch (headline()) {
            @case ('paid') { ¡Pago <em class="script">recibido!</em> }
            @case ('pay') { Falta <em class="script">el pago</em> }
            @case ('rejected') { El pago <em class="script">no pasó</em> }
            @case ('done') { ¡Buen <em class="script">provecho!</em> }
            @case ('cancelled') { Pedido <em class="script">cancelado</em> }
            @default { ¡Pedido <em class="script">recibido!</em> }
          }
        </h1>

        <div class="layout">
          <div class="col">
            <div class="card panel">
              <app-status-track [status]="o.status" />
            </div>

            @if (o.paymentMethod === 'Online' && o.paymentStatus !== 'Approved' && o.status !== 'Cancelled') {
              <div class="pay-box" [class.bad]="o.paymentStatus === 'Rejected'">
                <div>
                  <p class="pb-title">{{ o.paymentStatus === 'Rejected' ? 'Tu pago fue rechazado' : 'Tu pedido espera el pago' }}</p>
                  <p>Lo empezamos a preparar apenas Mercado Pago confirme el pago.</p>
                </div>
                <div class="pb-actions">
                  <button class="btn btn-brand" type="button" (click)="pay()" [disabled]="busy()">
                    {{ busy() ? 'Abriendo…' : 'Pagar ' + (o.total | money) }}
                  </button>
                  <button class="btn btn-cream btn-sm" type="button" (click)="sync()" [disabled]="busy()">Ya pagué, verificar</button>
                </div>
              </div>
            }

            @if (o.paymentStatus === 'Approved') {
              <p class="paid-ok">✓ Pagado en línea · {{ o.total | money }}</p>
            }

            <div class="card panel save">
              <p class="eyebrow">Guarda este enlace</p>
              <p>Con él puedes ver tu pedido en cualquier momento, aunque no tengas cuenta.</p>
              <div class="link-row">
                <input class="mono" [value]="shareUrl()" readonly aria-label="Enlace de seguimiento" (focus)="$any($event.target).select()">
                <button class="btn btn-sm" type="button" (click)="copy()">Copiar</button>
              </div>
              <a class="wa" [href]="waHelp()" target="_blank" rel="noopener noreferrer">¿Dudas? Escríbenos por WhatsApp</a>
            </div>
          </div>

          <aside class="receipt">
            <p class="mono small">COMIDAS TAFFY · #{{ o.number }}</p>
            <ul>
              @for (i of o.items; track i.productId) {
                <li class="mono"><span>{{ i.quantity }}× {{ i.productName }}</span><span>{{ i.lineTotal | money }}</span></li>
              }
            </ul>
            <div class="sum mono">
              <div><span>Subtotal</span><span>{{ o.subtotal | money }}</span></div>
              @if (o.deliveryFee > 0) { <div><span>Domicilio</span><span>{{ o.deliveryFee | money }}</span></div> }
              @if (o.paymentFee > 0) { <div><span>Comisión pago en línea</span><span>{{ o.paymentFee | money }}</span></div> }
              <div class="grand"><span>Total</span><span>{{ o.total | money }}</span></div>
            </div>
            <div class="meta">
              <span class="tag">{{ o.deliveryType === 'Delivery' ? 'Domicilio' : 'Recoger en el local' }}</span>
              <span class="tag plain">{{ paymentLabel[o.paymentMethod] }}</span>
              <span class="tag" [class.ok]="o.paymentStatus === 'Approved'">{{ paymentStatusLabel[o.paymentStatus] }}</span>
            </div>
            @if (o.address) {
              <p class="addr">📍 {{ o.address }}@if (o.neighborhood) {, {{ o.neighborhood }}}, Facatativá</p>
              @if (o.addressReference) { <p class="addr ref">{{ o.addressReference }}</p> }
            }
            @if (o.deliveryType === 'Pickup') { <p class="addr">Recoge en {{ brand.address }}, {{ brand.neighborhood }}.</p> }
          </aside>
        </div>

        @if (!auth.isLoggedIn()) {
          <div class="signup card">
            <p><b>¿Quieres sumar sellos?</b> Crea tu cuenta y cada compra de más de $30.000 te acerca a una hamburguesa gratis.</p>
            <a class="btn btn-sun btn-sm" routerLink="/registro">Crear cuenta</a>
          </div>
        }
      } @else if (notFound()) {
        <div class="card empty">
          <p class="script big">No encontramos ese pedido.</p>
          <p>Revisa que el enlace esté completo.</p>
          <a class="btn btn-brand" routerLink="/menu">Ir al menú</a>
        </div>
      } @else {
        <div class="skeleton" style="height: 420px"></div>
      }
    </section>
  `,
  styleUrl: './track-order.scss',
})
export default class TrackOrder implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  protected readonly auth = inject(AuthService);
  protected readonly brand = BRAND;
  protected readonly paymentLabel = PAYMENT_LABEL;
  protected readonly paymentStatusLabel = PAYMENT_STATUS_LABEL;

  /** :code de la ruta (withComponentInputBinding). */
  readonly code = input.required<string>();

  protected readonly order = signal<Order | null>(null);
  protected readonly notFound = signal(false);
  protected readonly busy = signal(false);

  protected readonly shareUrl = computed(() => `${location.origin}/pedido/seguimiento/${this.code()}`);
  protected readonly waHelp = computed(() =>
    whatsappLink(`¡Hola Taffy! Tengo una pregunta sobre mi pedido #${this.order()?.number ?? ''}.`),
  );

  protected readonly headline = computed(() => {
    const o = this.order();
    if (!o) return 'received';
    if (o.status === 'Cancelled') return 'cancelled';
    if (o.status === 'Delivered') return 'done';
    if (o.paymentMethod === 'Online') {
      if (o.paymentStatus === 'Approved') return 'paid';
      if (o.paymentStatus === 'Rejected') return 'rejected';
      return 'pay';
    }
    return 'received';
  });

  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    // Al volver de Mercado Pago se verifica el pago contra la API (nunca con los parámetros de la URL).
    this.sync(true);
    const timer = setInterval(() => {
      const o = this.order();
      if (document.visibilityState !== 'visible' || !o) return;
      if (o.paymentMethod === 'Online' && o.paymentStatus === 'Pending') this.sync(true);
      else if (ACTIVE.has(o.status)) this.load();
    }, 15_000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected sync(silent = false): void {
    if (!silent) this.busy.set(true);
    this.api.syncPayment(this.code()).subscribe({
      next: (o) => {
        const wasPaid = this.order()?.paymentStatus === 'Approved';
        this.order.set(o);
        this.busy.set(false);
        if (!silent && o.paymentStatus !== 'Approved') this.toast.info('Aún no vemos el pago. Puede tardar unos minutos.');
        if (!wasPaid && o.paymentStatus === 'Approved' && !silent) this.toast.ok('¡Pago confirmado!');
      },
      error: () => {
        this.busy.set(false);
        this.load();
      },
    });
  }

  protected pay(): void {
    this.busy.set(true);
    this.api.startPayment(this.code()).subscribe({
      next: ({ checkoutUrl }) => {
        if (isSafeCheckoutUrl(checkoutUrl)) {
          window.location.assign(checkoutUrl);
        } else {
          this.busy.set(false);
          this.toast.error('No pudimos abrir Mercado Pago.');
        }
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.toast.error(problemMessage(e));
      },
    });
  }

  protected copy(): void {
    void navigator.clipboard?.writeText(this.shareUrl()).then(() => this.toast.ok('Enlace copiado.'));
  }

  private load(): void {
    this.api.track(this.code()).subscribe({
      next: (o) => this.order.set(o),
      error: () => this.notFound.set(true),
    });
  }
}
