import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject } from '@angular/core';
import { EMPTY, Observable, expand, reduce } from 'rxjs';
import { environment } from '@env/environment';
import { Pagina, ParametrosListagem, TAMANHO_MAXIMO } from '@shared/models/pagina.model';

export function parametrosHttp(parametros: ParametrosListagem): HttpParams {
  let params = new HttpParams();
  for (const [chave, valor] of Object.entries(parametros)) {
    if (valor !== undefined && valor !== '') params = params.set(chave, valor);
  }
  return params;
}

/** CRUD comum aos recursos do contrato. `DELETE` é sempre desativação. */
export abstract class RecursoService<T, P, C = T> {
  protected readonly http = inject(HttpClient);
  protected readonly url: string;

  protected constructor(recurso: string) {
    this.url = `${environment.apiUrl}/${recurso}`;
  }

  listar(parametros: ParametrosListagem = {}): Observable<Pagina<T>> {
    return this.http.get<Pagina<T>>(this.url, { params: parametrosHttp(parametros) });
  }

  /** Todas as páginas, para alimentar listas de seleção. */
  listarTodos(parametros: ParametrosListagem = {}): Observable<T[]> {
    const pagina = (n: number) => this.listar({ ...parametros, pagina: n, tamanho: TAMANHO_MAXIMO });
    return pagina(1).pipe(
      expand((p) => (p.pagina * p.tamanho < p.total ? pagina(p.pagina + 1) : EMPTY)),
      reduce((todos, p) => todos.concat(p.itens), [] as T[]),
    );
  }

  obter(id: string): Observable<T> {
    return this.http.get<T>(`${this.url}/${id}`);
  }

  criar(payload: P, context?: HttpContext): Observable<C> {
    return this.http.post<C>(this.url, payload, { context });
  }

  atualizar(id: string, payload: P, context?: HttpContext): Observable<T> {
    return this.http.put<T>(`${this.url}/${id}`, payload, { context });
  }

  desativar(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}

export abstract class RecursoComLogoService<T, P, C = T> extends RecursoService<T, P, C> {
  enviarLogo(id: string, arquivo: File): Observable<{ logoUrl: string }> {
    const corpo = new FormData();
    corpo.append('arquivo', arquivo);
    return this.http.put<{ logoUrl: string }>(`${this.url}/${id}/logo`, corpo);
  }

  removerLogo(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}/logo`);
  }
}
