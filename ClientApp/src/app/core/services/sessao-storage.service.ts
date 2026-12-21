import { Injectable } from '@angular/core';

export interface SessaoPersistida {
  refreshToken: string;
  usuarioId: string;
  clienteId: string | null;
}

export const CHAVE_SESSAO = 'sc.sessao';

/**
 * Só o refresh token (de uso único) é persistido: `localStorage` quando o
 * usuário pede para manter conectado, `sessionStorage` caso contrário. O
 * access token fica apenas em memória.
 */
@Injectable({ providedIn: 'root' })
export class SessaoStorageService {
  ler(): SessaoPersistida | null {
    const bruto = sessionStorage.getItem(CHAVE_SESSAO) ?? localStorage.getItem(CHAVE_SESSAO);
    if (!bruto) return null;
    try {
      return JSON.parse(bruto) as SessaoPersistida;
    } catch {
      this.apagar();
      return null;
    }
  }

  /** `manterConectado` omitido preserva o local em que a sessão já está. */
  gravar(sessao: SessaoPersistida, manterConectado?: boolean): void {
    const persistente = manterConectado ?? localStorage.getItem(CHAVE_SESSAO) !== null;
    (persistente ? sessionStorage : localStorage).removeItem(CHAVE_SESSAO);
    (persistente ? localStorage : sessionStorage).setItem(CHAVE_SESSAO, JSON.stringify(sessao));
  }

  apagar(): void {
    sessionStorage.removeItem(CHAVE_SESSAO);
    localStorage.removeItem(CHAVE_SESSAO);
  }
}
