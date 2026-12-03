import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { CartDrawer } from './layout/cart-drawer';
import { Footer } from './layout/footer';
import { Header } from './layout/header';
import { Toasts } from './layout/toasts';
import { WhatsappFab } from './layout/whatsapp-fab';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, Header, Footer, CartDrawer, Toasts, WhatsappFab],
  template: `
    <a class="skip" href="#contenido">Saltar al contenido</a>
    @if (!isAdmin()) { <app-header /> }
    <main id="contenido">
      <router-outlet />
    </main>
    @if (!isAdmin()) { <app-footer /> <app-whatsapp-fab /> }
    <app-cart-drawer />
    <app-toasts />
  `,
  styles: `
    .skip { position: absolute; left: -999px; top: 0; z-index: 99; background: var(--sun); padding: .6rem 1rem; }
    .skip:focus { left: 1rem; top: 1rem; }
    main { min-height: 70vh; }
  `,
})
export class App {
  private readonly router = inject(Router);
  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)),
    { initialValue: this.router.url },
  );
  protected readonly isAdmin = computed(() => this.url().startsWith('/admin'));
}
