import { Injectable, signal } from '@angular/core';

export interface Toast {
  id: number;
  message: string;
  kind: 'ok' | 'error' | 'info';
}

@Injectable({ providedIn: 'root' })
export class ToastService {
  private nextId = 1;
  readonly toasts = signal<Toast[]>([]);

  ok(message: string): void { this.push(message, 'ok'); }
  error(message: string): void { this.push(message, 'error'); }
  info(message: string): void { this.push(message, 'info'); }

  dismiss(id: number): void {
    this.toasts.update((t) => t.filter((x) => x.id !== id));
  }

  private push(message: string, kind: Toast['kind']): void {
    const id = this.nextId++;
    this.toasts.update((t) => [...t.slice(-3), { id, message, kind }]);
    setTimeout(() => this.dismiss(id), 3800);
  }
}
