import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Panel gráfico compartido por login y registro (DRY). */
@Component({
  selector: 'app-auth-poster',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'poster' },
  template: `
    <p class="eyebrow">{{ eyebrow() }}</p>
    <svg class="badge-round" viewBox="0 0 120 120" aria-hidden="true">
      <defs><path id="circ" d="M60 60m-46 0a46 46 0 1 1 92 0a46 46 0 1 1-92 0"/></defs>
      <circle cx="60" cy="60" r="58" fill="var(--ink)"/>
      <text><textPath href="#circ">TAFFY · HECHO CON HAMBRE · TAFFY · HECHO CON HAMBRE ·</textPath></text>
      <circle cx="60" cy="60" r="18" fill="var(--mustard)"/>
    </svg>
    <p class="shout"><ng-content /></p>
  `,
  styleUrl: './auth-poster.scss',
})
export class AuthPoster {
  readonly eyebrow = input('');
}
