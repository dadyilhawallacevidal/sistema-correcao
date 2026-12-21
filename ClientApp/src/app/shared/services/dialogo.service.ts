import { Injectable, signal } from '@angular/core';

export interface Dialogo {
  titulo: string;
  mensagem: string;
  /** Segredo exibido uma única vez (senha temporária). */
  segredo?: string;
  confirmar: string;
  cancelar?: string;
  perigo?: boolean;
  responder: (ok: boolean) => void;
}

@Injectable({ providedIn: 'root' })
export class DialogoService {
  readonly atual = signal<Dialogo | null>(null);

  confirmar(titulo: string, mensagem: string, confirmar = 'Confirmar', perigo = false): Promise<boolean> {
    return this.abrir({ titulo, mensagem, confirmar, cancelar: 'Cancelar', perigo });
  }

  /** A senha só existe neste diálogo: fechou, não há como reler. */
  senhaTemporaria(email: string, senha: string): Promise<boolean> {
    return this.abrir({
      titulo: 'Senha temporária',
      mensagem: `Anote e entregue a ${email}. Ela não será exibida novamente; a troca é obrigatória no primeiro acesso.`,
      segredo: senha,
      confirmar: 'Já anotei',
    });
  }

  private abrir(dialogo: Omit<Dialogo, 'responder'>): Promise<boolean> {
    this.atual()?.responder(false);
    return new Promise((resolve) => {
      this.atual.set({
        ...dialogo,
        responder: (ok) => {
          this.atual.set(null);
          resolve(ok);
        },
      });
    });
  }
}
