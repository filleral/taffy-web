import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/auth/guards';

// Todas las páginas se cargan bajo demanda (lazy loading): la app inicial pesa poco.
export const routes: Routes = [
  { path: '', title: 'Comidas Taffy · Empanadas, arepas y mucho más', loadComponent: () => import('./features/home/home') },
  { path: 'menu', title: 'Menú · Taffy', loadComponent: () => import('./features/menu/menu') },
  { path: 'ingresar', title: 'Ingresar · Taffy', canMatch: [guestGuard], loadComponent: () => import('./features/auth/login') },
  { path: 'registro', title: 'Crear cuenta · Taffy', canMatch: [guestGuard], loadComponent: () => import('./features/auth/register') },
  { path: 'pedido', title: 'Confirmar pedido · Taffy', loadComponent: () => import('./features/checkout/checkout') },
  { path: 'pedido/seguimiento/:code', title: 'Seguimiento del pedido · Taffy', loadComponent: () => import('./features/orders/track-order') },
  { path: 'mis-pedidos', title: 'Mis pedidos · Taffy', canMatch: [authGuard], loadComponent: () => import('./features/orders/my-orders') },
  // Acceso de administración separado del de clientes.
  { path: 'admin/ingresar', title: 'Acceso administración · Taffy', canMatch: [guestGuard], loadComponent: () => import('./features/auth/admin-login') },
  {
    path: 'admin',
    canMatch: [adminGuard],
    loadChildren: () => import('./features/admin/admin.routes'),
  },
  { path: '**', title: 'No encontrado · Taffy', loadComponent: () => import('./features/not-found') },
];
