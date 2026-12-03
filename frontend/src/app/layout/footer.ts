import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <div class="checker-strip"></div>
    <footer>
      <div class="wrap grid">
        <div class="brand">
          <p class="word">Taffy<span>.</span></p>
          <p class="serif slogan">Comida callejera con sabor de casa.</p>
        </div>
        <div>
          <p class="eyebrow">Horario</p>
          <p>Martes a domingo</p>
          <p class="muted">Lunes descansamos</p>
        </div>
        <div>
          <p class="eyebrow">Pagos</p>
          <p>Efectivo · Nequi · Llave Nu</p>
          <p class="muted">Domicilio $5.000</p>
        </div>
        <div>
          <p class="eyebrow">Navega</p>
          <a routerLink="/menu">Menú</a><br>
          <a routerLink="/mis-pedidos">Mis pedidos</a>
        </div>
      </div>
      <div class="wrap legal mono">© {{ year }} Taffy · Hecho con hambre</div>
    </footer>
  `,
  styles: `
    footer { background: var(--ink); color: var(--paper); padding: 4rem 0 2rem; }
    .grid { display: grid; grid-template-columns: 2fr repeat(3, 1fr); gap: 2rem; }
    .eyebrow { color: var(--mustard); margin-bottom: .5rem; }
    .word { font-size: clamp(3rem, 8vw, 5.5rem); font-weight: 800; letter-spacing: -.06em; line-height: .9; }
    .word span { color: var(--red); }
    .slogan { font-size: 1.4rem; color: var(--mustard-soft); }
    .muted { color: color-mix(in srgb, var(--paper) 60%, transparent); }
    a { color: var(--paper); }
    .legal { margin-top: 3rem; padding-top: 1.2rem; border-top: 1px solid rgba(255,244,226,.2); font-size: .75rem; opacity: .6; }
    @media (max-width: 760px) { .grid { grid-template-columns: 1fr 1fr; } .brand { grid-column: 1 / -1; } }
  `,
})
export class Footer {
  protected readonly year = new Date().getFullYear();
}
