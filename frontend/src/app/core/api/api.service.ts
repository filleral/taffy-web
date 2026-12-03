import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AdminUser, Category, CreateOrder, UpsertCategory, CreateOrderResult, Dashboard, DeliveryType, DeliveryZone, Loyalty, Menu, PaymentOptions, Quote, Order, OrderStatus, Paged, Problem, Product, Role, UpsertProduct,
} from './models';

/** Único punto de acceso HTTP a la API (SRP). Los componentes nunca usan HttpClient directamente. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api';

  // ---------- Menú (público) ----------
  menu(): Observable<Menu> {
    return this.http.get<Menu>(`${this.base}/menu`);
  }

  categories(): Observable<Category[]> {
    return this.http.get<Category[]>(`${this.base}/menu/categories`);
  }

  // ---------- Pedidos (cliente) ----------
  createOrder(order: CreateOrder): Observable<CreateOrderResult> {
    return this.http.post<CreateOrderResult>(`${this.base}/orders`, order);
  }

  quote(items: { productId: string; quantity: number }[], deliveryType: DeliveryType): Observable<Quote> {
    return this.http.post<Quote>(`${this.base}/orders/quote`, { items, deliveryType });
  }

  deliveryZone(): Observable<DeliveryZone> {
    return this.http.get<DeliveryZone>(`${this.base}/delivery/zone`);
  }

  paymentOptions(): Observable<PaymentOptions> {
    return this.http.get<PaymentOptions>(`${this.base}/payments/options`);
  }

  track(code: string): Observable<Order> {
    return this.http.get<Order>(`${this.base}/orders/track/${encodeURIComponent(code)}`);
  }

  syncPayment(code: string): Observable<Order> {
    return this.http.post<Order>(`${this.base}/orders/track/${encodeURIComponent(code)}/sync`, {});
  }

  startPayment(code: string): Observable<{ checkoutUrl: string; preferenceId: string }> {
    return this.http.post<{ checkoutUrl: string; preferenceId: string }>(`${this.base}/orders/track/${encodeURIComponent(code)}/pay`, {});
  }

  myOrders(): Observable<Order[]> {
    return this.http.get<Order[]>(`${this.base}/orders/mine`);
  }

  loyalty(): Observable<Loyalty> {
    return this.http.get<Loyalty>(`${this.base}/orders/loyalty`);
  }

  cancelOrder(id: string): Observable<Order> {
    return this.http.post<Order>(`${this.base}/orders/${encodeURIComponent(id)}/cancel`, {});
  }

  // ---------- Admin ----------
  dashboard(): Observable<Dashboard> {
    return this.http.get<Dashboard>(`${this.base}/admin/dashboard`);
  }

  adminOrders(status: OrderStatus | null, page = 1, pageSize = 30): Observable<Paged<Order>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) params = params.set('status', status);
    return this.http.get<Paged<Order>>(`${this.base}/admin/orders`, { params });
  }

  updateOrderStatus(id: string, status: OrderStatus): Observable<Order> {
    return this.http.patch<Order>(`${this.base}/admin/orders/${encodeURIComponent(id)}/status`, { status });
  }

  adminProducts(): Observable<Product[]> {
    return this.http.get<Product[]>(`${this.base}/admin/products`);
  }

  createProduct(body: UpsertProduct): Observable<Product> {
    return this.http.post<Product>(`${this.base}/admin/products`, body);
  }

  updateProduct(id: string, body: UpsertProduct): Observable<Product> {
    return this.http.put<Product>(`${this.base}/admin/products/${encodeURIComponent(id)}`, body);
  }

  quickEditProduct(id: string, change: { price?: number | null; setStock?: boolean; stock?: number | null }): Observable<Product> {
    return this.http.patch<Product>(`${this.base}/admin/products/${encodeURIComponent(id)}/quick`, {
      price: change.price ?? null,
      setStock: change.setStock ?? false,
      stock: change.stock ?? null,
    });
  }

  deleteProduct(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/admin/products/${encodeURIComponent(id)}`);
  }

  adjustPrices(categoryId: string | null, percent: number, roundTo = 100): Observable<{ updated: number }> {
    return this.http.post<{ updated: number }>(`${this.base}/admin/products/adjust-prices`, { categoryId, percent, roundTo });
  }

  adminCategories(): Observable<Category[]> {
    return this.http.get<Category[]>(`${this.base}/admin/categories`);
  }

  createCategory(body: UpsertCategory): Observable<Category> {
    return this.http.post<Category>(`${this.base}/admin/categories`, body);
  }

  updateCategory(id: string, body: UpsertCategory): Observable<Category> {
    return this.http.put<Category>(`${this.base}/admin/categories/${encodeURIComponent(id)}`, body);
  }

  deleteCategory(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/admin/categories/${encodeURIComponent(id)}`);
  }

  // ---------- Fotos de los platos ----------
  uploadImage(productId: string, file: Blob, name = 'foto.webp'): Observable<{ id: string; sortOrder: number; sizeBytes: number }> {
    const form = new FormData();
    form.append('file', file, name);
    return this.http.post<{ id: string; sortOrder: number; sizeBytes: number }>(
      `${this.base}/admin/products/${encodeURIComponent(productId)}/images`, form);
  }

  deleteImage(productId: string, imageId: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/admin/products/${encodeURIComponent(productId)}/images/${encodeURIComponent(imageId)}`);
  }

  setMainImage(productId: string, imageId: string): Observable<void> {
    return this.http.post<void>(`${this.base}/admin/products/${encodeURIComponent(productId)}/images/${encodeURIComponent(imageId)}/main`, {});
  }

  setAvailability(id: string, isAvailable: boolean): Observable<void> {
    return this.http.patch<void>(`${this.base}/admin/products/${encodeURIComponent(id)}/availability`, { isAvailable });
  }

  requestLoyalty(instagram: string): Observable<void> {
    return this.http.post<void>(`${this.base}/orders/loyalty/request`, { instagram });
  }

  reviewLoyalty(userId: string, approve: boolean): Observable<void> {
    return this.http.patch<void>(`${this.base}/admin/users/${encodeURIComponent(userId)}/loyalty`, { approve });
  }

  users(term: string, page = 1, pendingLoyalty = false): Observable<Paged<AdminUser>> {
    const params = new HttpParams().set('term', term).set('page', page).set('pageSize', 20).set('pendingLoyalty', pendingLoyalty);
    return this.http.get<Paged<AdminUser>>(`${this.base}/admin/users`, { params });
  }

  updateUserAccess(id: string, role: Role, isActive: boolean): Observable<void> {
    return this.http.patch<void>(`${this.base}/admin/users/${encodeURIComponent(id)}`, { role, isActive });
  }
}

/** Convierte un error HTTP en un mensaje legible para el usuario. */
export function problemMessage(error: unknown, fallback = 'Algo salió mal. Intenta de nuevo.'): string {
  if (!(error instanceof HttpErrorResponse)) return fallback;
  if (error.status === 0) return 'No hay conexión con el servidor.';
  if (error.status === 429) return 'Demasiados intentos. Espera un momento.';
  const problem = error.error as Problem | null;
  const firstValidation = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
  return firstValidation ?? problem?.title ?? fallback;
}
