import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/auth/guards';

// Todas las páginas se cargan bajo demanda (lazy loading): la app inicial pesa poco.
export const routes: Routes = [
  { path: '', title: 'Comidas Taffy · Empanadas, arepas y mucho más', loadComponent: () => import('./features/home/home') },
  { path: 'menu', title: 'Menú · Comidas Taffy Facatativá', data: { description: 'Menú de Comidas Taffy: empanadas, arepas, hamburguesas, patacones, salchipapas, DoriLocos, combos y bebidas. Domicilios en Facatativá.' }, loadComponent: () => import('./features/menu/menu') },
  { path: 'legal/terminos', title: 'Términos y condiciones · Taffy', data: { doc: 'terminos', description: 'Términos y condiciones de compra en Comidas Taffy: pedidos, domicilios en Facatativá, pagos, tarjeta de sellos y PQRS.' }, loadComponent: () => import('./features/legal/legal') },
  { path: 'legal/privacidad', title: 'Tratamiento de datos personales · Taffy', data: { doc: 'privacidad', description: 'Política de tratamiento de datos personales de Comidas Taffy (Ley 1581 de 2012): qué datos usamos, para qué y cómo ejercer tus derechos.' }, loadComponent: () => import('./features/legal/legal') },
  { path: 'legal/devoluciones', title: 'Cambios, devoluciones y reversión del pago · Taffy', data: { doc: 'devoluciones', description: 'Qué hacer si tu pedido llega mal, retracto en alimentos y cómo pedir la reversión del pago en Comidas Taffy.' }, loadComponent: () => import('./features/legal/legal') },
  { path: 'legal/cookies', title: 'Política de cookies · Taffy', data: { doc: 'cookies', description: 'Cookies que usa la página de Comidas Taffy y cómo aceptarlas o rechazarlas.' }, loadComponent: () => import('./features/legal/legal') },
  { path: 'ingresar', title: 'Ingresar · Taffy', data: { noindex: true }, canMatch: [guestGuard], loadComponent: () => import('./features/auth/login') },
  { path: 'registro', title: 'Crear cuenta · Taffy', data: { noindex: true }, canMatch: [guestGuard], loadComponent: () => import('./features/auth/register') },
  { path: 'pedido', title: 'Confirmar pedido · Taffy', data: { noindex: true }, loadComponent: () => import('./features/checkout/checkout') },
  { path: 'pedido/seguimiento/:code', title: 'Seguimiento del pedido · Taffy', data: { noindex: true }, loadComponent: () => import('./features/orders/track-order') },
  { path: 'mis-pedidos', title: 'Mis pedidos · Taffy', data: { noindex: true }, canMatch: [authGuard], loadComponent: () => import('./features/orders/my-orders') },
  // Acceso de administración separado del de clientes.
  { path: 'admin/ingresar', title: 'Acceso administración · Taffy', canMatch: [guestGuard], loadComponent: () => import('./features/auth/admin-login') },
  {
    path: 'admin',
    canMatch: [adminGuard],
    loadChildren: () => import('./features/admin/admin.routes'),
  },
  { path: '**', title: 'No encontrado · Taffy', data: { noindex: true }, loadComponent: () => import('./features/not-found') },
];
