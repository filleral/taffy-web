import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AnalyticsService } from '../core/analytics/analytics.service';
import { whatsappLink } from '../core/brand';

/** Botón flotante de WhatsApp: el canal de pedidos que los clientes ya conocen. */
@Component({
  selector: 'app-whatsapp-fab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="fab" [href]="link" (click)="analytics.contact('whatsapp')" target="_blank" rel="noopener noreferrer" aria-label="Escríbenos por WhatsApp">
      <svg viewBox="0 0 24 24" width="30" height="30" aria-hidden="true">
        <path fill="#fff" d="M12 2a10 10 0 0 0-8.6 15.1L2 22l5-1.3A10 10 0 1 0 12 2zm4.7 12.2c-.3-.1-1.6-.8-1.8-.9s-.4-.1-.6.1l-.8 1c-.2.2-.3.2-.6.1a6.6 6.6 0 0 1-3.3-2.9c-.2-.4.2-.4.7-1.3.1-.2 0-.3 0-.5l-.8-1.9c-.2-.5-.4-.4-.6-.4h-.5a1 1 0 0 0-.7.3 3 3 0 0 0-.9 2.2 5.2 5.2 0 0 0 1.1 2.7 11.9 11.9 0 0 0 4.6 4 5.2 5.2 0 0 0 3.2.7 2.7 2.7 0 0 0 1.8-1.3 2.2 2.2 0 0 0 .1-1.3c0-.1-.2-.2-.5-.3z"/>
      </svg>
    </a>
  `,
  styles: `
    .fab {
      position: fixed; right: max(1rem, env(safe-area-inset-right)); bottom: max(1rem, env(safe-area-inset-bottom)); z-index: 50; display: grid; place-items: center;
      width: 60px; height: 60px; border-radius: 50%; background: #25d366; border: 3px solid var(--cocoa);
      box-shadow: 4px 4px 0 var(--cocoa); transition: transform .2s var(--ease);
      animation: pop .5s var(--ease) 1s both;
    }
    .fab:hover { transform: scale(1.08) rotate(-8deg); }
    @keyframes pop { from { transform: scale(0); } }
  `,
})
export class WhatsappFab {
  protected readonly analytics = inject(AnalyticsService);
  protected readonly link = whatsappLink('¡Hola Taffy! Quiero hacer un pedido 😊');
}
