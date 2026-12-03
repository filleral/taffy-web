import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="admin">
      <aside class="side">
        <a routerLink="/" class="brand">
          <img class="mark" src="/img/logo.webp" alt="" width="44" height="44">
          <span>Comidas Taffy<small class="mono">panel</small></span>
        </a>
        <nav aria-label="Administración">
          @for (l of links; track l.path) {
            <a [routerLink]="l.path" routerLinkActive="on" [routerLinkActiveOptions]="{ exact: l.path === '/admin' }">
              <span class="ico" aria-hidden="true">{{ l.icon }}</span>{{ l.label }}
            </a>
          }
        </nav>
        <div class="me">
          <p class="mono small">Sesión</p>
          <p class="name">{{ auth.user()?.fullName }}</p>
          <button class="btn btn-cream btn-sm" type="button" (click)="auth.logout()">Cerrar sesión</button>
        </div>
      </aside>
      <section class="main">
        <router-outlet />
      </section>
    </div>
  `,
  styles: `
    .admin { display: grid; grid-template-columns: 250px 1fr; min-height: 100dvh; }
    .side {
      position: sticky; top: 0; height: 100dvh; display: flex; flex-direction: column; gap: 2rem;
      padding: 1.5rem; background: var(--cocoa); color: var(--cream);
    }
    .brand { display: flex; align-items: center; gap: .7rem; text-decoration: none; font-family: var(--font-display); font-weight: 700; font-size: 1.2rem; line-height: 1; }
    .brand small { display: block; font-size: .65rem; letter-spacing: .2em; color: var(--sun); text-transform: uppercase; }
    .mark { width: 44px; height: 44px; border-radius: 50%; transform: rotate(-6deg); }
    nav { display: grid; gap: .3rem; }
    nav a {
      display: flex; align-items: center; gap: .8rem; padding: .75rem .9rem; border-radius: 12px;
      text-decoration: none; font-weight: 600; color: color-mix(in srgb, var(--cream) 75%, transparent);
      transition: background .2s, color .2s;
    }
    nav a:hover { background: rgba(255,248,238,.08); color: var(--cream); }
    nav a.on { background: var(--sun); color: var(--cocoa); }
    .ico { width: 1.4rem; text-align: center; font-size: 1.1rem; }
    .me { margin-top: auto; display: grid; gap: .4rem; }
    .small { font-size: .65rem; letter-spacing: .2em; text-transform: uppercase; opacity: .6; }
    .name { font-weight: 700; margin-bottom: .4rem; }
    .main { padding: 2.2rem clamp(1rem, 3vw, 3rem) 4rem; min-width: 0; }
    @media (max-width: 860px) {
      .admin { grid-template-columns: 1fr; }
      .side { padding: 1rem; position: sticky; top: 0; z-index: 20; }
      nav a { padding: .55rem .7rem; font-size: .9rem; }
      .main { padding: 1.4rem 1rem 3rem; }
      .side { position: static; height: auto; flex-direction: row; flex-wrap: wrap; align-items: center; gap: 1rem; }
      nav { display: flex; flex-wrap: wrap; }
      .me { margin: 0 0 0 auto; }
      .me .small, .me .name { display: none; }
    }
  `,
})
export default class AdminLayout {
  protected readonly auth = inject(AuthService);
  protected readonly links = [
    { path: '/admin', label: 'Resumen', icon: '◎' },
    { path: '/admin/pedidos', label: 'Pedidos', icon: '▤' },
    { path: '/admin/productos', label: 'Productos', icon: '◆' },
    { path: '/admin/usuarios', label: 'Usuarios', icon: '☺' },
  ];
}
