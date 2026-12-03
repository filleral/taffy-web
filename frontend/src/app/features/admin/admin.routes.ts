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
    ],
  },
] satisfies Routes;
