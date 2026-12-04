import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { ActivatedRouteSnapshot, NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { environment } from '../../../environments/environment';

const DEFAULT_DESCRIPTION =
  'Comidas Taffy en Facatativá: empanadas, arepas, hamburguesas, patacones, salchipapas, DoriLocos y combos. Pide en línea con domicilio o por WhatsApp.';

/**
 * SEO por página: descripción, URL canónica, Open Graph y noindex en páginas privadas.
 * Cada ruta puede definir `data: { description, noindex }`.
 */
@Injectable({ providedIn: 'root' })
export class SeoService {
  private readonly document = inject(DOCUMENT);
  private readonly router = inject(Router);
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);

  init(): void {
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe((e) => {
      const data = this.deepestData(this.router.routerState.snapshot.root);
      const path = e.urlAfterRedirects.split(/[?#]/)[0];
      const url = `${environment.siteUrl}${path === '/' ? '/' : path}`;
      const description = (data['description'] as string | undefined) ?? DEFAULT_DESCRIPTION;
      const noindex = data['noindex'] === true || path.startsWith('/admin');

      this.meta.updateTag({ name: 'description', content: description });
      this.meta.updateTag({ name: 'robots', content: noindex ? 'noindex, nofollow' : 'index, follow' });
      this.meta.updateTag({ property: 'og:title', content: this.title.getTitle() });
      this.meta.updateTag({ property: 'og:description', content: description });
      this.meta.updateTag({ property: 'og:url', content: url });
      this.canonical(noindex ? null : url);
    });
  }

  private canonical(url: string | null): void {
    let link = this.document.head.querySelector<HTMLLinkElement>('link[rel="canonical"]');
    if (!url) {
      link?.remove();
      return;
    }
    if (!link) {
      link = this.document.createElement('link');
      link.rel = 'canonical';
      this.document.head.appendChild(link);
    }
    link.href = url;
  }

  private deepestData(route: ActivatedRouteSnapshot): Record<string, unknown> {
    let r = route;
    let data: Record<string, unknown> = { ...r.data };
    while (r.firstChild) {
      r = r.firstChild;
      data = { ...data, ...r.data };
    }
    return data;
  }
}
