import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { problemMessage } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { safeReturnUrl } from '../../core/auth/guards';
import { ToastService } from '../../core/ui/toast.service';
import { AuthPoster } from './auth-poster';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, AuthPoster],
  template: `
    <div class="shell">
      <app-auth-poster eyebrow="Bienvenido de vuelta">
        Tu <em>combo</em><br>te está<br>esperando.
      </app-auth-poster>

      <div class="form-side">
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <h1>Ingresar</h1>
          <p class="sub">Entra para sumar sellos y ver tus pedidos. ¿Solo quieres pedir? <a routerLink="/pedido">Compra sin cuenta</a>.</p>

          @if (error()) { <p class="server-error" role="alert">{{ error() }}</p> }

          <div class="field">
            <label for="email">Correo</label>
            <input id="email" type="email" formControlName="email" autocomplete="username" inputmode="email" maxlength="254">
            @if (form.controls.email.touched && form.controls.email.invalid) {
              <span class="error">Escribe un correo válido.</span>
            }
          </div>

          <div class="field pw">
            <label for="password">Contraseña</label>
            <input id="password" [type]="show() ? 'text' : 'password'" formControlName="password"
              autocomplete="current-password" maxlength="128">
            <button type="button" class="toggle" (click)="show.set(!show())">{{ show() ? 'Ocultar' : 'Ver' }}</button>
          </div>

          <button class="btn btn-brand btn-block" type="submit" [disabled]="loading()">
            {{ loading() ? 'Entrando…' : 'Entrar' }}
          </button>

          <p class="alt">¿Primera vez? <a routerLink="/registro" [queryParams]="{ volver: volver() }">Crea tu cuenta</a></p>
        </form>
      </div>
    </div>
  `,
  styleUrl: './auth-shell.scss',
})
export default class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  /** ?volver=/ruta (llega por withComponentInputBinding). */
  readonly volver = input<string>();

  protected readonly show = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();

    this.auth.login(email.trim(), password, 'customer').subscribe({
      next: (user) => {
        this.toast.ok(`¡Hola, ${user.fullName.split(' ')[0]}!`);
        void this.router.navigateByUrl(safeReturnUrl(this.volver(), '/menu'));
      },
      error: (e: unknown) => {
        this.error.set(problemMessage(e, 'No pudimos iniciar sesión.'));
        this.form.controls.password.reset();
        this.loading.set(false);
      },
    });
  }
}
