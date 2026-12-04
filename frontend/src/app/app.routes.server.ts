import { RenderMode, ServerRoute } from '@angular/ssr';

/**
 * Páginas públicas pre-renderizadas en el build (HTML listo para Google y carga instantánea).
 * El menú y los precios se piden a la API en el navegador, así nunca quedan desactualizados.
 * Lo demás (pedido, cuenta, panel) se renderiza solo en el navegador.
 */
export const serverRoutes: ServerRoute[] = [
  { path: '', renderMode: RenderMode.Prerender },
  { path: 'menu', renderMode: RenderMode.Prerender },
  { path: 'legal/terminos', renderMode: RenderMode.Prerender },
  { path: 'legal/privacidad', renderMode: RenderMode.Prerender },
  { path: 'legal/devoluciones', renderMode: RenderMode.Prerender },
  { path: 'legal/cookies', renderMode: RenderMode.Prerender },
  { path: '**', renderMode: RenderMode.Client },
];
