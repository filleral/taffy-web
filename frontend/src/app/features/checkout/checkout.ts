import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api/api.service';
import { MenuStore } from '../../core/api/menu.store';
import { DeliveryType, PAYMENT_LABEL, PaymentMethod } from '../../core/api/models';
import { CartService } from '../../core/cart/cart.service';
import { ToastService } from '../../core/ui/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';

const DELIVERY_FEE = 5000; // Solo para mostrar: el valor real lo define la API (Business:DeliveryFee).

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
  protected readonly cart = inject(CartService);

  protected readonly payments: { value: PaymentMethod; label: string; hint: string }[] = [
    { value: 'Cash', label: PAYMENT_LABEL.Cash, hint: 'Pagas al recibir' },
    { value: 'Nequi', label: PAYMENT_LABEL.Nequi, hint: 'Transfiere al confirmar' },
    { value: 'LlaveNu', label: PAYMENT_LABEL.LlaveNu, hint: 'Transfiere al confirmar' },
  ];

  protected readonly sending = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    deliveryType: ['Pickup' as DeliveryType],
    paymentMethod: ['Cash' as PaymentMethod],
    address: ['', [Validators.maxLength(250)]],
    notes: ['', [Validators.maxLength(500)]],
  });

  private readonly delivery = toSignal(this.form.controls.deliveryType.valueChanges, { initialValue: 'Pickup' as DeliveryType });
  protected readonly isDelivery = computed(() => this.delivery() === 'Delivery');
  protected readonly fee = computed(() => (this.isDelivery() ? DELIVERY_FEE : 0));
  protected readonly total = computed(() => this.cart.subtotal() + this.fee());

  constructor() {
    // Asegura precios y disponibilidad actualizados antes de confirmar.
    inject(MenuStore).load(true);
  }

  protected submit(): void {
    const v = this.form.getRawValue();
    if (v.deliveryType === 'Delivery' && !v.address.trim()) {
      this.form.controls.address.setErrors({ required: true });
      this.form.controls.address.markAsTouched();
      return;
    }
    if (this.cart.count() === 0 || this.form.invalid) return;

    this.sending.set(true);
    this.api
      .createOrder({
        items: this.cart.lines().map((l) => ({ productId: l.productId, quantity: l.quantity })),
        deliveryType: v.deliveryType,
        paymentMethod: v.paymentMethod,
        address: v.deliveryType === 'Delivery' ? v.address.trim() : null,
        notes: v.notes.trim() || null,
      })
      .subscribe({
        next: (order) => {
          this.cart.clear();
          this.toast.ok(`¡Pedido #${order.number} recibido! Ya lo estamos preparando.`);
          void this.router.navigate(['/mis-pedidos'], { queryParams: { nuevo: order.id } });
        },
        error: (e: unknown) => {
          this.toast.error(problemMessage(e, 'No pudimos crear el pedido.'));
          this.sending.set(false);
        },
      });
  }
}
