import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AnalyticsService } from '../../core/analytics/analytics.service';
import { problemMessage } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { safeReturnUrl } from '../../core/auth/guards';
import { ToastService } from '../../core/ui/toast.service';
import { AuthPoster } from './auth-poster';

/** Misma política que la API (la validación del cliente es solo UX; la del servidor es la que manda). */
function passwordPolicy(control: AbstractControl<string>): ValidationErrors | null {
  const v = control.value ?? '';
  if (v.length < 10) return { policy: 'Mínimo 10 caracteres.' };
  if (!/[\p{L}]/u.test(v) || !/\d/.test(v)) return { policy: 'Combina letras y números.' };
  return null;
}

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, AuthPoster],
  template: `
    <div class="shell">
      <app-auth-poster eyebrow="Crea tu cuenta">
        Pide en<br><em>segundos,</em><br>sin filas.
      </app-auth-poster>

      <div class="form-side">
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <h1>Crear cuenta</h1>
          <p class="sub">Para hacer pedidos y ver su estado.</p>

          @if (error()) { <p class="server-error" role="alert">{{ error() }}</p> }

          <div class="field">
            <label for="fullName">Nombre completo</label>
            <input id="fullName" formControlName="fullName" autocomplete="name" maxlength="120">
            @if (form.controls.fullName.touched && form.controls.fullName.invalid) {
              <span class="error">Tu nombre es obligatorio.</span>
            }
          </div>

          <div class="field">
            <label for="email">Correo</label>
            <input id="email" type="email" formControlName="email" autocomplete="email" inputmode="email" maxlength="254">
            @if (form.controls.email.touched && form.controls.email.invalid) {
              <span class="error">Escribe un correo válido.</span>
            }
          </div>

          <div class="field">
            <label for="phone">Celular <span class="hint">(para avisarte del pedido)</span></label>
            <input id="phone" type="tel" formControlName="phone" autocomplete="tel" inputmode="tel" maxlength="20">
            @if (form.controls.phone.touched && form.controls.phone.invalid) {
              <span class="error">Solo números, espacios, + o -.</span>
            }
          </div>

          <div class="field pw">
            <label for="password">Contraseña</label>
            <input id="password" [type]="show() ? 'text' : 'password'" formControlName="password"
              autocomplete="new-password" maxlength="128">
            <button type="button" class="toggle" (click)="show.set(!show())">{{ show() ? 'Ocultar' : 'Ver' }}</button>
          </div>
          <div class="meter" [class]="'meter lvl-' + strength()" aria-hidden="true">
            @for (i of [1, 2, 3, 4]; track i) { <span [class.on]="strength() >= i"></span> }
          </div>
          <span class="hint">{{ form.controls.password.errors?.['policy'] ?? 'Buena contraseña.' }}</span>

          <label class="consent">
            <input type="checkbox" formControlName="acceptedPolicies">
            <span>Acepto los <a routerLink="/legal/terminos" target="_blank">términos y condiciones</a> y autorizo el
              <a routerLink="/legal/privacidad" target="_blank">tratamiento de mis datos personales</a>.</span>
          </label>
          @if (form.controls.acceptedPolicies.touched && form.controls.acceptedPolicies.invalid) {
            <span class="hint err">Para crear la cuenta debes aceptar.</span>
          }

          <button class="btn btn-brand btn-block" type="submit" [disabled]="loading()">
            {{ loading() ? 'Creando…' : 'Crear cuenta' }}
          </button>

          <p class="alt">¿Ya tienes cuenta? <a routerLink="/ingresar" [queryParams]="{ volver: volver() }">Ingresa</a></p>
        </form>
      </div>
    </div>
  `,
  styleUrl: './auth-shell.scss',
})
export default class Register {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly analytics = inject(AnalyticsService);

  readonly volver = input<string>();

  protected readonly show = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', [Validators.required, Validators.maxLength(120)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    phone: ['', [Validators.pattern(/^[\d+\- ]{7,20}$/)]],
    password: ['', [Validators.required, Validators.maxLength(128), passwordPolicy]],
    acceptedPolicies: [false, [Validators.requiredTrue]],
  });

  private readonly password = toSignal(this.form.controls.password.valueChanges, { initialValue: '' });

  protected readonly strength = computed(() => {
    const v = this.password();
    let score = 0;
    if (v.length >= 10) score++;
    if (v.length >= 14) score++;
    if (/[A-Z]/.test(v) && /[a-z]/.test(v)) score++;
    if (/[^\p{L}\d]/u.test(v)) score++;
    return score;
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    const v = this.form.getRawValue();

    this.auth
      .register({ fullName: v.fullName.trim(), email: v.email.trim(), phone: v.phone.trim() || null, password: v.password, acceptedPolicies: v.acceptedPolicies })
      .subscribe({
        next: (user) => {
          this.analytics.signUp();
          this.toast.ok(`¡Bienvenido a Taffy, ${user.fullName.split(' ')[0]}!`);
          void this.router.navigateByUrl(safeReturnUrl(this.volver(), '/menu'));
        },
        error: (e: unknown) => {
          this.error.set(problemMessage(e, 'No pudimos crear la cuenta.'));
          this.loading.set(false);
        },
      });
  }
}
