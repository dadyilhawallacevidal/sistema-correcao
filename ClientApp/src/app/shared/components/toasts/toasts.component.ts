import { Component, inject } from '@angular/core';
import { ToastService } from '@shared/services/toast.service';

@Component({
  selector: 'app-toasts',
  template: `
    <div class="pilha" aria-live="polite">
      @for (t of toasts.toasts(); track t.id) {
        <div class="alert alert-{{ t.tipo === 'success' ? 'info' : t.tipo }}" role="status">
          <span>{{ t.mensagem }}</span>
          <button type="button" aria-label="Fechar aviso" (click)="toasts.fechar(t.id)">×</button>
        </div>
      }
    </div>
  `,
  styles: `
    .pilha {
      position: fixed;
      top: calc(var(--layout-header-h) + 0.5rem);
      right: 1rem;
      z-index: 60;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      max-width: min(420px, calc(100vw - 2rem));
    }
    .alert {
      display: flex;
      gap: 0.75rem;
      align-items: flex-start;
      box-shadow: var(--shadow-md);
    }
    button {
      border: 0;
      background: none;
      color: inherit;
      cursor: pointer;
      font-size: 1.1rem;
      line-height: 1;
    }
  `,
})
export class ToastsComponent {
  protected readonly toasts = inject(ToastService);
}
