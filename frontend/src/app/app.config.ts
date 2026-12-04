import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { isPlatformBrowser } from '@angular/common';
import {
  ApplicationConfig, PLATFORM_ID, inject, provideAppInitializer, provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideClientHydration, withNoIncrementalHydration } from '@angular/platform-browser';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling, withViewTransitions } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { routes } from './app.routes';
import { apiBaseInterceptor } from './core/api/api-base.interceptor';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AuthService } from './core/auth/auth.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      withViewTransitions(),
      withInMemoryScrolling({ scrollPositionRestoration: 'top', anchorScrolling: 'enabled' }),
    ),
    provideHttpClient(
      withFetch(),
      // Orden: primero el token (sobre rutas /api relativas) y luego la URL base de la API.
      withInterceptors([authInterceptor, apiBaseInterceptor]),
    ),
    // Recupera la sesión al abrir la app usando la cookie HttpOnly (si existe).
    // En el pre-render del build no hay sesión que recuperar.
    provideAppInitializer(() => (isPlatformBrowser(inject(PLATFORM_ID)) ? firstValueFrom(inject(AuthService).refresh()) : undefined)),
    // Sin hidratación incremental: evita scripts en línea que la CSP (script-src 'self') bloquearía.
    provideClientHydration(withNoIncrementalHydration()),
  ],
};
