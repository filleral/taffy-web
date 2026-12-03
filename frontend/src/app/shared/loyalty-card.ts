import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { ApiService, problemMessage } from '../core/api/api.service';
import { Loyalty } from '../core/api/models';
import { BRAND } from '../core/brand';
import { ToastService } from '../core/ui/toast.service';
import { FoodIcon } from './food-icon';
import { MoneyPipe } from './money.pipe';

/**
 * Tarjeta de sellos del cliente. Se activa solo cuando sigue a @comidas_taffy en Instagram:
 * el cliente registra su usuario y el negocio lo verifica desde el panel.
 */
@Component({
  selector: 'app-loyalty-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FoodIcon, MoneyPipe],
  template: `
    @let l = loyalty();
    <section class="stamp-card" [class.locked]="l.status !== 'Active'" aria-label="Tarjeta de sellos">
      <div class="info">
        <p class="sc-title">Tu tarjeta de <span class="script">sellos</span></p>

        @switch (l.status) {
          @case ('Active') {
            <p class="sc-sub">
              @if (l.stamps === 0 && l.rewardsEarned === 0) {
                ¡Activa! Cada pedido entregado de más de {{ l.minimumPurchase | money }} suma un sello.
              } @else {
                Te faltan <b>{{ l.stampsPerReward - l.stamps }}</b> para tu hamburguesa gratis.
              }
            </p>
            @if (l.rewardsEarned > 0) {
              <p class="won">🎉 Has ganado {{ l.rewardsEarned }} hamburguesa(s). Reclámala en el local.</p>
            }
          }
          @case ('PendingVerification') {
            <p class="sc-sub">Estamos verificando que <b>&#64;{{ l.instagram }}</b> nos sigue. Apenas lo confirmemos, tu tarjeta queda activa.</p>
          }
          @default {
            @if (l.status === 'Rejected') {
              <p class="warn">No pudimos verificar que &#64;{{ l.instagram }} nos sigue. Revisa el usuario e inténtalo de nuevo.</p>
            }
            <p class="sc-sub"><b>Actívala en 2 pasos:</b></p>
            <ol class="steps">
              <li>
                <span>Síguenos en Instagram</span>
                <a class="ig" [href]="brand.instagram.url" target="_blank" rel="noopener noreferrer">
                  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="5"/><circle cx="12" cy="12" r="4"/><circle cx="17.5" cy="6.5" r="1" fill="currentColor"/></svg>
                  Seguir &#64;{{ brand.instagram.handle }}
                </a>
              </li>
              <li>
                <span>Escribe tu usuario de Instagram</span>
                <form class="ig-form" (submit)="$event.preventDefault(); send()">
                  <label class="sr-only" for="ig-user">Tu usuario de Instagram</label>
                  <span class="at">&#64;</span>
                  <input id="ig-user" [value]="handle()" (input)="handle.set($any($event.target).value)"
                    placeholder="tu_usuario" maxlength="31" autocomplete="off" autocapitalize="none" spellcheck="false">
                  <button class="btn btn-sun btn-sm" type="submit" [disabled]="sending() || !handle().trim()">
                    {{ sending() ? 'Enviando…' : 'Activar' }}
                  </button>
                </form>
              </li>
            </ol>
          }
        }
      </div>

      <div class="stamps" aria-hidden="true">
        @for (i of slots(l.stampsPerReward); track i) {
          <span class="stamp" [class.on]="l.status === 'Active' && i <= l.stamps"><app-food-icon name="burger" [size]="30" /></span>
        }
        @if (l.status !== 'Active') { <span class="lock">🔒</span> }
      </div>
    </section>
  `,
  styles: `
    .stamp-card {
      position: relative; display: flex; justify-content: space-between; align-items: center; gap: 1.5rem; flex-wrap: wrap;
      margin-bottom: 2.5rem; padding: 1.6rem 2rem; border-radius: 26px; background: var(--brand); color: #fff;
      border: 3px solid var(--cocoa); box-shadow: 8px 8px 0 var(--sun);
    }
    .info { display: grid; gap: .5rem; flex: 1 1 380px; min-width: 0; }
    .sc-title { font-family: var(--font-display); font-size: 1.8rem; font-weight: 700; }
    .sc-title .script { color: var(--sun); font-size: 1.3em; }
    .won { font-weight: 800; color: var(--sun); }
    .warn { background: rgba(255,255,255,.18); padding: .5rem .7rem; border-radius: 10px; font-size: .9rem; }
    .steps { margin: 0; padding-left: 1.2rem; display: grid; gap: .8rem; }
    .steps li { min-width: 0; }
    .steps li > span { display: block; font-weight: 700; margin-bottom: .35rem; }
    .ig {
      display: inline-flex; align-items: center; gap: .5rem; padding: .5rem 1rem; border-radius: 999px; color: #fff; font-weight: 800;
      text-decoration: none; border: 2px solid var(--cocoa);
      background: linear-gradient(45deg, #f9ce34, #ee2a7b 45%, #6228d7);
      box-shadow: 3px 3px 0 var(--cocoa);
    }
    .ig-form { display: flex; align-items: center; gap: .4rem; background: #fff; border: 2px solid var(--cocoa); border-radius: 999px; padding: .25rem .3rem .25rem .9rem; width: 100%; max-width: 380px; }
    .at { color: var(--cocoa-soft); font-weight: 800; }
    .ig-form input { flex: 1; min-width: 0; border: none; outline: none; background: transparent; color: var(--cocoa); padding: .4rem 0; }
    .stamps { position: relative; display: flex; gap: .5rem; }
    .stamp {
      display: grid; place-items: center; width: 56px; height: 56px; border-radius: 50%;
      border: 3px dashed rgba(255,255,255,.7); background: rgba(255,255,255,.12); opacity: .6;
    }
    .stamp.on { background: #fff; border: 3px solid var(--cocoa); opacity: 1; transform: rotate(-12deg); }
    .locked .stamps { filter: grayscale(.6); }
    .lock { position: absolute; inset: 0; display: grid; place-items: center; font-size: 2rem; }
    @media (max-width: 600px) {
      .stamp-card { padding: 1.3rem 1.1rem; gap: 1rem; box-shadow: 5px 5px 0 var(--sun); }
      .info { flex-basis: 100%; }
      .sc-title { font-size: 1.5rem; }
      .steps { padding-left: 1rem; }
      .stamps { width: 100%; justify-content: space-between; gap: .3rem; }
      .stamp { width: 46px; height: 46px; }
      .ig-form { max-width: 100%; }
      .ig { font-size: .9rem; padding: .5rem .8rem; }
    }
  `,
})
export class LoyaltyCard {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  protected readonly brand = BRAND;

  readonly loyalty = input.required<Loyalty>();
  readonly changed = output<void>();

  protected readonly handle = signal('');
  protected readonly sending = signal(false);

  protected slots(n: number): number[] {
    return Array.from({ length: n }, (_, i) => i + 1);
  }

  protected send(): void {
    const value = this.handle().trim().replace(/^@/, '');
    if (!/^[A-Za-z0-9._]{1,30}$/.test(value)) {
      this.toast.error('Escribe un usuario de Instagram válido.');
      return;
    }
    this.sending.set(true);
    this.api.requestLoyalty(value).subscribe({
      next: () => {
        this.sending.set(false);
        this.toast.ok('¡Listo! Verificaremos que nos sigues y activaremos tu tarjeta.');
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.sending.set(false);
        this.toast.error(problemMessage(e));
      },
    });
  }
}
