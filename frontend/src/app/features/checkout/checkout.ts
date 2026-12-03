import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api/api.service';
import { MenuStore } from '../../core/api/menu.store';
import { DeliveryType, PaymentMethod, PaymentOptions, Quote, isSafeCheckoutUrl } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { BRAND } from '../../core/brand';
import { CartService } from '../../core/cart/cart.service';
import { RecentOrders } from '../../core/orders/recent-orders';
import { ToastService } from '../../core/ui/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';

type PayChoice = 'Online' | 'Cash' | 'Nequi' | 'LlaveNu';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MoneyPipe, RouterLink],
  templateUrl: './checkout.html',
  styleUrl: './checkout.scss',
})
export default class Checkout {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly recent = inject(RecentOrders);
  protected readonly auth = inject(AuthService);
  protected readonly cart = inject(CartService);
  protected readonly deliveryFee = BRAND.deliveryFee;

  protected readonly payOnDelivery: { value: PayChoice; label: string; hint: string }[] = [
    { value: 'Cash', label: 'Efectivo', hint: 'Pagas al recibir' },
    { value: 'Nequi', label: 'Nequi', hint: 'Transfieres al recibir' },
    { value: 'LlaveNu', label: 'Llave Nu', hint: 'Transfieres al recibir' },
  ];

  protected readonly options = signal<PaymentOptions | null>(null);
  protected readonly quote = signal<Quote | null>(null);
  protected readonly sending = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    deliveryType: ['Pickup' as DeliveryType],
    paymentMethod: ['Cash' as PayChoice],
    address: ['', [Validators.maxLength(250)]],
    notes: ['', [Validators.maxLength(500)]],
    name: ['', [Validators.maxLength(120)]],
    phone: ['', [Validators.pattern(/^[\d+\- ]{7,20}$/)]],
    email: ['', [Validators.email, Validators.maxLength(254)]],
    acceptFee: [false],
  });

  private readonly delivery = toSignal(this.form.controls.deliveryType.valueChanges, { initialValue: 'Pickup' as DeliveryType });
  private readonly payment = toSignal(this.form.controls.paymentMethod.valueChanges, { initialValue: 'Cash' as PayChoice });

  protected readonly isDelivery = computed(() => this.delivery() === 'Delivery');
  protected readonly isOnline = computed(() => this.payment() === 'Online');
  protected readonly isGuest = computed(() => !this.auth.isLoggedIn());
  protected readonly fee = computed(() => (this.isOnline() ? this.quote()?.paymentFee ?? 0 : 0));
  protected readonly shipping = computed(() => (this.isDelivery() ? this.deliveryFee : 0));
  protected readonly total = computed(() => this.cart.subtotal() + this.shipping() + this.fee());

  constructor() {
    inject(MenuStore).load(true);

    this.api.paymentOptions().subscribe({ next: (o) => this.options.set(o), error: () => this.options.set(null) });

    // Cotización real del servidor (precios vigentes + comisión exacta) cada vez que cambia el carrito o la entrega.
    effect(() => {
      const items = this.cart.lines().map((l) => ({ productId: l.productId, quantity: l.quantity }));
      const deliveryType = this.delivery();
      if (items.length === 0) return;
      this.api.quote(items, deliveryType).subscribe({ next: (q) => this.quote.set(q), error: () => this.quote.set(null) });
    });
  }

  protected submit(): void {
    const v = this.form.getRawValue();

    if (v.deliveryType === 'Delivery' && !v.address.trim()) {
      return this.fail('address', 'Necesitamos la dirección para el domicilio.');
    }
    if (this.isGuest() && (!v.name.trim() || !v.phone.trim() || this.form.controls.phone.invalid)) {
      this.form.controls.name.markAsTouched();
      this.form.controls.phone.markAsTouched();
      return this.toast.error('Escribe tu nombre y celular para el pedido.');
    }
    if (v.paymentMethod === 'Online' && !v.acceptFee && this.fee() > 0) {
      return this.toast.error('Acepta la comisión del pago en línea para continuar.');
    }
    if (this.cart.count() === 0 || this.form.invalid) return;

    this.sending.set(true);
    this.api
      .createOrder({
        items: this.cart.lines().map((l) => ({ productId: l.productId, quantity: l.quantity })),
        deliveryType: v.deliveryType,
        paymentMethod: v.paymentMethod as PaymentMethod,
        address: v.deliveryType === 'Delivery' ? v.address.trim() : null,
        notes: v.notes.trim() || null,
        guest: this.isGuest() ? { name: v.name.trim(), phone: v.phone.trim(), email: v.email.trim() || null } : null,
      })
      .subscribe({
        next: ({ order, checkoutUrl }) => {
          this.cart.clear();
          this.recent.add({ code: order.trackingCode, number: order.number, createdAt: order.createdAt });

          if (order.paymentMethod === 'Online') {
            if (isSafeCheckoutUrl(checkoutUrl)) {
              this.toast.info('Te llevamos a Mercado Pago para pagar…');
              window.location.assign(checkoutUrl);
              return;
            }
            this.toast.error('Pedido creado, pero Mercado Pago no respondió. Puedes pagar desde el seguimiento.');
          } else {
            this.toast.ok(`¡Pedido #${order.number} recibido!`);
          }
          void this.router.navigate(['/pedido/seguimiento', order.trackingCode]);
        },
        error: (e: unknown) => {
          this.toast.error(problemMessage(e, 'No pudimos crear el pedido.'));
          this.sending.set(false);
        },
      });
  }

  private fail(control: 'address', message: string): void {
    this.form.controls[control].setErrors({ required: true });
    this.form.controls[control].markAsTouched();
    this.toast.error(message);
  }
}
