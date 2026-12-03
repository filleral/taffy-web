import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService, SKIP_AUTH } from './auth.service';

/** Rutas públicas: nunca llevan token (así además se aprovecha la caché del menú). */
const PUBLIC_PREFIXES = ['/api/menu', '/api/payments/options', '/api/orders/track/', '/api/delivery/'];

const withToken = (req: HttpRequest<unknown>, token: string) =>
  req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });

/**
 * Adjunta el Bearer token SOLO a nuestra API (nunca a dominios externos)
 * y ante un 401 intenta renovar la sesión una única vez.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  const isOwnApi = req.url.startsWith('/api/');
  const isPublic = PUBLIC_PREFIXES.some((p) => req.url.startsWith(p));
  if (!isOwnApi || isPublic || req.context.get(SKIP_AUTH)) {
    return next(req);
  }

  const token = auth.accessToken;
  return next(token ? withToken(req, token) : req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      return auth.refresh().pipe(
        switchMap((fresh) => {
          if (!fresh) {
            auth.expire();
            void router.navigate(['/ingresar'], { queryParams: { volver: router.url } });
            return throwError(() => error);
          }
          return next(withToken(req, fresh));
        }),
      );
    }),
  );
};
