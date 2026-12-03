import { Routes } from '@angular/router';
import AdminLayout from './admin-layout';

export default [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', title: 'Panel · Taffy', loadComponent: () => import('./dashboard/dashboard') },
      { path: 'pedidos', title: 'Pedidos · Panel Taffy', loadComponent: () => import('./orders/orders-board') },
      { path: 'productos', title: 'Productos · Panel Taffy', loadComponent: () => import('./products/products-admin') },
      { path: 'usuarios', title: 'Usuarios · Panel Taffy', loadComponent: () => import('./users/users-admin') },
      // Gestión de la tienda (lo que antes era el Excel «Caja TAFFY»).
      { path: 'tienda', title: 'Tienda · Panel Taffy', loadComponent: () => import('./store/store-panel') },
      { path: 'tienda/caja', title: 'Caja · Panel Taffy', loadComponent: () => import('./store/pos') },
      { path: 'tienda/compras', title: 'Compras · Panel Taffy', loadComponent: () => import('./store/expenses') },
      { path: 'tienda/insumos', title: 'Insumos · Panel Taffy', loadComponent: () => import('./store/supplies') },
      { path: 'tienda/costos', title: 'Recetas y costos · Panel Taffy', loadComponent: () => import('./store/costs') },
      { path: 'tienda/fiados', title: 'Fiados · Panel Taffy', loadComponent: () => import('./store/credits') },
      { path: 'tienda/cierre', title: 'Cierre de caja · Panel Taffy', loadComponent: () => import('./store/closing') },
      { path: 'tienda/cuentas', title: 'Saldos · Panel Taffy', loadComponent: () => import('./store/balances') },
      { path: 'tienda/metas', title: 'Metas · Panel Taffy', loadComponent: () => import('./store/goals') },
      { path: 'tienda/por-comprar', title: 'Por comprar · Panel Taffy', loadComponent: () => import('./store/shopping') },
      { path: 'tienda/importar', title: 'Importar Excel · Panel Taffy', loadComponent: () => import('./store/import') },
    ],
  },
] satisfies Routes;
