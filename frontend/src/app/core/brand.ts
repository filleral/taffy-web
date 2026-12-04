import { environment } from '../../environments/environment';

/** Datos del negocio en un solo lugar (si cambian, se editan aquí). */
export const BRAND = {
  name: 'Comidas Taffy',
  tagline: 'Empanadas · Arepas · y mucho más',
  address: 'Cra. 15 # 4C-23',
  neighborhood: 'Barrio El Bosque, por la malla del batallón',
  city: 'Facatativá',
  hours: 'Martes a domingo · 7:00 a.m. a 8:00 p.m.',
  closed: 'Los lunes descansamos',
  payments: 'Efectivo · Nequi · Llave Nu',
  deliveryFee: 5000,
  whatsapp: [
    { label: '322 335 4885', number: '573223354885' },
    { label: '321 911 4191', number: '573219114191' },
  ],
  instagram: { handle: 'comidas_taffy', url: 'https://www.instagram.com/comidas_taffy' },
  mapsUrl: 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent('Cra. 15 # 4C-23, Barrio El Bosque, Facatativá'),
  /**
   * Datos del responsable para las páginas legales (Ley 1581 y Estatuto del Consumidor).
   * Completa el nombre del titular y su cédula o NIT, y un correo para peticiones (PQRS).
   */
  legal: {
    owner: '',
    document: '',
    email: '',
  },
} as const;

export function whatsappLink(message: string, index = 0): string {
  return `https://wa.me/${BRAND.whatsapp[index].number}?text=${encodeURIComponent(message)}`;
}

/**
 * Fotos reales de la marca para los productos (por slug).
 * Si el admin define una URL de imagen en el producto, esa tiene prioridad.
 */
const PHOTOS: [RegExp, string][] = [
  [/^combo-pareja$/, '/img/combo-pareja.webp'],
  [/hamburguesa|^combo-(2|4|full)$/, '/img/hamburguesa.webp'],
  [/empanada|^combo-1$/, '/img/empanadas.webp'],
  [/arepa|^combo-3$/, '/img/arepas.webp'],
  [/^dorilocos/, '/img/dorilocos.webp'],
];

/** URL pública de una foto subida desde el panel. */
export function imageSrc(id: string): string {
  return `${environment.apiUrl}/api/images/${id}`;
}

/** Foto a mostrar: 1) foto subida, 2) URL definida en el plato, 3) foto de la marca por slug. */
export function photoFor(slug: string, imageUrl: string | null, images?: readonly string[] | null): string | null {
  if (images?.length) return imageSrc(images[0]);
  if (imageUrl) return imageUrl;
  return PHOTOS.find(([re]) => re.test(slug))?.[1] ?? null;
}
