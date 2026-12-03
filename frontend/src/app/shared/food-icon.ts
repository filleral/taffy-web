import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Ilustraciones propias de línea gruesa (sin fotos de stock), una por categoría.
 * Se dibujan en plantilla (sin innerHTML), así no hay que desactivar la sanitización.
 */
@Component({
  selector: 'app-food-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true' },
  template: `
    <svg viewBox="0 0 64 64" [attr.width]="size()" [attr.height]="size()"
      fill="none" stroke="var(--cocoa)" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
      @switch (name()) {
        @case ('burger') {
          <path d="M10 30c0-11 10-18 22-18s22 7 22 18z" fill="var(--sun)"/>
          <circle cx="24" cy="22" r="1.6"/><circle cx="32" cy="18" r="1.6"/><circle cx="40" cy="23" r="1.6"/>
          <path d="M8 35h48" stroke-width="5" stroke="var(--green)"/>
          <rect x="9" y="38" width="46" height="7" rx="3.5" fill="var(--brand)"/>
          <path d="M8 47h48l-4 5H12z" fill="var(--sun-soft)"/>
          <path d="M11 52h42c0 3-3 5-6 5H17c-3 0-6-2-6-5z" fill="var(--sun)"/>
        }
        @case ('hotdog') {
          <path d="M6 34c0-6 6-8 12-8h28c6 0 12 2 12 8s-6 12-26 12S6 40 6 34z" fill="var(--sun)"/>
          <rect x="4" y="27" width="56" height="10" rx="5" fill="var(--brand)"/>
          <path d="M12 32c4-3 6 3 10 0s6 3 10 0 6 3 10 0 6 3 10 0" stroke="var(--sun-soft)" stroke-width="2.5"/>
        }
        @case ('empanada') {
          <path d="M6 42C6 26 18 14 32 14s26 12 26 28z" fill="var(--sun)"/>
          <path d="M6 42h52" stroke-width="3"/>
          <path d="M12 42l3-5 3 5 3-5 3 5 3-5 3 5 3-5 3 5 3-5 3 5 3-5 3 5" stroke-width="2.5"/>
        }
        @case ('patacon') {
          <ellipse cx="32" cy="36" rx="24" ry="14" fill="var(--sun)"/>
          <path d="M18 30c4 4 10 6 14 6s10-2 14-6" fill="var(--brand)" stroke-width="2"/>
          <path d="M14 42c6 4 30 4 36 0" stroke-width="2"/>
          <circle cx="26" cy="31" r="1.5" fill="var(--cream)"/><circle cx="38" cy="31" r="1.5" fill="var(--cream)"/>
        }
        @case ('drink') {
          <path d="M18 14h28l-4 44H22z" fill="var(--brand)"/>
          <rect x="16" y="10" width="32" height="6" rx="3" fill="var(--cream)"/>
          <path d="M36 2l-2 10" stroke-width="3"/>
          <path d="M21 30h22M22 38h20" stroke="var(--cream)" stroke-width="3"/>
        }
        @case ('share') {
          <path d="M8 28h48l-6 26H14z" fill="var(--brand)"/>
          <path d="M14 28l6-14 6 12 6-14 6 14 6-12 6 14" fill="var(--sun)"/>
          <path d="M8 28h48" stroke-width="3"/>
          <circle cx="24" cy="40" r="2" fill="var(--cream)"/><circle cx="40" cy="42" r="2" fill="var(--cream)"/><circle cx="32" cy="47" r="2" fill="var(--cream)"/>
        }
        @case ('snack') {
          <path d="M16 8h32l-3 6 3 6v30l-3 6 3 6H16l3-6-3-6V20l3-6z" fill="var(--sun)"/>
          <circle cx="32" cy="34" r="9" fill="var(--brand)"/>
          <path d="M28 34l3 3 6-6" stroke="var(--cream)" stroke-width="3"/>
        }
        @case ('candy') {
          <circle cx="32" cy="22" r="14" fill="var(--brand)"/>
          <path d="M22 14c6 2 14 10 20 16M20 24c6 0 16 4 22 0" stroke="var(--cream)" stroke-width="3"/>
          <path d="M32 36v24" stroke-width="4"/>
        }
        @default {
          <rect x="34" y="12" width="20" height="40" rx="4" fill="var(--brand)"/>
          <path d="M44 3v10" stroke-width="3"/>
          <rect x="34" y="24" width="20" height="10" fill="var(--cream)"/>
          <path d="M6 34c0-9 7-14 15-14s15 5 15 14z" fill="var(--sun)"/>
          <rect x="6" y="36" width="30" height="5" rx="2.5" fill="var(--brand-deep)"/>
          <path d="M6 43h30c0 4-3 7-7 7H13c-4 0-7-3-7-7z" fill="var(--sun)"/>
        }
      }
    </svg>
  `,
  styles: `:host { display: inline-flex; } svg { overflow: visible; }`,
})
export class FoodIcon {
  readonly name = input.required<string>();
  readonly size = input(48);
}
