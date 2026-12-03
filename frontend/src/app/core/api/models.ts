// Contratos con la API (espejo de los DTOs de .NET).

export type Role = 'Customer' | 'Admin';
export type OrderStatus = 'Pending' | 'Preparing' | 'Ready' | 'Delivered' | 'Cancelled';
export type DeliveryType = 'Pickup' | 'Delivery';
export type PaymentMethod = 'Cash' | 'Nequi' | 'LlaveNu';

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
}

export interface Category {
  id: string;
  name: string;
  slug: string;
  icon: string;
  sortOrder: number;
}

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
  status: OrderStatus;
  deliveryType: DeliveryType;
  paymentMethod: PaymentMethod;
  address: string | null;
  notes: string | null;
  subtotal: number;
  deliveryFee: number;
  total: number;
  createdAt: string;
  customerName: string | null;
  customerPhone: string | null;
  items: OrderItem[];
}

export interface CreateOrder {
  items: { productId: string; quantity: number }[];
  deliveryType: DeliveryType;
  paymentMethod: PaymentMethod;
  address: string | null;
  notes: string | null;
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

export interface Loyalty {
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
};

export const NEXT_STATUS: Partial<Record<OrderStatus, OrderStatus>> = {
  Pending: 'Preparing',
  Preparing: 'Ready',
  Ready: 'Delivered',
};
