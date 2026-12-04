import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { problemMessage } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { ToastService } from '../../core/ui/toast.service';

/**
 * Acceso exclusivo para administradores. Usa un endpoint distinto al de clientes
 * (/api/auth/admin/login) con límite de intentos más estricto; un cliente no puede entrar aquí.
 */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="page">
      <form class="box" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="head">
          <img src="/img/logo-256.webp" alt="" width="84" height="84">
          <div>
            <p class="mono tag-admin">Panel de administración</p>
            <h1>Comidas Taffy</h1>
          </div>
        </div>
        <p class="warn">Acceso solo para el personal autorizado. Los intentos quedan registrados.</p>

        @if (error()) { <p class="server-error" role="alert">{{ error() }}</p> }

        <div class="field">
          <label for="a-email">Correo</label>
          <input id="a-email" type="email" formControlName="email" autocomplete="username" maxlength="254">
        </div>
        <div class="field">
          <label for="a-pass">Contraseña</label>
          <input id="a-pass" type="password" formControlName="password" autocomplete="current-password" maxlength="128">
        </div>
        <button class="btn btn-sun btn-block" type="submit" [disabled]="loading() || form.invalid">
          {{ loading() ? 'Verificando…' : 'Entrar al panel' }}
        </button>
        <a class="back" routerLink="/">← Volver a la tienda</a>
      </form>
    </div>
  `,
  styles: `
    .page {
      min-height: 100dvh; display: grid; place-items: center; padding: 2rem 1rem;
      background: var(--cocoa) repeating-linear-gradient(45deg, rgba(255,255,255,.03) 0 12px, transparent 12px 24px);
    }
    .box {
      width: min(440px, 100%); display: grid; gap: 1.1rem; padding: 2.2rem;
      background: var(--cream); border: 3px solid #000; border-radius: 26px; box-shadow: 10px 10px 0 var(--brand);
    }
    .head { display: flex; gap: 1rem; align-items: center; }
    .head img { border-radius: 50%; }
    h1 { font-size: 2rem; color: var(--brand); }
    .tag-admin { font-size: .7rem; letter-spacing: .18em; text-transform: uppercase; color: var(--cocoa-soft); font-weight: 700; }
    .warn { font-size: .85rem; padding: .6rem .8rem; border-radius: 12px; background: var(--sun-soft); }
    .server-error { padding: .8rem 1rem; border: 2px solid var(--cocoa); border-radius: 12px; background: #ffe3ef; font-weight: 600; }
    .back { text-align: center; color: var(--cocoa-soft); font-size: .9rem; }
  `,
})
export default class AdminLogin {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  protected submit(): void {
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email.trim(), password, 'admin').subscribe({
      next: (user) => {
        this.toast.ok(`Bienvenida al panel, ${user.fullName.split(' ')[0]}.`);
        void this.router.navigateByUrl('/admin');
      },
      error: (e: unknown) => {
        this.error.set(problemMessage(e, 'No pudimos verificar el acceso.'));
        this.form.controls.password.reset();
        this.loading.set(false);
      },
    });
  }
}
