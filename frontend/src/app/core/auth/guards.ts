import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/**
 * Los guards son solo UX: la seguridad real la aplica la API (cada endpoint valida token y rol).
 * Con CanMatch el código del panel admin ni siquiera se descarga para quien no es admin.
 */
export const authGuard: CanMatchFn = (_route, segments) => {
  const auth = inject(AuthService);
  if (auth.isLoggedIn()) return true;
  const volver = '/' + segments.map((s) => s.path).join('/');
  return inject(Router).createUrlTree(['/ingresar'], { queryParams: { volver } });
};

export const adminGuard: CanMatchFn = () => {
  const auth = inject(AuthService);
  if (auth.isAdmin()) return true;
  return inject(Router).createUrlTree(auth.isLoggedIn() ? ['/'] : ['/ingresar'], {
    queryParams: auth.isLoggedIn() ? {} : { volver: '/admin' },
  });
};

export const guestGuard: CanMatchFn = () => {
  const auth = inject(AuthService);
  return auth.isLoggedIn() ? inject(Router).createUrlTree([auth.isAdmin() ? '/admin' : '/menu']) : true;
};

/** Solo permite redirecciones internas (evita open redirect con ?volver=https://malicioso.com). */
export function safeReturnUrl(url: string | null | undefined, fallback = '/menu'): string {
  if (!url || !url.startsWith('/') || url.startsWith('//') || url.includes('\\')) return fallback;
  return url;
}
