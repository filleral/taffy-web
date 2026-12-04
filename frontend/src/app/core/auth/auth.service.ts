import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, map, of, shareReplay, tap } from 'rxjs';
import { Session, User } from '../api/models';

/** Marca peticiones que NO deben llevar token ni reintentar refresh (evita bucles). */
export const SKIP_AUTH = new HttpContextToken<boolean>(() => false);

/** Cabecera anti-CSRF exigida por la API en las rutas que usan la cookie de refresh. */
export const CSRF_HEADER = { 'X-Taffy-Client': 'web' };

/**
 * Sesión del usuario.
 * - El access token vive SOLO en memoria (no localStorage): inmune a robo por XSS persistente.
 * - El refresh token viaja en cookie HttpOnly + Secure + SameSite, inaccesible para JavaScript.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _session = signal<Session | null>(null);
  private refreshInFlight$: Observable<string | null> | null = null;

  readonly user = computed<User | null>(() => this._session()?.user ?? null);
  readonly isLoggedIn = computed(() => this._session() !== null);
  readonly isAdmin = computed(() => this._session()?.user.role === 'Admin');
  readonly firstName = computed(() => this.user()?.fullName.split(' ')[0] ?? '');

  get accessToken(): string | null {
    return this._session()?.accessToken ?? null;
  }

  /** Clientes y administradores entran por endpoints distintos. */
  login(email: string, password: string, portal: 'customer' | 'admin' = 'customer'): Observable<User> {
    const url = portal === 'admin' ? '/api/auth/admin/login' : '/api/auth/login';
    return this.http
      .post<Session>(url, { email, password }, this.options())
      .pipe(tap((s) => this._session.set(s)), map((s) => s.user));
  }

  register(data: { fullName: string; email: string; phone: string | null; password: string; acceptedPolicies: boolean }): Observable<User> {
    return this.http
      .post<Session>('/api/auth/register', data, this.options())
      .pipe(tap((s) => this._session.set(s)), map((s) => s.user));
  }

  /**
   * Renueva el access token usando la cookie. Si varias peticiones fallan a la vez,
   * comparten UNA sola llamada (si no, la API detectaría reutilización y cerraría la sesión).
   */
  refresh(): Observable<string | null> {
    this.refreshInFlight$ ??= this.http
      .post<Session>('/api/auth/refresh', {}, { ...this.options(), headers: CSRF_HEADER })
      .pipe(
        tap((s) => this._session.set(s)),
        map((s) => s.accessToken),
        catchError(() => {
          this._session.set(null);
          return of(null);
        }),
        finalize(() => (this.refreshInFlight$ = null)),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    return this.refreshInFlight$;
  }

  logout(): void {
    this.http
      .post('/api/auth/logout', {}, { ...this.options(), headers: CSRF_HEADER })
      .pipe(catchError(() => of(null)))
      .subscribe();
    this._session.set(null);
    void this.router.navigateByUrl('/');
  }

  /** Llamado por el interceptor cuando la sesión ya no se puede renovar. */
  expire(): void {
    this._session.set(null);
  }

  private options() {
    return { withCredentials: true, context: new HttpContext().set(SKIP_AUTH, true) };
  }
}
