import { Injectable, signal } from '@angular/core';

export interface Dialogo {
  titulo: string;
  mensagem: string;
  /** Segredo exibido uma única vez (senha temporária). */
  segredo?: string;
  confirmar: string;
  cancelar?: string;
  perigo?: boolean;
  /** Pede um texto; "confirmar" só habilita dentro dos limites. */
  campo?: CampoDialogo;
  responder: (ok: boolean, texto?: string) => void;
}

export interface CampoDialogo {
  rotulo: string;
  minimo: number;
  maximo: number;
}

@Injectable({ providedIn: 'root' })
export class DialogoService {
  readonly atual = signal<Dialogo | null>(null);

  confirmar(titulo: string, mensagem: string, confirmar = 'Confirmar', perigo = false): Promise<boolean> {
    return this.abrir({ titulo, mensagem, confirmar, cancelar: 'Cancelar', perigo });
  }

  /** Para as ações que o contrato exige `motivo`. `null` = cancelado. */
  pedirTexto(
    titulo: string,
    mensagem: string,
    campo: CampoDialogo = { rotulo: 'Motivo', minimo: 3, maximo: 500 },
    confirmar = 'Confirmar',
    perigo = false,
  ): Promise<string | null> {
    this.atual()?.responder(false);
    return new Promise((resolve) => {
      this.atual.set({
        titulo,
        mensagem,
        campo,
        confirmar,
        cancelar: 'Cancelar',
        perigo,
        responder: (ok, texto) => {
          this.atual.set(null);
          resolve(ok ? (texto ?? '') : null);
        },
      });
    });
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
