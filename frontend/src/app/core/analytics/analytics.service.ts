import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { environment } from '../../../environments/environment';

type Consent = 'granted' | 'denied' | 'unknown';
type Gtag = (...args: unknown[]) => void;

interface GaWindow extends Window {
  dataLayer?: unknown[];
  gtag?: Gtag;
}

const STORAGE_KEY = 'taffy.cookies.v1';

export interface AnalyticsItem { item_id: string; item_name: string; price: number; quantity: number; item_category?: string }

/**
 * Google Analytics 4 respetando el consentimiento:
 * - Si no hay ID configurado, no hace nada (ni banner).
 * - El script de Google solo se descarga DESPUÉS de que la persona acepta.
 * - Nunca mide el panel de administración ni envía datos personales (nombre, celular, dirección).
 */
@Injectable({ providedIn: 'root' })
export class AnalyticsService {
  private readonly document = inject(DOCUMENT);
  private readonly router = inject(Router);
  private readonly id = environment.gaMeasurementId;
  private loaded = false;

  readonly consent = signal<Consent>(this.read());
  /** Mostrar el aviso de cookies: hay analítica configurada y la persona no ha decidido. */
  readonly askConsent = computed(() => !!this.id && this.consent() === 'unknown');
  readonly enabled = !!this.id;

  init(): void {
    if (this.consent() === 'granted') this.load();
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe((e) => {
      if (!e.urlAfterRedirects.startsWith('/admin')) {
        this.send('page_view', { page_path: e.urlAfterRedirects.split('?')[0], page_title: this.document.title });
      }
    });
  }

  setConsent(value: 'granted' | 'denied'): void {
    try { localStorage.setItem(STORAGE_KEY, value); } catch { /* modo privado */ }
    this.consent.set(value);
    if (value === 'granted') {
      this.load();
      this.send('page_view', { page_path: this.router.url.split('?')[0], page_title: this.document.title });
    } else {
      this.clearCookies();
    }
  }

  /** Volver a preguntar (enlace «Configurar cookies» del pie de página). */
  reset(): void {
    try { localStorage.removeItem(STORAGE_KEY); } catch { /* nada */ }
    this.clearCookies();
    this.consent.set('unknown');
  }

  // ---------- Eventos de comercio (nombres estándar de GA4) ----------
  viewMenu(items: AnalyticsItem[]): void { this.send('view_item_list', { item_list_name: 'Menú', items: items.slice(0, 50) }); }
  addToCart(item: AnalyticsItem): void { this.send('add_to_cart', { currency: 'COP', value: item.price * item.quantity, items: [item] }); }
  beginCheckout(value: number, items: AnalyticsItem[]): void { this.send('begin_checkout', { currency: 'COP', value, items }); }
  purchase(orderNumber: number, value: number, shipping: number, payment: string, items: AnalyticsItem[]): void {
    this.send('purchase', { transaction_id: `T${orderNumber}`, currency: 'COP', value, shipping, payment_type: payment, items });
  }
  contact(channel: 'whatsapp' | 'instagram' | 'maps'): void { this.send('generate_lead', { method: channel }); }
  signUp(): void { this.send('sign_up', { method: 'email' }); }
  login(): void { this.send('login', { method: 'email' }); }

  private send(name: string, params: Record<string, unknown>): void {
    if (!this.loaded || this.consent() !== 'granted' || this.router.url.startsWith('/admin')) return;
    (this.document.defaultView as GaWindow | null)?.gtag?.('event', name, params);
  }

  private load(): void {
    if (!this.id || this.loaded) return;
    const w = this.document.defaultView as GaWindow | null;
    if (!w) return;
    w.dataLayer = w.dataLayer ?? [];
    // Igual al fragmento oficial de gtag, pero sin script en línea (la CSP lo prohíbe).
    w.gtag = function gtag() {
      // eslint-disable-next-line prefer-rest-params
      w.dataLayer!.push(arguments);
    };
    w.gtag('consent', 'default', { ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied', analytics_storage: 'granted' });
    w.gtag('js', new Date());
    w.gtag('config', this.id, { send_page_view: false, allow_google_signals: false, allow_ad_personalization_signals: false });
    const s = this.document.createElement('script');
    s.async = true;
    s.src = `https://www.googletagmanager.com/gtag/js?id=${encodeURIComponent(this.id)}`;
    this.document.head.appendChild(s);
    this.loaded = true;
  }

  private clearCookies(): void {
    const host = this.document.location.hostname;
    for (const c of this.document.cookie.split(';')) {
      const name = c.split('=')[0].trim();
      if (name.startsWith('_ga')) {
        for (const domain of ['', `; domain=${host}`, `; domain=.${host.split('.').slice(-2).join('.')}`]) {
          this.document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/${domain}`;
        }
      }
    }
  }

  private read(): Consent {
    try {
      const v = localStorage.getItem(STORAGE_KEY);
      return v === 'granted' || v === 'denied' ? v : 'unknown';
    } catch {
      return 'unknown';
    }
  }
}
