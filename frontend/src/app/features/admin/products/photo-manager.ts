import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiService, problemMessage } from '../../../core/api/api.service';
import { imageSrc } from '../../../core/brand';
import { ToastService } from '../../../core/ui/toast.service';

const MAX_PHOTOS = 6;
const MAX_SIDE = 1400;
const MAX_BYTES = 2 * 1024 * 1024;

/**
 * Reduce y comprime la foto en el navegador antes de subirla (WEBP, lado máximo 1400 px).
 * Una foto de celular de 5 MB queda en ~150-300 KB: carga rápido y no llena la base de datos.
 */
export async function compressImage(file: File): Promise<Blob> {
  const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
  try {
    const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(bitmap.width * scale);
    canvas.height = Math.round(bitmap.height * scale);
    const ctx = canvas.getContext('2d');
    if (!ctx) throw new Error('canvas');
    ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    for (const quality of [0.82, 0.7, 0.55]) {
      const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/webp', quality));
      // Safari antiguo no genera WEBP: cae a JPEG.
      const result = blob && blob.type === 'image/webp' ? blob
        : await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality));
      if (result && result.size <= MAX_BYTES) return result;
    }
    throw new Error('too-big');
  } finally {
    bitmap.close();
  }
}

/** Fotos de un plato: subir (varias a la vez), elegir la principal y borrar. */
@Component({
  selector: 'app-photo-manager',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="photos">
      <legend>Fotos del plato <span class="mono">{{ images().length }}/{{ max }}</span></legend>
      @if (!productId()) {
        <p class="hint">Guarda el plato primero y luego vuelve a abrirlo para subir fotos.</p>
      } @else {
        <div class="grid">
          @for (id of images(); track id; let i = $index) {
            <figure [class.main]="i === 0">
              <img [src]="src(id)" alt="Foto {{ i + 1 }}" loading="lazy">
              @if (i === 0) {
                <span class="tag">Principal</span>
              } @else {
                <button type="button" class="mini" (click)="makeMain(id)" [disabled]="busy()" title="Usar como principal">★</button>
              }
              <button type="button" class="mini del" (click)="remove(id)" [disabled]="busy()" aria-label="Borrar foto">✕</button>
            </figure>
          }
          @if (images().length < max) {
            <label class="add" [class.busy]="busy()">
              <input type="file" accept="image/jpeg,image/png,image/webp,image/heic,image/heif" multiple (change)="pick($event)" [disabled]="busy()">
              <span aria-hidden="true">{{ busy() ? '…' : '+' }}</span>
              <small>{{ busy() ? progress() : 'Subir fotos' }}</small>
            </label>
          }
        </div>
        <p class="hint">JPG, PNG o WEBP. Se comprimen solas antes de subir. La principal es la que se ve en el menú.</p>
      }
    </fieldset>
  `,
  styles: `
    .photos { border: 2px dashed var(--line); border-radius: 14px; padding: .9rem; display: grid; gap: .6rem; }
    legend { font-weight: 700; padding: 0 .4rem; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(92px, 1fr)); gap: .6rem; }
    figure, .add {
      position: relative; aspect-ratio: 1; border-radius: 12px; overflow: hidden; border: 2px solid var(--cocoa); margin: 0;
      background: var(--blush);
    }
    figure.main { border-color: var(--brand); box-shadow: 3px 3px 0 var(--brand); }
    figure img { width: 100%; height: 100%; object-fit: cover; }
    .tag {
      position: absolute; left: 4px; bottom: 4px; padding: .1rem .4rem; border-radius: 999px; background: var(--brand); color: #fff;
      font-size: .62rem; font-weight: 800; text-transform: uppercase;
    }
    .mini {
      position: absolute; top: 4px; left: 4px; width: 28px; height: 28px; border-radius: 50%; border: 2px solid var(--cocoa);
      background: var(--sun); font-weight: 800; cursor: pointer; line-height: 1;
    }
    .mini.del { left: auto; right: 4px; background: #fff; }
    .add { display: grid; place-items: center; align-content: center; gap: .1rem; cursor: pointer; border-style: dashed; text-align: center; }
    .add input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
    .add span { font-size: 1.8rem; font-weight: 800; line-height: 1; }
    .add small { font-size: .72rem; font-weight: 700; }
    .add.busy { opacity: .6; }
    .hint { font-size: .8rem; color: var(--cocoa-soft); }
  `,
})
export class PhotoManager {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly productId = input<string | null>(null);
  readonly images = input<readonly string[]>([]);
  /** Lista nueva de fotos tras cada cambio. */
  readonly changed = output<string[]>();

  protected readonly max = MAX_PHOTOS;
  protected readonly busy = signal(false);
  protected readonly progress = signal('');
  protected readonly src = imageSrc;

  protected async pick(event: Event): Promise<void> {
    const inputEl = event.target as HTMLInputElement;
    const files = Array.from(inputEl.files ?? []).slice(0, MAX_PHOTOS - this.images().length);
    inputEl.value = '';
    const id = this.productId();
    if (!id || files.length === 0) return;

    this.busy.set(true);
    const list = [...this.images()];
    try {
      for (const [i, file] of files.entries()) {
        this.progress.set(`Subiendo ${i + 1}/${files.length}`);
        let blob: Blob;
        try {
          blob = await compressImage(file);
        } catch {
          this.toast.error(`«${file.name}» no se pudo leer como imagen.`);
          continue;
        }
        const ext = blob.type === 'image/webp' ? 'webp' : 'jpg';
        const created = await firstValueFrom(this.api.uploadImage(id, blob, `foto.${ext}`));
        list.push(created.id);
        this.changed.emit([...list]);
      }
      this.toast.ok('Fotos subidas. Ya se ven en el menú.');
    } catch (e) {
      this.toast.error(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async makeMain(imageId: string): Promise<void> {
    const id = this.productId();
    if (!id) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.setMainImage(id, imageId));
      this.changed.emit([imageId, ...this.images().filter((x) => x !== imageId)]);
    } catch (e) {
      this.toast.error(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async remove(imageId: string): Promise<void> {
    const id = this.productId();
    if (!id || !confirm('¿Borrar esta foto?')) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.deleteImage(id, imageId));
      this.changed.emit(this.images().filter((x) => x !== imageId));
    } catch (e) {
      this.toast.error(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
