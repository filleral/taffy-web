import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, distinctUntilChanged, switchMap } from 'rxjs';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { AdminUser, LoyaltyStatus, Paged, Role } from '../../../core/api/models';
import { AuthService } from '../../../core/auth/auth.service';
import { ToastService } from '../../../core/ui/toast.service';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe],
  template: `
    <div class="top">
      <div>
        <p class="eyebrow">{{ page()?.totalCount ?? 0 }} cuentas</p>
        <h1>Usuarios <em class="script">y accesos</em></h1>
      </div>
    </div>

    <div class="toolbar">
      <input class="search" type="search" placeholder="Buscar por nombre, correo, celular o Instagram…" maxlength="100"
        (input)="search$.next($any($event.target).value)">
      <button type="button" class="btn btn-sm" [class.btn-brand]="pendingOnly()" [class.btn-cream]="!pendingOnly()" (click)="togglePending()">
        📸 Por verificar en Instagram
      </button>
    </div>

    <div class="table-wrap table-cards">
      <table>
        <thead><tr><th>Nombre</th><th>Correo</th><th>Celular</th><th>Instagram · Sellos</th><th>Rol</th><th>Activo</th><th>Último ingreso</th></tr></thead>
        <tbody>
          @for (u of page()?.items ?? []; track u.id) {
            <tr [class.off]="!u.isActive">
              <td class="main"><b>{{ u.fullName }}</b></td>
              <td data-label="Correo" class="email">{{ u.email }}</td>
              <td class="num" data-label="Celular">{{ u.phone ?? '—' }}</td>
              <td data-label="Instagram" class="igcell">
                @if (u.instagram) {
                  <a class="ig" [href]="'https://www.instagram.com/' + u.instagram" target="_blank" rel="noopener noreferrer">&#64;{{ u.instagram }}</a>
                } @else { <span class="muted">—</span> }
                <span class="lstate" [class]="'lstate ' + u.loyaltyStatus">{{ loyaltyLabel[u.loyaltyStatus] }}</span>
                @if (u.loyaltyStatus === 'PendingVerification' || u.loyaltyStatus === 'Rejected') {
                  <div class="rev">
                    <button class="btn btn-sm btn-sun" type="button" (click)="review(u, true)">✓ Sí nos sigue</button>
                    @if (u.loyaltyStatus === 'PendingVerification') {
                      <button class="btn btn-sm btn-ghost" type="button" (click)="review(u, false)">✕ Rechazar</button>
                    }
                  </div>
                }
              </td>
              <td data-label="Rol">
                <select [value]="u.role" (change)="setRole(u, $any($event.target).value)" [disabled]="u.id === me()"
                  [attr.aria-label]="'Rol de ' + u.fullName">
                  <option value="Customer">Cliente</option>
                  <option value="Admin">Admin</option>
                </select>
              </td>
              <td data-label="Activo">
                <button type="button" class="switch" [class.on]="u.isActive" (click)="setActive(u, !u.isActive)"
                  [disabled]="u.id === me()" [attr.aria-pressed]="u.isActive"
                  [attr.aria-label]="(u.isActive ? 'Desactivar ' : 'Activar ') + u.fullName"></button>
              </td>
              <td class="num" data-label="Último ingreso">{{ u.lastLoginAt ? (u.lastLoginAt | date: 'd MMM, h:mm a') : '—' }}</td>
            </tr>
          }
        </tbody>
      </table>
    </div>

    @if ((page()?.totalPages ?? 0) > 1) {
      <div class="pager">
        <button class="btn btn-sm btn-cream" type="button" [disabled]="pageNo() <= 1" (click)="go(pageNo() - 1)">← Anterior</button>
        <span class="mono">{{ pageNo() }} / {{ page()?.totalPages }}</span>
        <button class="btn btn-sm btn-cream" type="button" [disabled]="pageNo() >= (page()?.totalPages ?? 1)" (click)="go(pageNo() + 1)">Siguiente →</button>
      </div>
    }
  `,
  styleUrls: ['../admin.scss'],
  styles: `
    select { padding: .4rem .6rem; border: 2px solid var(--cocoa); border-radius: 8px; background: #fffdf9; }
    .ig { color: var(--brand); font-weight: 700; margin-right: .4rem; }
    .muted { color: var(--cocoa-soft); }
    .lstate { display: inline-block; padding: .1rem .5rem; border-radius: 999px; font-size: .7rem; font-weight: 800; background: var(--blush); }
    .lstate.Active { background: #d8f3e1; color: #1d6b3b; }
    .lstate.PendingVerification { background: var(--sun-soft); }
    .lstate.Rejected { background: #ffe3ef; color: var(--brand-deep); }
    .rev { display: flex; gap: .3rem; margin-top: .4rem; flex-wrap: wrap; }
    .email { word-break: break-all; }
    @media (max-width: 720px) { .igcell { flex-wrap: wrap; justify-content: flex-end; } .rev { width: 100%; justify-content: flex-end; } }
    .pager { display: flex; gap: 1rem; align-items: center; justify-content: center; margin-top: 1.4rem; }
  `,
})
export default class UsersAdmin {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly auth = inject(AuthService);

  protected readonly me = computed(() => this.auth.user()?.id);
  protected readonly page = signal<Paged<AdminUser> | null>(null);
  protected readonly pageNo = signal(1);
  protected readonly search$ = new Subject<string>();
  protected readonly pendingOnly = signal(false);
  protected readonly loyaltyLabel: Record<LoyaltyStatus, string> = {
    Inactive: 'Sin tarjeta',
    PendingVerification: 'Por verificar',
    Active: 'Tarjeta activa',
    Rejected: 'Rechazada',
  };
  private term = '';

  constructor() {
    this.search$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap((t) => {
          this.term = t.trim();
          this.pageNo.set(1);
          return this.api.users(this.term, 1, this.pendingOnly());
        }),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((p) => this.page.set(p));

    this.go(1);
  }

  protected go(n: number): void {
    this.pageNo.set(n);
    this.api.users(this.term, n, this.pendingOnly()).subscribe((p) => this.page.set(p));
  }

  protected togglePending(): void {
    this.pendingOnly.update((v) => !v);
    this.go(1);
  }

  /** Antes de aprobar, el admin abre el perfil y confirma que sigue a @comidas_taffy. */
  protected review(u: AdminUser, approve: boolean): void {
    this.api.reviewLoyalty(u.id, approve).subscribe({
      next: () => {
        this.toast.ok(approve ? `Tarjeta de sellos activada para @${u.instagram}.` : 'Solicitud rechazada.');
        this.go(this.pageNo());
      },
      error: (e: unknown) => this.toast.error(problemMessage(e)),
    });
  }

  protected setRole(u: AdminUser, role: Role): void {
    this.update(u, role, u.isActive, `${u.fullName} ahora es ${role === 'Admin' ? 'administrador' : 'cliente'}.`);
  }

  protected setActive(u: AdminUser, isActive: boolean): void {
    this.update(u, u.role, isActive, `${u.fullName} ${isActive ? 'activado' : 'desactivado'}.`);
  }

  private update(u: AdminUser, role: Role, isActive: boolean, msg: string): void {
    this.api.updateUserAccess(u.id, role, isActive).subscribe({
      next: () => {
        this.toast.ok(msg);
        this.go(this.pageNo());
      },
      error: (e: unknown) => {
        this.toast.error(problemMessage(e));
        this.go(this.pageNo());
      },
    });
  }
}
