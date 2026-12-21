import { Injectable, signal } from '@angular/core';

export interface Toast {
  id: number;
  tipo: 'success' | 'danger' | 'info' | 'warning';
  mensagem: string;
}

@Injectable({ providedIn: 'root' })
export class ToastService {
  private proximo = 0;
  readonly toasts = signal<Toast[]>([]);

  sucesso(mensagem: string): void {
    this.mostrar('success', mensagem);
  }

  erro(mensagem: string): void {
    this.mostrar('danger', mensagem);
  }

  info(mensagem: string): void {
    this.mostrar('info', mensagem);
  }

  fechar(id: number): void {
    this.toasts.update((lista) => lista.filter((t) => t.id !== id));
  }

  private mostrar(tipo: Toast['tipo'], mensagem: string): void {
    const id = ++this.proximo;
    this.toasts.update((lista) => [...lista, { id, tipo, mensagem }]);
    setTimeout(() => this.fechar(id), 6000);
  }
}
