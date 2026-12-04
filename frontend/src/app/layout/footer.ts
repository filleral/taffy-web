import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AnalyticsService } from '../core/analytics/analytics.service';
import { BRAND, whatsappLink } from '../core/brand';

@Component({
  selector: 'app-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <div class="checker-strip"></div>
    <footer>
      <div class="wrap grid">
        <div class="brand">
          <img src="/img/logo-256.webp" alt="Comidas Taffy" width="120" height="120" loading="lazy">
          <div>
            <p class="word">Comidas Taffy</p>
            <p class="script slogan">¡Antojitos que siempre alegran el día!</p>
          </div>
        </div>
        <div>
          <p class="eyebrow">Dónde estamos</p>
          <p>{{ brand.address }}</p>
          <p class="muted">{{ brand.neighborhood }}, {{ brand.city }}</p>
          <a [href]="brand.mapsUrl" target="_blank" rel="noopener noreferrer">Ver en el mapa</a>
        </div>
        <div>
          <p class="eyebrow">Horario</p>
          <p>Martes a domingo</p>
          <p>7:00 a.m. – 8:00 p.m.</p>
          <p class="muted">{{ brand.closed }}</p>
        </div>
        <div>
          <p class="eyebrow">Domicilios en Facatativá</p>
          @for (w of brand.whatsapp; track w.number; let i = $index) {
            <p><a [href]="wa(i)" target="_blank" rel="noopener noreferrer">{{ w.label }}</a></p>
          }
          <p class="muted">{{ brand.payments }}</p>
          <p><a [href]="brand.instagram.url" target="_blank" rel="noopener noreferrer">Instagram &#64;{{ brand.instagram.handle }}</a></p>
        </div>
      </div>
      <div class="wrap legal">
        <span>© {{ year }} Comidas Taffy · Hecho con amor <span class="heart"></span></span>
        <span><a routerLink="/menu">Menú</a> · <a routerLink="/mis-pedidos">Mis pedidos</a> · <a class="admin" routerLink="/admin/ingresar">Acceso administración</a></span>
      </div>
      <nav class="wrap policies" aria-label="Información legal">
        <a routerLink="/legal/terminos">Términos y condiciones</a>
        <a routerLink="/legal/privacidad">Tratamiento de datos</a>
        <a routerLink="/legal/devoluciones">Cambios y reversión del pago</a>
        <a routerLink="/legal/cookies">Cookies</a>
        @if (analytics.enabled) { <button type="button" (click)="analytics.reset()">Configurar cookies</button> }
        <a [href]="wa(0)" target="_blank" rel="noopener noreferrer">PQRS</a>
        <a href="https://www.sic.gov.co" target="_blank" rel="noopener noreferrer">SIC</a>
      </nav>
    </footer>
  `,
  styles: `
    footer { background: var(--brand-deep); color: #fff; padding: 4rem 0 2rem; }
    .grid { display: grid; grid-template-columns: 1.6fr repeat(3, 1fr); gap: 2rem; }
    .brand { display: flex; gap: 1.2rem; align-items: center; }
    .brand img { width: 120px; height: 120px; border-radius: 50%; border: 3px solid #fff; transform: rotate(-6deg); }
    .eyebrow { color: var(--sun); margin-bottom: .5rem; font-weight: 700; }
    .word { font-family: var(--font-display); font-size: clamp(2rem, 4vw, 2.8rem); font-weight: 700; line-height: .95; }
    .slogan { font-size: 1.6rem; color: var(--sun-soft); }
    .muted { color: rgba(255,255,255,.86); font-size: .92rem; }
    a { color: #fff; font-weight: 700; }
    .legal { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 1rem; margin-top: 3rem; padding-top: 1.2rem; border-top: 1px solid rgba(255,255,255,.25); font-size: .85rem; }
    .legal .admin { opacity: .85; font-weight: 400; }
    .policies { display: flex; flex-wrap: wrap; gap: .4rem 1.2rem; margin-top: 1rem; font-size: .8rem; }
    .policies a, .policies button { font-weight: 600; color: #fff; }
    .policies button { background: none; border: none; padding: 0; text-decoration: underline; cursor: pointer; font: inherit; }
    .legal .heart { color: var(--sun); vertical-align: -2px; }
    @media (max-width: 860px) { .grid { grid-template-columns: 1fr 1fr; } .brand { grid-column: 1 / -1; } }
  `,
})
export class Footer {
  protected readonly analytics = inject(AnalyticsService);
  protected readonly brand = BRAND;
  protected readonly year = new Date().getFullYear();
  protected wa(i: number): string {
    return whatsappLink('¡Hola Taffy! Quiero hacer un pedido a domicilio.', i);
  }
}
