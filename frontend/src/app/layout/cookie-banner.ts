import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AnalyticsService } from '../core/analytics/analytics.service';

/** Aviso de cookies: solo aparece si la analítica está configurada y la persona no ha decidido. Rechazar es igual de fácil que aceptar. */
@Component({
  selector: 'app-cookie-banner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    @if (analytics.askConsent()) {
      <aside class="cookies" role="region" aria-label="Aviso de cookies">
        <p>🍪 Usamos cookies de analítica para saber qué platos se ven más y mejorar la página. No incluyen tu nombre ni tu celular.
          <a routerLink="/legal/cookies">Más información</a></p>
        <div class="acts">
          <button class="btn btn-ghost btn-sm" type="button" (click)="analytics.setConsent('denied')">Rechazar</button>
          <button class="btn btn-brand btn-sm" type="button" (click)="analytics.setConsent('granted')">Aceptar</button>
        </div>
      </aside>
    }
  `,
  styles: `
    .cookies {
      position: fixed; z-index: 80; left: 1rem; bottom: 1rem; width: min(440px, calc(100% - 2rem)); display: grid; gap: .8rem;
      padding: 1rem 1.1rem; background: var(--cream); color: var(--cocoa); border: 2px solid var(--cocoa); border-radius: 18px; box-shadow: var(--shadow-hard);
      font-size: .9rem; line-height: 1.5; animation: up .35s var(--ease);
    }
    a { color: var(--brand-deep); font-weight: 700; }
    .acts { display: flex; gap: .5rem; justify-content: flex-end; }
    @keyframes up { from { transform: translateY(20px); opacity: 0; } }
  `,
})
export class CookieBanner {
  protected readonly analytics = inject(AnalyticsService);
}
