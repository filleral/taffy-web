import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { CartService } from '../core/cart/cart.service';

@Component({
  selector: 'app-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="bar" [class.scrolled]="scrolled()">
      <div class="wrap row">
        <a routerLink="/" class="logo" aria-label="Comidas Taffy, inicio">
          <img src="/img/logo.webp" alt="" width="52" height="52">
          <span class="logo-word"><small>Comidas</small>Taffy</span>
        </a>

        <nav class="links" aria-label="Principal">
          <a routerLink="/menu" routerLinkActive="on">Menú</a>
          @if (auth.isLoggedIn()) {
            <a routerLink="/mis-pedidos" routerLinkActive="on">Mis pedidos</a>
          }
          @if (auth.isAdmin()) {
            <a routerLink="/admin" routerLinkActive="on" class="admin-link">Panel</a>
          }
        </nav>

        <div class="actions">
          <button class="burger" type="button" (click)="open.set(!open())" [attr.aria-expanded]="open()" aria-controls="mnav" aria-label="Abrir menú">
            <span></span><span></span><span></span>
          </button>
          @if (auth.isLoggedIn()) {
            <span class="hello">Hola, <b>{{ auth.firstName() }}</b></span>
            <button class="btn btn-ghost btn-sm desk" type="button" (click)="auth.logout()">Salir</button>
          } @else {
            <a class="btn btn-ghost btn-sm desk" routerLink="/ingresar">Ingresar</a>
          }
          <button class="btn btn-brand btn-sm cart-btn" type="button" (click)="cart.isOpen.set(true)"
            [class.bump]="bumping()" [attr.aria-label]="'Abrir pedido, ' + cart.count() + ' productos'">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" aria-hidden="true">
              <path d="M5 7h14l-1.5 12h-11z"/><path d="M9 7a3 3 0 0 1 6 0"/>
            </svg>
            <span class="lbl">Pedido</span>
            @if (cart.count() > 0) { <span class="count">{{ cart.count() }}</span> }
          </button>
        </div>
      </div>

      @if (open()) {
        <nav id="mnav" class="mnav" aria-label="Menú móvil" (click)="open.set(false)">
          <a routerLink="/" routerLinkActive="on" [routerLinkActiveOptions]="{ exact: true }">Inicio</a>
          <a routerLink="/menu" routerLinkActive="on">Menú</a>
          @if (auth.isLoggedIn()) {
            <a routerLink="/mis-pedidos" routerLinkActive="on">Mis pedidos y sellos</a>
            @if (auth.isAdmin()) { <a routerLink="/admin" class="admin-link">Panel</a> }
            <button type="button" (click)="auth.logout()">Salir ({{ auth.firstName() }})</button>
          } @else {
            <a routerLink="/ingresar">Ingresar</a>
            <a routerLink="/registro">Crear cuenta</a>
          }
        </nav>
      }
    </header>
  `,
  styles: `
    .bar {
      position: sticky; top: 0; z-index: 40;
      background: color-mix(in srgb, var(--cream) 88%, transparent);
      backdrop-filter: blur(10px);
      border-bottom: 2px solid transparent;
      transition: border-color .2s;
    }
    .bar.scrolled { border-bottom-color: var(--cocoa); }
    .row { display: flex; align-items: center; gap: 1.5rem; height: 72px; }
    .logo { display: flex; align-items: center; gap: .6rem; text-decoration: none; }
    .logo img { width: 52px; height: 52px; border-radius: 50%; transition: transform .3s var(--ease); }
    .logo:hover img { transform: rotate(-8deg) scale(1.06); }
    .logo-word { font-family: var(--font-display); font-weight: 700; font-size: 1.6rem; line-height: .85; color: var(--brand); }
    .logo-word small { display: block; font-size: .72rem; letter-spacing: .14em; text-transform: uppercase; color: var(--cocoa); font-weight: 600; }
    .links { display: flex; gap: 1.4rem; margin-left: 1rem; }
    .links a { font-weight: 700; text-decoration: none; position: relative; padding: .2rem 0; }
    .links a::after {
      content: ''; position: absolute; left: 0; right: 0; bottom: -2px; height: 3px;
      background: var(--brand); transform: scaleX(0); transform-origin: left; transition: transform .25s var(--ease);
    }
    .links a:hover::after, .links a.on::after { transform: scaleX(1); }
    .admin-link { color: var(--brand); }
    .actions { margin-left: auto; display: flex; align-items: center; gap: .6rem; }
    .hello { font-size: .9rem; color: var(--cocoa-soft); }
    .cart-btn { position: relative; }
    .count {
      display: grid; place-items: center; min-width: 22px; height: 22px; padding: 0 6px;
      border-radius: 999px; background: var(--sun); color: var(--cocoa); font-size: .75rem; border: 2px solid var(--cocoa);
    }
    .bump { animation: bump .45s var(--ease); }
    @keyframes bump { 30% { transform: scale(1.15) rotate(-3deg); } }
    .burger { display: none; width: 44px; height: 44px; border-radius: 12px; border: 2px solid var(--cocoa); background: #fff; cursor: pointer; padding: 0 10px; flex-direction: column; justify-content: center; gap: 5px; }
    .burger span { display: block; height: 3px; border-radius: 2px; background: var(--cocoa); }
    .mnav {
      display: grid; padding: .5rem clamp(.75rem, 5vw, 1.25rem) 1rem; background: var(--cream);
      border-bottom: 2px solid var(--cocoa); animation: rise .2s var(--ease);
    }
    .mnav a, .mnav button {
      padding: .95rem .5rem; border: none; border-bottom: 1px solid var(--line); background: none; text-align: left;
      font-family: var(--font-display); font-weight: 600; font-size: 1.2rem; text-decoration: none; cursor: pointer;
    }
    .mnav .on { color: var(--brand); }
    @media (max-width: 760px) {
      .links, .hello, .desk { display: none; }
      .burger { display: inline-flex; }
      .row { gap: .6rem; height: 64px; }
      .logo img { width: 44px; height: 44px; }
      .logo-word { font-size: 1.35rem; }
    }
    @media (max-width: 380px) {
      .cart-btn .lbl { display: none; }
      .logo-word small { display: none; }
    }
  `,
  host: { '(window:scroll)': 'onScroll()' },
})
export class Header {
  protected readonly auth = inject(AuthService);
  protected readonly cart = inject(CartService);
  protected readonly scrolled = signal(false);
  protected readonly bumping = signal(false);
  protected readonly open = signal(false);

  constructor() {
    effect(() => {
      if (this.cart.bump() === 0) return;
      this.bumping.set(false);
      requestAnimationFrame(() => this.bumping.set(true));
      setTimeout(() => this.bumping.set(false), 500);
    });
  }

  protected onScroll(): void {
    this.scrolled.set(window.scrollY > 8);
  }
}
