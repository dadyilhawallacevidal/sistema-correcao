import { HttpErrorResponse } from '@angular/common/http';

/** ProblemDetails (RFC 9457), contrato 1.4. */
export interface Problema {
  status: number;
  codigo: string;
  title: string;
  detail?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export function lerProblema(erro: unknown): Problema {
  if (!(erro instanceof HttpErrorResponse)) {
    return { status: 0, codigo: 'erro-inesperado', title: 'Ocorreu um erro inesperado.' };
  }
  if (erro.status === 0) {
    return { status: 0, codigo: 'sem-conexao', title: 'Sem conexão com o servidor.' };
  }
  const corpo = (erro.error && typeof erro.error === 'object' ? erro.error : {}) as Partial<Problema>;
  return {
    status: erro.status,
    codigo: corpo.codigo ?? '',
    title: corpo.title ?? `A requisição falhou (HTTP ${erro.status}).`,
    detail: corpo.detail,
    traceId: corpo.traceId,
    errors: corpo.errors,
  };
}
