import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <section class="wrap nf">
      <p class="big">4<span>0</span>4</p>
      <h1>Esta página se la comieron.</h1>
      <p class="script">Pero el menú sigue completito.</p>
      <a class="btn btn-brand" routerLink="/menu">Ir al menú</a>
    </section>
  `,
  styles: `
    .nf { display: grid; justify-items: center; text-align: center; gap: 1rem; padding: 6rem 0; }
    .big { font-size: clamp(7rem, 22vw, 14rem); font-weight: 800; letter-spacing: -.08em; line-height: .8; }
    .big span { color: var(--brand); display: inline-block; transform: rotate(-10deg); }
    h1 { font-size: 2rem; }
    .script { font-size: 1.5rem; }
  `,
})
export default class NotFound {}
