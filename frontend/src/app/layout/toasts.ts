import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from '../core/ui/toast.service';

@Component({
  selector: 'app-toasts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="stack" aria-live="polite" aria-atomic="false">
      @for (t of toasts.toasts(); track t.id) {
        <button type="button" class="toast" [class]="t.kind" (click)="toasts.dismiss(t.id)">
          <span class="dot"></span>{{ t.message }}
        </button>
      }
    </div>
  `,
  styles: `
    .stack { position: fixed; left: 50%; bottom: 1.5rem; transform: translateX(-50%); z-index: 90; display: grid; gap: .5rem; width: min(420px, calc(100% - 2rem)); }
    .toast {
      display: flex; align-items: center; gap: .7rem; text-align: left; padding: .85rem 1.1rem;
      background: var(--cocoa); color: var(--cream); border: 2px solid var(--cocoa); border-radius: 14px;
      box-shadow: 4px 4px 0 var(--sun); font-weight: 600; cursor: pointer; animation: rise .3s var(--ease);
    }
    .dot { width: 10px; height: 10px; border-radius: 50%; background: var(--sun); flex: none; }
    .ok .dot { background: #7bd88f; }
    .error { background: var(--brand); box-shadow: 4px 4px 0 var(--cocoa); }
    .error .dot { background: var(--cream); }
  `,
})
export class Toasts {
  protected readonly toasts = inject(ToastService);
}
