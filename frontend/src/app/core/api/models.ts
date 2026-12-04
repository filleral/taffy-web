// Contratos con la API (espejo de los DTOs de .NET).

export type Role = 'Customer' | 'Admin';
export type OrderStatus = 'Pending' | 'Preparing' | 'Ready' | 'Delivered' | 'Cancelled';
export type DeliveryType = 'Pickup' | 'Delivery';
export type PaymentMethod = 'Cash' | 'Nequi' | 'LlaveNu' | 'Online';
export type PaymentStatus = 'OnDelivery' | 'Pending' | 'Approved' | 'Rejected' | 'Refunded';

export interface User {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  role: Role;
}

export interface Session {
  accessToken: string;
  expiresAt: string;
  user: User;
}

export interface Product {
  id: string;
  categoryId: string;
  categoryName: string;
  name: string;
  slug: string;
  description: string | null;
  price: number;
  imageUrl: string | null;
  isAvailable: boolean;
  isFeatured: boolean;
  badge: string | null;
  sortOrder: number;
  /** null = sin límite de inventario */
  stock: number | null;
  /** Fotos subidas desde el panel (ids); la primera es la principal. */
  images?: string[];
}

export interface Category {
  id: string;
  name: string;
  slug: string;
  icon: string;
  sortOrder: number;
  productCount: number;
}

export interface UpsertCategory {
  name: string;
  icon: string;
  sortOrder: number;
}

export const CATEGORY_ICONS: { value: string; label: string }[] = [
  { value: 'combo', label: 'Combo' },
  { value: 'burger', label: 'Hamburguesa' },
  { value: 'hotdog', label: 'Perro / salchipapa' },
  { value: 'empanada', label: 'Empanada / arepa' },
  { value: 'patacon', label: 'Patacón' },
  { value: 'share', label: 'Para compartir' },
  { value: 'drink', label: 'Bebida' },
  { value: 'snack', label: 'Mecato' },
  { value: 'candy', label: 'Dulce' },
];

export interface MenuCategory {
  id: string;
  name: string;
  slug: string;
  icon: string;
  products: Product[];
}

export interface Menu {
  featured: Product[];
  categories: MenuCategory[];
}

export interface OrderItem {
  productId: string;
  productName: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
}

export interface Order {
  id: string;
  number: number;
  trackingCode: string;
  status: OrderStatus;
  deliveryType: DeliveryType;
  paymentMethod: PaymentMethod;
  paymentStatus: PaymentStatus;
  address: string | null;
  neighborhood: string | null;
  addressReference: string | null;
  notes: string | null;
  subtotal: number;
  deliveryFee: number;
  paymentFee: number;
  total: number;
  createdAt: string;
  customerName: string | null;
  customerPhone: string | null;
  isGuest: boolean;
  items: OrderItem[];
}

export interface GuestInfo {
  name: string;
  phone: string;
  email: string | null;
}

export interface CreateOrder {
  items: { productId: string; quantity: number }[];
  deliveryType: DeliveryType;
  paymentMethod: PaymentMethod;
  address: string | null;
  notes: string | null;
  guest: GuestInfo | null;
  neighborhood: string | null;
  addressReference: string | null;
  latitude: number | null;
  longitude: number | null;
  /** Autorización de tratamiento de datos (obligatoria para invitados). */
  acceptedPolicies: boolean;
}

export interface DeliveryZone {
  city: string;
  centerLatitude: number;
  centerLongitude: number;
  radiusKm: number;
  deliveryFee: number;
}

/** Distancia en km (Haversine), igual que en el servidor. */
export function distanceKm(lat1: number, lng1: number, lat2: number, lng2: number): number {
  const rad = (d: number) => (d * Math.PI) / 180;
  const a = Math.sin(rad(lat2 - lat1) / 2) ** 2 + Math.cos(rad(lat1)) * Math.cos(rad(lat2)) * Math.sin(rad(lng2 - lng1) / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.sqrt(a));
}

export interface CreateOrderResult {
  order: Order;
  checkoutUrl: string | null;
}

export interface PaymentOptions {
  onlineEnabled: boolean;
  feePercent: number;
  feeFixed: number;
  feeVatPercent: number;
  passFeeToCustomer: boolean;
}

export interface Quote {
  subtotal: number;
  deliveryFee: number;
  paymentFee: number;
  totalOnline: number;
  totalOnDelivery: number;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface Dashboard {
  salesToday: number;
  ordersToday: number;
  averageTicket: number;
  pendingOrders: number;
  activeCustomers: number;
  last7Days: { date: string; total: number; orders: number }[];
  topProducts: { name: string; units: number; revenue: number }[];
}

export type LoyaltyStatus = 'Inactive' | 'PendingVerification' | 'Active' | 'Rejected';

export interface Loyalty {
  status: LoyaltyStatus;
  instagram: string | null;
  activatedAt: string | null;
  stamps: number;
  stampsPerReward: number;
  rewardsEarned: number;
  minimumPurchase: number;
}

export interface AdminUser {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  role: Role;
  isActive: boolean;
  createdAt: string;
  lastLoginAt: string | null;
  instagram: string | null;
  loyaltyStatus: LoyaltyStatus;
}

export interface UpsertProduct {
  categoryId: string;
  name: string;
  description: string | null;
  price: number;
  imageUrl: string | null;
  isFeatured: boolean;
  badge: string | null;
  sortOrder: number;
  stock: number | null;
}

/** ProblemDetails (RFC 9457) devuelto por la API. */
export interface Problem {
  title?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export const STATUS_LABEL: Record<OrderStatus, string> = {
  Pending: 'Recibido',
  Preparing: 'En cocina',
  Ready: 'Listo',
  Delivered: 'Entregado',
  Cancelled: 'Cancelado',
};

export const PAYMENT_LABEL: Record<PaymentMethod, string> = {
  Cash: 'Efectivo',
  Nequi: 'Nequi',
  LlaveNu: 'Llave Nu',
  Online: 'Pago en línea',
};

export const PAYMENT_STATUS_LABEL: Record<PaymentStatus, string> = {
  OnDelivery: 'Paga al recibir',
  Pending: 'Pago pendiente',
  Approved: 'Pagado',
  Rejected: 'Pago rechazado',
  Refunded: 'Reembolsado',
};

/** Solo se permite redirigir a dominios oficiales de Mercado Pago (evita open redirect). */
export function isSafeCheckoutUrl(url: string | null | undefined): url is string {
  return !!url && /^https:\/\/([a-z0-9-]+\.)*mercadopago\.com(\.co)?\//i.test(url);
}

export const NEXT_STATUS: Partial<Record<OrderStatus, OrderStatus>> = {
  Pending: 'Preparing',
  Preparing: 'Ready',
  Ready: 'Delivered',
};
